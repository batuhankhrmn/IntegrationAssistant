using IntegrationAssistant.MockApi.Models;
using Microsoft.AspNetCore.Mvc;

namespace IntegrationAssistant.MockApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProviderController : ControllerBase
{
    private static readonly List<ProviderCompany> _mockData = GenerateMockData();

    [HttpGet("companies")]
    public IActionResult GetCompanies([FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var simulateError = Request.Headers["X-Simulate-Error"].FirstOrDefault();
        if (simulateError == "429") return StatusCode(429, "Too Many Requests - Rate Limit Exceeded");
        if (simulateError == "500") return StatusCode(500, "Internal Server Error");

        var totalItems = _mockData.Count;
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        var items = _mockData
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var response = new PaginatedResponse<ProviderCompany>
        {
            CurrentPage = page,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = items
        };

        return Ok(response);
    }

    private static List<ProviderCompany> GenerateMockData()
    {
        var list = new List<ProviderCompany>();
        
        for (int i = 1; i <= 20; i++)
            list.Add(new ProviderCompany { Domain = $"techinnovators{i}.com", RiskScore = Random.Shared.Next(10, 95) });

        for (int i = 1; i <= 5; i++)
            list.Add(new ProviderCompany { Domain = $"newvendor{i}.net", RiskScore = 50 });

        for (int i = 1; i <= 5; i++)
            list.Add(new ProviderCompany { Domain = $" PRoblematic-corp{i}.com.tr  ", RiskScore = 15 });

        return list;
    }
}