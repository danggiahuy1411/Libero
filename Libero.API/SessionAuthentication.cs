using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Libero.API.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Libero.API;

public sealed class Sessions(IMemoryCache cache)
{
    private sealed record Session(int UserId, string PasswordVersion, Guid AccessVersion);

    public string Create(Libero.Shared.Models.User user)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set(token, new Session(user.Id, user.PasswordHash, user.AccessVersion), TimeSpan.FromHours(2));
        return token;
    }

    public void Revoke(string token) => cache.Remove(token);

    public async Task<ClaimsPrincipal?> ResolveAsync(string token, AppDbContext db, CancellationToken ct)
    {
        if (cache.Get<Session>(token) is not { } session) return null;
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == session.UserId && u.IsActive)
            .Select(u => new { u.PasswordHash, u.Role.RoleName, u.AccessVersion })
            .SingleOrDefaultAsync(ct);
        if (user == null || user.PasswordHash != session.PasswordVersion || user.AccessVersion != session.AccessVersion)
        {
            Revoke(token);
            return null;
        }

        return new ClaimsPrincipal(new ClaimsIdentity(new Claim[]
        {
            new(ClaimTypes.NameIdentifier, session.UserId.ToString()),
            new(ClaimTypes.Role, user.RoleName)
        }, "Bearer"));
    }
}

public sealed class SessionAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, Sessions sessions, AppDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            || !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            || header.Parameter is not { Length: 64 } token)
            return AuthenticateResult.NoResult();

        var principal = await sessions.ResolveAsync(token, db, Context.RequestAborted);
        if (principal == null) return AuthenticateResult.Fail("Invalid session");
        Context.Items[typeof(Sessions)] = token;
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
