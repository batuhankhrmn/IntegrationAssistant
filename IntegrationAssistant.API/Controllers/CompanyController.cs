using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IntegrationAssistant.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CompanyController : ControllerBase
{
    private readonly AppDbContext _context;

    public CompanyController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetCompanies()
    {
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

        return Ok(companies);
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

        return Ok(new { Message = $"ID'si {id} olan şirket başarıyla silindi." });
    }
}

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