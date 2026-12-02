using IntegrationAssistant.Application.Services;
using IntegrationAssistant.API.Services;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace IntegrationAssistant.API.Controllers;

[ApiController]
[Route("api/search")]
public sealed class SearchController : ControllerBase
{
    private readonly IIntegrationSearchIndex _searchIndex;
    private readonly BackendFeatureState _featureState;

    public SearchController(IIntegrationSearchIndex searchIndex, BackendFeatureState featureState)
    {
        _searchIndex = searchIndex;
        _featureState = featureState;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? q,
        [FromQuery] int limit = 20,
        [FromQuery] string? type = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest(new { Error = "Arama terimi boş olamaz." });
        }

        var stopwatch = Stopwatch.StartNew();
        var results = await _searchIndex.SearchAsync(
            q.Trim(),
            Math.Clamp(limit, 1, 100),
            type,
            cancellationToken);
        stopwatch.Stop();
        Response.Headers["X-Search-Backend"] = _featureState.ElasticsearchEnabled
            ? "Elasticsearch"
            : "SQL Server";
        Response.Headers["X-Search-Duration-Ms"] = stopwatch.Elapsed.TotalMilliseconds.ToString("F2");
        return Ok(results);
    }
}
