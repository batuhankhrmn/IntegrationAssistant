using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Domain.Interfaces;
using IntegrationAssistant.Infrastructure.Data;

namespace IntegrationAssistant.Infrastructure.Repositories;

public class SyncJobRepository : ISyncJobRepository
{
    private readonly AppDbContext _context;

    public SyncJobRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<SyncJob> CreateJobAsync()
    {
        var job = new SyncJob { StartedAt = DateTime.UtcNow, Status = "Running" };
        await _context.SyncJobs.AddAsync(job);
        await _context.SaveChangesAsync();
        return job;
    }

    public async Task UpdateJobAsync(SyncJob job)
    {
        _context.SyncJobs.Update(job);
        await _context.SaveChangesAsync();
    }
}