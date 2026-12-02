using IntegrationAssistant.Application.Services;
using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IntegrationAssistant.API.Services;

public sealed class SqlServerIntegrationSearchIndex : IIntegrationSearchIndex
{
    private readonly AppDbContext _dbContext;

    public SqlServerIntegrationSearchIndex(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task RebuildAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task IndexCompanyAsync(Company company, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task IndexCompaniesAsync(
        IAsyncEnumerable<Company> companies,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task IndexSyncResultsAsync(
        IEnumerable<SyncJobResult> results,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public async Task<IReadOnlyList<IntegrationSearchResult>> SearchAsync(
        string query,
        int limit,
        string? documentType = null,
        CancellationToken cancellationToken = default)
    {
        var matches = new List<IntegrationSearchResult>();

        if (string.IsNullOrWhiteSpace(documentType) || documentType == "company")
        {
            var companyQuery = _dbContext.Companies
                .AsNoTracking()
                .Where(company => !company.IsDeleted);
            companyQuery = query.Contains('.')
                ? companyQuery.Where(company =>
                    company.Domain == query ||
                    company.NormalizedDomain == query.ToLowerInvariant())
                : companyQuery.Where(company =>
                    company.Name.Contains(query) ||
                    company.Domain.Contains(query) ||
                    company.NormalizedDomain.Contains(query));

            var companies = await companyQuery
                .OrderByDescending(company => company.LastSuccessfulSyncAt)
                .Take(limit)
                .Select(company => new IntegrationSearchResult
                {
                    DocumentType = "company",
                    CompanyId = company.Id,
                    Name = company.Name,
                    Domain = company.Domain,
                    Score = company.Score,
                    LastSuccessfulSyncAt = company.LastSuccessfulSyncAt,
                    IsDeleted = company.IsDeleted
                })
                .ToListAsync(cancellationToken);

            matches.AddRange(companies);
        }

        if (string.IsNullOrWhiteSpace(documentType) || documentType == "syncResult")
        {
            var results = await _dbContext.SyncJobResults
                .AsNoTracking()
                .Where(result =>
                    (result.SourceRecordId != null && result.SourceRecordId.Contains(query)) ||
                    result.Outcome.Contains(query) ||
                    (result.ErrorCode != null && result.ErrorCode.Contains(query)) ||
                    (result.ErrorSummary != null && result.ErrorSummary.Contains(query)))
                .OrderByDescending(result => result.Job.StartedAt)
                .Take(limit)
                .Select(result => new IntegrationSearchResult
                {
                    DocumentType = "syncResult",
                    JobId = result.JobId,
                    SourceRecordId = result.SourceRecordId,
                    Outcome = result.Outcome,
                    ErrorCode = result.ErrorCode,
                    ErrorSummary = result.ErrorSummary,
                    JobStartedAt = result.Job.StartedAt
                })
                .ToListAsync(cancellationToken);

            matches.AddRange(results);
        }

        return matches
            .OrderByDescending(result => result.JobStartedAt ?? result.LastSuccessfulSyncAt)
            .Take(limit)
            .ToList();
    }
}
