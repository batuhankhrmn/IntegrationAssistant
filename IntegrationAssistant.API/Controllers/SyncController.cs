using System;
using System.Linq;
using System.Threading.Tasks;
using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationAssistant.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SyncController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IServiceScopeFactory _scopeFactory;

    public SyncController(AppDbContext context, IServiceScopeFactory scopeFactory)
    {
        _context = context;
        _scopeFactory = scopeFactory;
    }

    [HttpPost("trigger")]
    public async Task<IActionResult> TriggerSync()
    {
        var isSyncRunning = await _context.SyncJobs
            .AnyAsync(j => j.Status == "Running" || j.Status == "Pending");

        if (isSyncRunning)
        {
            return Conflict(new { Message = "Şu anda devam eden veya sıraya alınmış bir senkronizasyon işlemi zaten var. Lütfen bitmesini bekleyin." });
        }
        
        var job = new SyncJob
        {
            Status = "Pending",
            StartedAt = DateTime.UtcNow
        };
        _context.SyncJobs.Add(job);
        await _context.SaveChangesAsync();

        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var bgContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var currentJob = await bgContext.SyncJobs.FindAsync(job.Id);

            if (currentJob != null)
            {
                try
                {
                    currentJob.Status = "Running";
                    await bgContext.SaveChangesAsync();

                    var clientFactory = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
                    var client = clientFactory.CreateClient("MockApi");
                    
                    var response = await client.GetAsync("companies"); 

                    currentJob.Status = "Completed";
                }
                catch (Exception ex)
                {
                    currentJob.Status = "Failed";

                    Console.WriteLine($"\n[BAĞLANTI HATASI] {ex.Message}\n");
                }
                finally
                {
                    currentJob.FinishedAt = DateTime.UtcNow;
                    await bgContext.SaveChangesAsync();
                }
            }
        });

        return Accepted(new 
        { 
            Message = "Senkronizasyon işlemi arka planda başarıyla başlatıldı.", 
            JobId = job.Id,
            Status = job.Status
        });
    }

    [HttpPost("retry/{sourceRecordId}")]
    public async Task<IActionResult> RetryFailedRecord(string sourceRecordId)
    {
        var lastResult = await _context.SyncJobResults
            .Where(r => r.SourceRecordId == sourceRecordId)
            .OrderByDescending(r => r.Id)
            .FirstOrDefaultAsync();

        if (lastResult == null)
            return NotFound(new { Error = $"Kaynak ID {sourceRecordId} için geçmiş işlem bulunamadı." });

        if (lastResult.Outcome == "Success")
            return BadRequest(new { Error = $"Kaynak ID {sourceRecordId} zaten başarılı şekilde senkronize edilmiş. Yeniden denemeye gerek yok." });

        var job = new SyncJob
        {
            Status = "Pending-ManualRetry",
            StartedAt = DateTime.UtcNow
        };
        _context.SyncJobs.Add(job);
        await _context.SaveChangesAsync();

        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var bgContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var currentJob = await bgContext.SyncJobs.FindAsync(job.Id);

            if (currentJob != null)
            {
                try
                {
                    currentJob.Status = "Running";
                    await bgContext.SaveChangesAsync();

                    currentJob.Status = "Completed";
                }
                catch
                {
                    currentJob.Status = "Failed";
                }
                finally
                {
                    currentJob.FinishedAt = DateTime.UtcNow;
                    await bgContext.SaveChangesAsync();
                }
            }
        });

        return Accepted(new 
        { 
            Message = $"Kaynak ID {sourceRecordId} için manuel yeniden deneme işlemi başlatıldı.", 
            JobId = job.Id
        });
    }

    [HttpGet("jobs")]
    public async Task<IActionResult> GetJobs()
    {
        var jobs = await _context.SyncJobs
            .OrderByDescending(j => j.StartedAt)
            .Select(j => new 
            { 
                j.Id, 
                j.Status, 
                j.StartedAt, 
                j.FinishedAt,
                j.UpdatedCount, 
                j.UnchangedCount,
                j.UnmatchedCount,
                j.InvalidCount,
                j.FailedCount
            })
            .ToListAsync();

        return Ok(jobs);
    }

    [HttpGet("jobs/{jobId}/errors")]
    public async Task<IActionResult> GetJobErrors(int jobId)
    {
        var errors = await _context.SyncJobResults
            .Where(r => r.JobId == jobId && (r.Outcome == "Failed" || r.Outcome == "Invalid" || r.Outcome == "Unmatched"))
            .Select(r => new 
            { 
                r.SourceRecordId, 
                r.Outcome, 
                r.ErrorSummary,
                r.RetryCount
            })
            .ToListAsync();

        return Ok(errors);
    }
}