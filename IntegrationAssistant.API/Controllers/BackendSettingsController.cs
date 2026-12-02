using IntegrationAssistant.API.Services;
using IntegrationAssistant.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace IntegrationAssistant.API.Controllers;

[ApiController]
[Route("api/settings/backends")]
public sealed class BackendSettingsController : ControllerBase
{
    private readonly BackendFeatureState _featureState;
    private readonly ICompanyCacheInvalidator _cacheInvalidator;
    private readonly ElasticsearchIntegrationSearchIndex _elasticsearch;

    public BackendSettingsController(
        BackendFeatureState featureState,
        ICompanyCacheInvalidator cacheInvalidator,
        ElasticsearchIntegrationSearchIndex elasticsearch)
    {
        _featureState = featureState;
        _cacheInvalidator = cacheInvalidator;
        _elasticsearch = elasticsearch;
    }

    [HttpGet]
    public IActionResult Get() => Ok(new
    {
        redisEnabled = _featureState.RedisEnabled,
        elasticsearchEnabled = _featureState.ElasticsearchEnabled
    });

    [HttpPut("redis")]
    public async Task<IActionResult> SetRedis(
        [FromBody] SetBackendEnabledRequest request,
        CancellationToken cancellationToken)
    {
        _featureState.RedisEnabled = request.Enabled;
        if (request.Enabled)
        {
            await _cacheInvalidator.InvalidateAsync(cancellationToken);
        }

        return Ok(new { redisEnabled = _featureState.RedisEnabled });
    }

    [HttpPut("elasticsearch")]
    public async Task<IActionResult> SetElasticsearch(
        [FromBody] SetBackendEnabledRequest request,
        CancellationToken cancellationToken)
    {
        await _featureState.ElasticsearchModeLock.WaitAsync(cancellationToken);
        try
        {
            if (request.Enabled && !_featureState.ElasticsearchEnabled)
            {
                await _elasticsearch.RebuildAsync(cancellationToken);
            }

            _featureState.ElasticsearchEnabled = request.Enabled;
        }
        finally
        {
            _featureState.ElasticsearchModeLock.Release();
        }

        return Ok(new { elasticsearchEnabled = _featureState.ElasticsearchEnabled });
    }
}

public sealed class SetBackendEnabledRequest
{
    public bool Enabled { get; init; }
}
