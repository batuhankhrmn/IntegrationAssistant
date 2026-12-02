using IntegrationAssistant.Application.Services;
using IntegrationAssistant.Domain.Entities;

namespace IntegrationAssistant.API.Services;

public sealed class SelectableIntegrationSearchIndex : IIntegrationSearchIndex
{
    private readonly BackendFeatureState _featureState;
    private readonly ElasticsearchIntegrationSearchIndex _elasticsearch;
    private readonly SqlServerIntegrationSearchIndex _sqlServer;

    public SelectableIntegrationSearchIndex(
        BackendFeatureState featureState,
        ElasticsearchIntegrationSearchIndex elasticsearch,
        SqlServerIntegrationSearchIndex sqlServer)
    {
        _featureState = featureState;
        _elasticsearch = elasticsearch;
        _sqlServer = sqlServer;
    }

    public async Task RebuildAsync(CancellationToken cancellationToken = default)
    {
        await _featureState.ElasticsearchModeLock.WaitAsync(cancellationToken);
        try
        {
            if (_featureState.ElasticsearchEnabled)
            {
                await _elasticsearch.RebuildAsync(cancellationToken);
            }
        }
        finally
        {
            _featureState.ElasticsearchModeLock.Release();
        }
    }

    public async Task IndexCompanyAsync(Company company, CancellationToken cancellationToken = default)
    {
        await _featureState.ElasticsearchModeLock.WaitAsync(cancellationToken);
        try
        {
            if (_featureState.ElasticsearchEnabled)
            {
                await _elasticsearch.IndexCompanyAsync(company, cancellationToken);
            }
        }
        finally
        {
            _featureState.ElasticsearchModeLock.Release();
        }
    }

    public async Task IndexCompaniesAsync(
        IAsyncEnumerable<Company> companies,
        CancellationToken cancellationToken = default)
    {
        await _featureState.ElasticsearchModeLock.WaitAsync(cancellationToken);
        try
        {
            if (_featureState.ElasticsearchEnabled)
            {
                await _elasticsearch.IndexCompaniesAsync(companies, cancellationToken);
            }
        }
        finally
        {
            _featureState.ElasticsearchModeLock.Release();
        }
    }

    public async Task IndexSyncResultsAsync(
        IEnumerable<SyncJobResult> results,
        CancellationToken cancellationToken = default)
    {
        await _featureState.ElasticsearchModeLock.WaitAsync(cancellationToken);
        try
        {
            if (_featureState.ElasticsearchEnabled)
            {
                await _elasticsearch.IndexSyncResultsAsync(results, cancellationToken);
            }
        }
        finally
        {
            _featureState.ElasticsearchModeLock.Release();
        }
    }

    public Task<IReadOnlyList<IntegrationSearchResult>> SearchAsync(
        string query,
        int limit,
        string? documentType = null,
        CancellationToken cancellationToken = default) =>
        _featureState.ElasticsearchEnabled
            ? _elasticsearch.SearchAsync(query, limit, documentType, cancellationToken)
            : _sqlServer.SearchAsync(query, limit, documentType, cancellationToken);
}
