namespace IntegrationAssistant.API.Services;

public sealed class BackendFeatureState
{
    private volatile bool _redisEnabled;
    private volatile bool _elasticsearchEnabled;

    public BackendFeatureState(IConfiguration configuration)
    {
        _redisEnabled = configuration.GetValue("Redis:Enabled", true);
        _elasticsearchEnabled = configuration.GetValue("Elasticsearch:Enabled", true);
    }

    public bool RedisEnabled
    {
        get => _redisEnabled;
        set => _redisEnabled = value;
    }

    public bool ElasticsearchEnabled
    {
        get => _elasticsearchEnabled;
        set => _elasticsearchEnabled = value;
    }

    public SemaphoreSlim ElasticsearchModeLock { get; } = new(1, 1);
}
