using IntegrationAssistant.Domain.Entities;

namespace IntegrationAssistant.Domain.Interfaces;

public interface ISyncJobRepository
{
    Task<SyncJob> CreateJobAsync();
    Task UpdateJobAsync(SyncJob job);
}