// ============================================
// FILE: ChatbotController.cs
// Mô tả: API chatbot AI tư vấn khách hàng
// Công nghệ:
//  - REST API
//  - Gọi API Groq (LLM)
// ============================================

using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;

namespace MilkStore.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ChatbotController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    // Inject service
    public ChatbotController(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    // ============================================
    // POST: /api/chatbot/chat
    // Mô tả:
    //  - Nhận tin nhắn từ user
    //  - Gửi tới AI
    //  - Trả lời lại
    // ============================================
    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] ChatRequest request)
    {
        // Kiểm tra input
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { error = "Tin nhắn không được để trống." });

        var apiKey = _configuration["Groq:ApiKey"] ?? "";

        try
        {
            var client = _httpClientFactory.CreateClient();

            // Prompt định nghĩa AI
            var systemPrompt =
                "Bạn là trợ lý tư vấn MilkStore. Trả lời ngắn gọn, thân thiện bằng tiếng Việt.";

            // Payload gửi lên AI
            var payload = new
            {
                model = "llama-3.1-8b-instant",
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = request.Message }
                }
            };

            var json = JsonSerializer.Serialize(payload);

            var httpRequest = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.groq.com/openai/v1/chat/completions");

            httpRequest.Headers.Add("Authorization", $"Bearer {apiKey}");
            httpRequest.Content = new StringContent(json, Encoding.UTF8, "application/json");

            // Gửi request
            var response = await client.SendAsync(httpRequest);

            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                return StatusCode(500, new { error = "Lỗi AI." });

            // Parse JSON trả về
            using var doc = JsonDocument.Parse(responseBody);

            var text = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            return Ok(new { reply = text });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

// Model nhận request từ client
public class ChatRequest
{
    public string Message { get; set; } = "";
}