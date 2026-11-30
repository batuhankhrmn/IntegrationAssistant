using IntegrationAssistant.API.Plugins;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace IntegrationAssistant.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly AppDbContext _context;

    public ChatController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt)) return BadRequest("Soru boş olamaz.");

        // Kernel ve Ollama bağlantısı (Tool calling destekleyen llama3.1 gibi bir model yüklü olmalı)
        var builder = Kernel.CreateBuilder();
        builder.AddOpenAIChatCompletion(
            modelId: "llama3.1",
            apiKey: "ignore",
            endpoint: new Uri("http://localhost:11434/v1")
        );

        // Kernel'ı derle ve salt okunur aracımızı içine ekle
        var kernel = builder.Build();
        kernel.Plugins.AddFromObject(new SyncDataPlugin(_context), "SyncDataPlugin");

        var chatCompletionService = kernel.GetRequiredService<IChatCompletionService>();
        
        var history = new ChatHistory("Sen bir entegrasyon asistanısın. Türkçe cevap ver. Veritabanında olmayan bir bilgiyi asla uydurma. Her zaman verilen araçları (tools) kullanarak gerçek veriye ulaş ve kaynak iş/şirket kimliklerini (ID) yanıtında belirt.");
        history.AddUserMessage(request.Prompt);

        var executionSettings = new OpenAIPromptExecutionSettings
        {
            ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions
        };

        try
        {
            var result = await chatCompletionService.GetChatMessageContentAsync(history, executionSettings, kernel);
            return Ok(new { Answer = result.Content });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { Error = "Asistan yanıt üretirken bir hata oluştu.", Detail = ex.Message });
        }
    }
}

public class ChatRequest
{
    public string Prompt { get; set; } = string.Empty;
}