using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Libero.API.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Route("api/vnpay")]
public sealed class Gateway(AppDbContext db, IConfiguration config) : ControllerBase
{
    public static bool Ready(IConfiguration c) =>
        !string.IsNullOrWhiteSpace(c["Vnpay:Merchant"]) && !string.IsNullOrWhiteSpace(c["Vnpay:Secret"]) &&
        Uri.TryCreate(c["Vnpay:ReturnUrl"], UriKind.Absolute, out var url) && url.Scheme == "https";

    private static string Encode(Dictionary<string,string> values) =>
        string.Join("&", values.Where(v => v.Value.Length > 0).OrderBy(v => v.Key, StringComparer.Ordinal)
            .Select(v => $"{WebUtility.UrlEncode(v.Key)}={WebUtility.UrlEncode(v.Value)}"));

    private byte[] Sign(string query) => HMACSHA512.HashData(Encoding.UTF8.GetBytes(config["Vnpay:Secret"]!), Encoding.UTF8.GetBytes(query));

    [HttpGet("{id:int}"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Link(int id)
    {
        int user = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.CustomerId == user);
        if (order == null) return NotFound();
        if (!Ready(config) || order.PaymentRef == null || order.TransactionNo != null || order.Status != "Pending"
            || order.OrderDate.AddMinutes(15) <= DateTime.UtcNow) return Conflict("Đơn không thể thanh toán. Kiểm tra trạng thái hoặc hủy đơn hết hạn.");
        var query = Encode(new()
        {
            ["vnp_Version"]="2.1.0", ["vnp_Command"]="pay", ["vnp_TmnCode"]=config["Vnpay:Merchant"]!,
            ["vnp_Amount"]=((long)(order.TotalPrice * 100)).ToString(CultureInfo.InvariantCulture),
            ["vnp_CurrCode"]="VND", ["vnp_TxnRef"]=order.PaymentRef, ["vnp_OrderInfo"]=$"Libero {id}",
            ["vnp_OrderType"]="other", ["vnp_Locale"]="vn", ["vnp_ReturnUrl"]=config["Vnpay:ReturnUrl"]!,
            ["vnp_IpAddr"]=HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "127.0.0.1",
            ["vnp_CreateDate"]=order.OrderDate.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"]=order.OrderDate.AddHours(7).AddMinutes(15).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)
        });
        var host = config.GetValue<bool>("Vnpay:Live") ? "pay.vnpay.vn" : "sandbox.vnpayment.vn";
        return Ok(new { url = $"https://{host}/paymentv2/vpcpay.html?{query}&vnp_SecureHash={Convert.ToHexStringLower(Sign(query))}" });
    }

    [HttpGet("return"), AllowAnonymous]
    public string Return() => "Mở Libero và kiểm tra trạng thái thanh toán trong mục Dịch vụ.";

    [HttpGet("ipn"), AllowAnonymous]
    public async Task<IActionResult> Ipn(CancellationToken ct)
    {
        IActionResult Reply(string code, string message) => new JsonResult(new Dictionary<string,string> { ["RspCode"]=code, ["Message"]=message });
        if (!Ready(config) || Request.Query.Any(q => q.Value.Count != 1)) return Reply("97","Invalid");
        var data = Request.Query.Where(q => q.Key.StartsWith("vnp_", StringComparison.Ordinal))
            .ToDictionary(q => q.Key, q => q.Value.ToString());
        data.Remove("vnp_SecureHashType");
        if (!data.Remove("vnp_SecureHash", out var hash) || hash.Length != 128 || !hash.All(Uri.IsHexDigit)
            || !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash), Sign(Encode(data)))
            || data.GetValueOrDefault("vnp_TmnCode") != config["Vnpay:Merchant"]) return Reply("97","Invalid");
        if (!data.TryGetValue("vnp_TxnRef", out var reference) || reference.Length != 32) return Reply("01","Unknown");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var order = await db.Orders.FromSqlInterpolated($"SELECT * FROM \"Orders\" WHERE \"PaymentRef\" = {reference} FOR UPDATE").SingleOrDefaultAsync(ct);
        if (order == null) return Reply("01","Unknown");
        if (data.GetValueOrDefault("vnp_Amount") != ((long)(order.TotalPrice*100)).ToString(CultureInfo.InvariantCulture)) return Reply("04","Amount");
        if (order.TransactionNo != null) return Reply("02","Processed");
        if (data.GetValueOrDefault("vnp_ResponseCode") != "00" || data.GetValueOrDefault("vnp_TransactionStatus") != "00") return Reply("00","Not paid");
        if (!data.TryGetValue("vnp_TransactionNo", out var number) || string.IsNullOrWhiteSpace(number)) return Reply("99","Missing transaction");
        order.TransactionNo = number;
        if (order.Status == "Cancelled") order.CaseState = "RefundDue";
        if (order.CaseState == "RefundDue")
            await db.NotifyRole("Admin","order",$"Cần hoàn tiền #{order.Id}",$"VNPAY đã thu {order.TotalPrice:N0} đ sau khi hủy.",ct);
        db.Notify(order.CustomerId!.Value, "order", $"VNPAY #{order.Id}", order.CaseState == "RefundDue" ? "Đã nhận tiền sau hủy, chờ hoàn tiền." : "Thanh toán thành công.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Reply("00","Success");
    }
}
