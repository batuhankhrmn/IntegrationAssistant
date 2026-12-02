using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Domain.Interfaces;

namespace IntegrationAssistant.Application.Services;

public class SyncService : ISyncService
{
    private readonly IProviderService _providerService;
    private readonly ICompanyRepository _companyRepo;
    private readonly ISyncJobRepository _jobRepo;
    private readonly ICompanyCacheInvalidator _cacheInvalidator;
    private readonly IIntegrationSearchIndex _searchIndex;

    public SyncService(
        IProviderService providerService,
        ICompanyRepository companyRepo,
        ISyncJobRepository jobRepo,
        ICompanyCacheInvalidator cacheInvalidator,
        IIntegrationSearchIndex searchIndex)
    {
        _providerService = providerService;
        _companyRepo = companyRepo;
        _jobRepo = jobRepo;
        _cacheInvalidator = cacheInvalidator;
        _searchIndex = searchIndex;
    }

    public async Task RunSyncAsync()
    {
        var job = await _jobRepo.CreateJobAsync();
        int currentPage = 1;
        int totalPages = 1;

        try
        {
            do
            {
                var response = await _providerService.GetCompaniesAsync(currentPage, 10);
                if (response == null) break;
                
                totalPages = response.TotalPages;

                foreach (var item in response.Items)
                {
                    var normalizedDomain = DomainNormalizer.Normalize(item.Domain);
                    if (string.IsNullOrWhiteSpace(normalizedDomain))
                    {
                        job.InvalidCount++;
                        job.JobResults.Add(new SyncJobResult { SourceRecordId = item.Domain, Outcome = "Invalid", ErrorSummary = "Geçersiz Domain" });
                        continue;
                    }

                    var company = await _companyRepo.GetByDomainAsync(normalizedDomain);
                    if (company == null)
                    {
                        job.UnmatchedCount++;
                        job.JobResults.Add(new SyncJobResult { SourceRecordId = item.Domain, Outcome = "Unmatched", ErrorSummary = "Şirket bulunamadı" });
                        continue;
                    }

                    if (company.Score != item.RiskScore)
                    {
                        company.Score = item.RiskScore;
                        company.LastSuccessfulSyncAt = DateTime.UtcNow;
                        await _companyRepo.UpdateAsync(company);
                        
                        job.UpdatedCount++;
                        job.JobResults.Add(new SyncJobResult { CompanyId = company.Id, Outcome = "Updated" });
                    }
                    else
                    {
                        job.UnchangedCount++;
                        job.JobResults.Add(new SyncJobResult { CompanyId = company.Id, Outcome = "Unchanged" });
                    }
                }
                currentPage++;
                
            } while (currentPage <= totalPages);

            await _companyRepo.SaveChangesAsync();

            job.Status = "Completed";
            job.FinishedAt = DateTime.UtcNow;
            await _jobRepo.UpdateJobAsync(job);
            if (job.UpdatedCount > 0)
            {
                await _cacheInvalidator.InvalidateAsync();
            }
            await _searchIndex.IndexSyncResultsAsync(job.JobResults);
        }
        catch (Exception ex)
        {
            job.Status = "Failed";
            job.FinishedAt = DateTime.UtcNow;
            job.JobResults.Add(new SyncJobResult { Outcome = "Failed", ErrorSummary = ex.Message });
            await _jobRepo.UpdateJobAsync(job);
            if (job.UpdatedCount > 0)
            {
                await _cacheInvalidator.InvalidateAsync();
            }
            await _searchIndex.IndexSyncResultsAsync(job.JobResults);
        }
    }
}