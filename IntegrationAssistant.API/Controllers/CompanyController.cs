using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Infrastructure.Data;
using IntegrationAssistant.API.Services;
using IntegrationAssistant.Application.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Text.Json;

namespace IntegrationAssistant.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CompanyController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IDistributedCache _cache;
    private readonly ICompanyCacheInvalidator _cacheInvalidator;
    private readonly IIntegrationSearchIndex _searchIndex;
    private readonly BackendFeatureState _featureState;
    private static readonly JsonSerializerOptions CacheJsonOptions = new(JsonSerializerDefaults.Web);

    public CompanyController(
        AppDbContext context,
        IDistributedCache cache,
        ICompanyCacheInvalidator cacheInvalidator,
        IIntegrationSearchIndex searchIndex,
        BackendFeatureState featureState)
    {
        _context = context;
        _cache = cache;
        _cacheInvalidator = cacheInvalidator;
        _searchIndex = searchIndex;
        _featureState = featureState;
    }

    [HttpGet]
    public async Task<IActionResult> GetCompanies(CancellationToken cancellationToken)
    {
        if (_featureState.RedisEnabled)
        {
            var cachedCompanies = await _cache.GetStringAsync(
                CompanyCacheKeys.AllCompanies,
                cancellationToken);
            if (cachedCompanies is not null)
            {
                return Ok(JsonSerializer.Deserialize<List<CompanyListItem>>(cachedCompanies, CacheJsonOptions));
            }
        }

        var companies = await _context.Companies
            .Where(c => c.IsDeleted == false)
            .OrderBy(c => c.Domain)
            .Select(c => new 
            { 
                c.Id, 
                c.Domain, 
                c.Score, 
                c.LastSuccessfulSyncAt 
            })
            .ToListAsync();

        if (_featureState.RedisEnabled)
        {
            await _cache.SetStringAsync(
                CompanyCacheKeys.AllCompanies,
                JsonSerializer.Serialize(companies, CacheJsonOptions),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2)
                },
                cancellationToken);
        }

        return Ok(companies);
    }

    [HttpGet("page")]
    public async Task<ActionResult<CompanyPageResponse>> GetCompanyPage(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            return BadRequest("Sayfa en az 1, sayfa boyutu ise 1 ile 100 arasında olmalıdır.");
        }

        var stopwatch = Stopwatch.StartNew();
        var redisEnabled = _featureState.RedisEnabled;
        string? pageCacheKey = null;
        if (redisEnabled)
        {
            var generation = await _cache.GetStringAsync(
                CompanyCacheKeys.PagesGeneration,
                cancellationToken);
            if (generation is null)
            {
                generation = Guid.NewGuid().ToString("N");
                await _cache.SetStringAsync(
                    CompanyCacheKeys.PagesGeneration,
                    generation,
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1)
                    },
                    cancellationToken);
            }

            pageCacheKey = CompanyCacheKeys.Page(generation, page, pageSize);
            var cachedPage = await _cache.GetStringAsync(pageCacheKey, cancellationToken);
            if (cachedPage is not null)
            {
                var cachedResponse = JsonSerializer.Deserialize<CompanyPageResponse>(cachedPage, CacheJsonOptions)
                    ?? throw new InvalidDataException("Redis şirket sayfası önbelleği geçersiz.");
                stopwatch.Stop();
                return Ok(cachedResponse with
                {
                    DataSource = "Redis",
                    CacheHit = true,
                    DurationMilliseconds = stopwatch.Elapsed.TotalMilliseconds
                });
            }
        }

        var activeCompanies = _context.Companies
            .AsNoTracking()
            .Where(company => !company.IsDeleted);
        var summary = await activeCompanies
            .GroupBy(_ => 1)
            .Select(group => new
            {
                TotalCount = group.Count(),
                HighRiskCount = group.Count(company => company.Score >= 70)
            })
            .SingleOrDefaultAsync(cancellationToken);
        var totalCount = summary?.TotalCount ?? 0;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        var currentPage = Math.Min(page, totalPages);
        var items = await activeCompanies
            .OrderBy(company => company.Domain)
            .ThenBy(company => company.Id)
            .Skip((currentPage - 1) * pageSize)
            .Take(pageSize)
            .Select(company => new CompanyListItem
            {
                Id = company.Id,
                Domain = company.Domain,
                Score = company.Score,
                LastSuccessfulSyncAt = company.LastSuccessfulSyncAt
            })
            .ToListAsync(cancellationToken);

        var response = new CompanyPageResponse(
            items,
            totalCount,
            summary?.HighRiskCount ?? 0,
            currentPage,
            pageSize,
            totalPages,
            redisEnabled ? "SQL Server (Redis cache miss)" : "SQL Server",
            false,
            0);

        if (pageCacheKey is not null)
        {
            await _cache.SetStringAsync(
                pageCacheKey,
                JsonSerializer.Serialize(response, CacheJsonOptions),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2)
                },
                cancellationToken);
        }

        stopwatch.Stop();
        return Ok(response with { DurationMilliseconds = stopwatch.Elapsed.TotalMilliseconds });
    }

    [HttpPost]
    public async Task<IActionResult> CreateCompany([FromBody] CreateCompanyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Domain))
            return BadRequest("Şirket domain adresi boş olamaz.");

        var exists = await _context.Companies.AnyAsync(c => c.Domain == request.Domain);
        if (exists)
            return Conflict($"'{request.Domain}' adresine sahip bir şirket zaten var.");

        var newCompany = new Company
        {
            Domain = request.Domain,
            Score = request.Score,
            LastSuccessfulSyncAt = DateTime.UtcNow
        };

        _context.Companies.Add(newCompany);
        await _context.SaveChangesAsync();
        await _cacheInvalidator.InvalidateAsync(HttpContext.RequestAborted);
        await _searchIndex.IndexCompanyAsync(newCompany, HttpContext.RequestAborted);

        return CreatedAtAction(nameof(GetCompanies), new { id = newCompany.Id }, newCompany);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCompany(int id, [FromBody] UpdateCompanyRequest request)
    {
        var company = await _context.Companies.FindAsync(id);
        
        if (company == null)
            return NotFound($"ID'si {id} olan şirket bulunamadı.");

        if (!string.IsNullOrWhiteSpace(request.Domain))
        {
            company.Domain = request.Domain;
        }
        
        if (request.Score.HasValue)
        {
            company.Score = request.Score.Value;
        }

        company.LastSuccessfulSyncAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _cacheInvalidator.InvalidateAsync(HttpContext.RequestAborted);
        await _searchIndex.IndexCompanyAsync(company, HttpContext.RequestAborted);

        return Ok(new { Message = "Şirket başarıyla güncellendi.", Company = company });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCompany(int id)
    {
        var company = await _context.Companies.FindAsync(id);
        
        if (company == null || company.IsDeleted)
            return NotFound($"Silinmek istenen ID {id} bulunamadı.");

        company.IsDeleted = true;
        
        await _context.SaveChangesAsync();
        await _cacheInvalidator.InvalidateAsync(HttpContext.RequestAborted);
        await _searchIndex.IndexCompanyAsync(company, HttpContext.RequestAborted);

        return Ok(new { Message = $"ID'si {id} olan şirket başarıyla silindi." });
    }
}

public sealed class CompanyListItem
{
    public int Id { get; init; }
    public string Domain { get; init; } = string.Empty;
    public int Score { get; init; }
    public DateTime? LastSuccessfulSyncAt { get; init; }
}

public sealed record CompanyPageResponse(
    IReadOnlyList<CompanyListItem> Items,
    int TotalCount,
    int HighRiskCount,
    int Page,
    int PageSize,
    int TotalPages,
    string DataSource,
    bool CacheHit,
    double DurationMilliseconds);

public class CreateCompanyRequest
{
    public string Domain { get; set; }
    public int Score { get; set; }
}

public class UpdateCompanyRequest
{
    public string? Domain { get; set; }
    public int? Score { get; set; }
}