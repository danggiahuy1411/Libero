using Libero.API.Data;
using Libero.Shared.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MimeKit;
using System.Security.Cryptography;
using System.Threading.Channels;

namespace Libero.API;

public sealed class CustomerMail(IConfiguration config, IWebHostEnvironment env, IMemoryCache cache,
    IServiceScopeFactory scopes, ILogger<CustomerMail> logger) : BackgroundService
{
    private sealed record Challenge(string Hash, string Email, string Version)
    {
        public int Failures { get; set; }
    }
    private record Letter(string Recipient, string Subject, string Body);
    private readonly Channel<Letter> pending = Channel.CreateBounded<Letter>(100);
    private readonly object gate = new();
    private readonly PasswordHasher<User> hasher = new();
    public bool Enabled => !string.IsNullOrWhiteSpace(config["Mail:Host"]);

    public bool Issue(User user, bool reset)
    {
        var key = (user.Id, reset);
        var email = user.Email!.Trim().ToLowerInvariant();
        lock (gate)
        {
            if (cache.TryGetValue(("cooldown", key), out _)) return true;
            var code = RandomNumberGenerator.GetInt32(1000000).ToString("D6");
            var challenge = new Challenge(hasher.HashPassword(user, code), email, user.PasswordHash);
            if (!pending.Writer.TryWrite(new(email, reset ? "Libero | Đặt lại mật khẩu" : "Libero | Xác minh email",
                $"Mã xác nhận của bạn: {code}\nMã có hiệu lực 5 phút. Không chia sẻ mã với bất kỳ ai."))) return false;
            cache.Set(key, challenge, TimeSpan.FromMinutes(5));
            cache.Set(("cooldown", key), true, TimeSpan.FromMinutes(1));
            return true;
        }
    }

    public bool Consume(User user, bool reset, string code)
    {
        lock (gate)
        {
            var key = (user.Id, reset);
            if (!cache.TryGetValue<Challenge>(key, out var item) || item == null ||
                item.Email != user.Email?.Trim().ToLowerInvariant() || item.Version != user.PasswordHash) return false;
            bool valid = hasher.VerifyHashedPassword(user, item.Hash, code) != PasswordVerificationResult.Failed;
            if (valid || ++item.Failures >= 5) cache.Remove(key);
            return valid;
        }
    }

    private async Task Send(Letter letter, CancellationToken ct)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(config["Mail:From"] ?? "Libero <store@libero.test>"));
        message.To.Add(MailboxAddress.Parse(letter.Recipient));
        message.Subject = letter.Subject;
        message.Body = new TextPart("plain") { Text = letter.Body };
        using var client = new SmtpClient();
        var port = config.GetValue("Mail:Port", 465);
        var mode = env.IsDevelopment() && config["Mail:Host"] == "127.0.0.1" ? SecureSocketOptions.None :
            port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await client.ConnectAsync(config["Mail:Host"]!, port, mode, timeout.Token);
        if (config["Mail:User"] is string name && name.Length > 0)
            await client.AuthenticateAsync(name, config["Mail:Password"] ?? "", timeout.Token);
        await client.SendAsync(message, timeout.Token);
        await client.DisconnectAsync(true, timeout.Token);
    }

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        if (!Enabled) return;
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (pending.Reader.TryRead(out var letter)) await Send(letter, token);
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var job = await db.OrderEmails.Include(j => j.Order).ThenInclude(o => o.Customer)
                    .Where(j => j.NextAttempt <= DateTime.UtcNow).OrderBy(j => j.Id).FirstOrDefaultAsync(token);
                if (job != null)
                {
                    try
                    {
                        var order = job.Order;
                        if (order.Customer?.VerifiedEmail == job.Recipient && order.Customer.IsActive)
                            await Send(new(job.Recipient, $"Libero | Đã nhận đơn #{order.Id}",
                                $"Nhà sách đã nhận đơn #{order.Id}. Tổng {order.PaymentMethod}: {order.TotalPrice:N0} đ.\nXem trạng thái mới nhất trong Đơn mua."), token);
                        db.OrderEmails.Remove(job);
                    }
                    catch (Exception e) when (!token.IsCancellationRequested)
                    {
                        job.Attempts++;
                        job.NextAttempt = DateTime.UtcNow.AddMinutes(Math.Min(60, job.Attempts * 2));
                        logger.LogWarning("Mail for order {Id} deferred: {Error}", job.OrderId, e.GetType().Name);
                    }
                    await db.SaveChangesAsync(token);
                }
                else await Task.Delay(1500, token);
            }
            catch (Exception e) when (!token.IsCancellationRequested)
            {
                logger.LogWarning("Mail service: {Error}", e.GetType().Name);
                await Task.Delay(3000, token);
            }
        }
    }
}
