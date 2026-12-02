using IntegrationAssistant.Application.Services;
using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;

namespace IntegrationAssistant.API.Services;

public static class CompanyCacheKeys
{
    public const string AllCompanies = "companies:list:v1";
    public const string PagesGeneration = "companies:pages:generation:v1";

    public static string Page(string generation, int page, int pageSize) =>
        $"companies:page:{generation}:{page}:{pageSize}";
}

public sealed class RedisCompanyCacheInvalidator : ICompanyCacheInvalidator
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<RedisCompanyCacheInvalidator> _logger;
    private readonly BackendFeatureState _featureState;

    public RedisCompanyCacheInvalidator(
        IDistributedCache cache,
        ILogger<RedisCompanyCacheInvalidator> logger,
        BackendFeatureState featureState)
    {
        _cache = cache;
        _logger = logger;
        _featureState = featureState;
    }

    public async Task InvalidateAsync(CancellationToken cancellationToken = default)
    {
        if (!_featureState.RedisEnabled)
        {
            return;
        }

        try
        {
            await Task.WhenAll(
                _cache.RemoveAsync(CompanyCacheKeys.AllCompanies, cancellationToken),
                _cache.RemoveAsync(CompanyCacheKeys.PagesGeneration, cancellationToken));
        }
        catch (RedisException exception)
        {
            _logger.LogError(exception, "Redis şirket önbelleği temizlenemedi.");
        }
    }
}
