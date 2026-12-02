using IntegrationAssistant.Domain.Entities;

namespace IntegrationAssistant.Application.Services;

public interface IIntegrationSearchIndex
{
    Task RebuildAsync(CancellationToken cancellationToken = default);
    Task IndexCompanyAsync(Company company, CancellationToken cancellationToken = default);
    Task IndexCompaniesAsync(
        IAsyncEnumerable<Company> companies,
        CancellationToken cancellationToken = default);
    Task IndexSyncResultsAsync(IEnumerable<SyncJobResult> results, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IntegrationSearchResult>> SearchAsync(
        string query,
        int limit,
        string? documentType = null,
        CancellationToken cancellationToken = default);
}

public sealed class IntegrationSearchResult
{
    public string DocumentType { get; init; } = string.Empty;
    public int? CompanyId { get; init; }
    public string? Name { get; init; }
    public string? Domain { get; init; }
    public int? Score { get; init; }
    public DateTime? LastSuccessfulSyncAt { get; init; }
    public int? JobId { get; init; }
    public string? SourceRecordId { get; init; }
    public string? Outcome { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorSummary { get; init; }
    public DateTime? JobStartedAt { get; init; }
    public bool IsDeleted { get; init; }
}
