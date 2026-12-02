using IntegrationAssistant.Application.Services;

namespace IntegrationAssistant.API.Services;

public sealed class ElasticsearchIndexStartupService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ElasticsearchIndexStartupService(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var searchIndex = scope.ServiceProvider.GetRequiredService<IIntegrationSearchIndex>();
        await searchIndex.RebuildAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
