using System.ComponentModel;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.SemanticKernel;

namespace IntegrationAssistant.API.Plugins;

public class SyncDataPlugin
{
    private readonly AppDbContext _context;

    public SyncDataPlugin(AppDbContext context)
    {
        _context = context;
    }

    [KernelFunction("GetCompaniesByScore")]
    [Description("Belirli bir risk puanının altındaki, üstündeki veya tam o puana sahip şirketleri listeler.")]
    public async Task<string> GetCompaniesByScore(
        [Description("Filtrelenecek risk puanı (0-100 arası)")] int score,
        [Description("Filtre yönü: 'below' (altında), 'above' (üstünde), 'exact' (tam eşit)")] string operatorType)
    {
        if (score < 0 || score > 100) return "Hata: Puan 0 ile 100 arasında olmalıdır. Lütfen geçerli bir puan girin.";

        var query = _context.Companies.AsQueryable();
        
        query = operatorType.ToLower() switch
        {
            "below" => query.Where(c => c.Score < score),
            "above" => query.Where(c => c.Score > score),
            "exact" or "equal" or "eşit" => query.Where(c => c.Score == score),
            _ => query.Where(c => c.Score == score)
        };

        var companies = await query.Select(c => new { c.Id, c.Domain, c.Score }).Take(20).ToListAsync();
        return companies.Any() ? System.Text.Json.JsonSerializer.Serialize(companies) : "Bu kritere uygun şirket bulunamadı.";
    }

    [KernelFunction("GetCompanyByDomain")]
    [Description("Bir şirketin risk puanını veya genel bilgilerini adıyla veya alan adıyla (domain) arayarak getirir.")]
    public async Task<string> GetCompanyByDomain([Description("Aranacak alan adı (örn: example.test, missing.test)")] string domain)
    {
        if (string.IsNullOrWhiteSpace(domain)) return "Alan adı boş olamaz.";

        var normalizedDomain = domain.ToLower().Replace("http://", "").Replace("https://", "").Replace("www.", "").TrimEnd('/');

        var company = await _context.Companies
            .Where(c => c.NormalizedDomain == normalizedDomain || c.Domain.ToLower() == normalizedDomain)
            .Select(c => new { c.Id, c.Domain, c.NormalizedDomain, c.Score, c.LastSuccessfulSyncAt })
            .FirstOrDefaultAsync();

        return company != null ? System.Text.Json.JsonSerializer.Serialize(company) : $"'{domain}' isimli şirket veritabanında bulunamadı.";
    }

    [KernelFunction("GetSyncJobSummary")]
    [Description("En son senkronizasyon işinin (veya istenen işin) özetini (güncellenen, değişmeyen, eşleşmeyen, hatalı kayıt sayıları) getirir.")]
    public async Task<string> GetSyncJobSummary([Description("İş Kimliği (Opsiyonel, örn: J-001 veya 1). Belirtilmezse en son işi getirir.")] string? jobIdentifier = null)
    {
        var query = _context.SyncJobs.AsQueryable();
        
        if (!string.IsNullOrWhiteSpace(jobIdentifier))
        {
            var idStr = jobIdentifier.ToUpper().Replace("J-", "");
            if (int.TryParse(idStr, out int parsedId)) query = query.Where(j => j.Id == parsedId);
            else return "Geçersiz iş kimliği formatı.";
        }
        else
        {
            query = query.OrderByDescending(j => j.StartedAt);
        }

        var job = await query.FirstOrDefaultAsync();
        if (job == null) return "Henüz çalışmış bir senkronizasyon işlemi yok veya belirtilen iş bulunamadı."; // Q14

        return System.Text.Json.JsonSerializer.Serialize(new
        {
            JobId = job.Id,
            job.Status,
            job.UpdatedCount,
            UnchangedCount = job.UnchangedCount, // Q08
            job.UnmatchedCount,
            job.InvalidCount
        });
    }

    [KernelFunction("GetFailedRecords")]
    [Description("Son senkronizasyon işindeki veya belirtilen işteki başarısız (Failed, Invalid) ve eşleşmeyen (Unmatched) kayıtları listeler.")]
    public async Task<string> GetFailedRecords([Description("İş Kimliği (Opsiyonel, örn: J-001 veya 1). Belirtilmezse en son işin hatalarını getirir.")] string? jobIdentifier = null)
    {
        int jobId;
        if (!string.IsNullOrWhiteSpace(jobIdentifier))
        {
            var idStr = jobIdentifier.ToUpper().Replace("J-", "");
            if (!int.TryParse(idStr, out jobId)) return "Geçersiz iş kimliği formatı.";

            var jobExists = await _context.SyncJobs.AnyAsync(j => j.Id == jobId);
            if (!jobExists) return $"J-{jobId:D3} numaralı iş bulunamadı.";
        }
        else
        {
            var lastJob = await _context.SyncJobs.OrderByDescending(j => j.StartedAt).Select(j => j.Id).FirstOrDefaultAsync();
            if (lastJob == 0) return "Henüz çalışmış bir senkronizasyon işlemi yok.";
            jobId = lastJob;
        }

        var failedRecords = await _context.SyncJobResults
            .Where(r => r.JobId == jobId && (r.Outcome == "Failed" || r.Outcome == "Invalid" || r.Outcome == "Unmatched"))
            .Select(r => new { r.SourceRecordId, r.Outcome, r.ErrorSummary }) // Q13: ErrorSummary
            .ToListAsync();

        return failedRecords.Any() ? System.Text.Json.JsonSerializer.Serialize(failedRecords) : $"JobId {jobId} için başarısız kayıt bulunamadı.";
    }
}