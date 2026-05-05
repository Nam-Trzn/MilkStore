// ============================================
// FILE: PaymentController.cs
// Mô tả: Xử lý thanh toán qua MoMo
// Bao gồm:
//  - Tạo request thanh toán
//  - Nhận kết quả trả về từ MoMo (Return)
//  - Nhận thông báo từ MoMo (IPN)
// ============================================

using Microsoft.AspNetCore.Mvc;
using MilkStore.Models;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MilkStore.Controllers;

public class PaymentController : Controller
{
    private readonly MilkStoreContext db;

    // ============================
    // CẤU HÌNH MOMO (Sandbox/Test)
    // ============================
    private const string PartnerCode = "MOMO";
    private const string AccessKey = "F8BBA842ECF85";
    private const string SecretKey = "K951B6PE1waDMi640xX08PD3vg6EkVlz";
    private const string MomoEndpoint = "https://test-payment.momo.vn/v2/gateway/api/create";

    // URL nhận kết quả trả về
    private const string ReturnUrl = "https://.../Payment/MomoReturn";

    // URL MoMo gọi server → server
    private const string NotifyUrl = "https://.../Payment/MomoNotify";
    // ============================

    public PaymentController(MilkStoreContext db)
    {
        this.db = db;
    }

    // ============================================
    // GET: /Payment/CreatePayment
    // Mô tả:
    //  - Tạo request gửi sang MoMo
    //  - Ký chữ ký bảo mật (HMAC SHA256)
    //  - Redirect user sang trang thanh toán MoMo
    // ============================================
    public async Task<IActionResult> CreatePayment(int orderId)
    {
        // Lấy đơn hàng
        var order = db.Orders.FirstOrDefault(o => o.Id == orderId);
        if (order == null) return NotFound();

        // Tạo dữ liệu request
        string requestId = $"{PartnerCode}{DateTime.Now.Ticks}";
        string orderId_str = order.Id.ToString();
        string amount = ((long)order.TotalAmount).ToString();
        string orderInfo = $"Thanh toan don hang #{order.Id}";
        string extraData = "";
        string requestType = "payWithATM";

        // =============================
        // Tạo chữ ký (bảo mật)
        // =============================
        string rawHash = $"accessKey={AccessKey}" +
                         $"&amount={amount}" +
                         $"&extraData={extraData}" +
                         $"&ipnUrl={NotifyUrl}" +
                         $"&orderId={orderId_str}" +
                         $"&orderInfo={orderInfo}" +
                         $"&partnerCode={PartnerCode}" +
                         $"&redirectUrl={ReturnUrl}" +
                         $"&requestId={requestId}" +
                         $"&requestType={requestType}";

        string signature = ComputeHmacSha256(rawHash, SecretKey);

        // Body gửi sang MoMo
        var requestBody = new
        {
            partnerCode = PartnerCode,
            accessKey = AccessKey,
            requestId,
            amount,
            orderId = orderId_str,
            orderInfo,
            redirectUrl = ReturnUrl,
            ipnUrl = NotifyUrl,
            extraData,
            requestType,
            signature,
            lang = "vi"
        };

        // Gửi request
        using var httpClient = new HttpClient();
        var content = new StringContent(
            JsonSerializer.Serialize(requestBody),
            Encoding.UTF8,
            "application/json");

        var response = await httpClient.PostAsync(MomoEndpoint, content);
        var body = await response.Content.ReadAsStringAsync();

        // Parse JSON trả về
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        int resultCode = root.GetProperty("resultCode").GetInt32();

        if (resultCode == 0)
        {
            // Thành công → chuyển sang MoMo
            string payUrl = root.GetProperty("payUrl").GetString()!;
            return Redirect(payUrl);
        }

        // Thất bại
        TempData["Error"] = "Thanh toán thất bại";
        return RedirectToAction("Checkout", "Order");
    }

    // ============================================
    // GET: /Payment/MomoReturn
    // Mô tả:
    //  - MoMo redirect về sau khi thanh toán
    //  - Cập nhật trạng thái đơn hàng
    // ============================================
    public IActionResult MomoReturn()
    {
        var resultCode = Request.Query["resultCode"].ToString();
        var orderId = Request.Query["orderId"].ToString();

        var order = db.Orders.FirstOrDefault(o => o.Id.ToString() == orderId);
        if (order == null) return NotFound();

        // Nếu thành công
        if (resultCode == "0")
            order.Status = "Paid";
        else
            order.Status = "Failed";

        db.SaveChanges();

        return RedirectToAction("Success", "Order", new { id = order.Id });
    }

    // ============================================
    // POST: /Payment/MomoNotify
    // Mô tả:
    //  - MoMo gọi server → server
    //  - Dùng để backup xác nhận thanh toán
    // ============================================
    [HttpPost]
    public IActionResult MomoNotify()
    {
        return Ok();
    }

    // ============================================
    // Hàm tạo chữ ký HMAC SHA256
    // ============================================
    private static string ComputeHmacSha256(string message, string key)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(message));

        // Chuyển sang chuỗi hex
        return BitConverter.ToString(hash).Replace("-", "").ToLower();
    }
}