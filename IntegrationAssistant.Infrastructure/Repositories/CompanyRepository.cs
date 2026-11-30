using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Domain.Interfaces;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IntegrationAssistant.Infrastructure.Repositories;

public class CompanyRepository : ICompanyRepository
{
    private readonly AppDbContext _context;

    public CompanyRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Company>> GetAllAsync()
    {
        return await _context.Companies.ToListAsync();
    }

    public async Task<Company?> GetByDomainAsync(string domain)
    {
        // Domain üzerinden eşleştirme yapacağımız için bu metot çok kritik
        return await _context.Companies
            .FirstOrDefaultAsync(c => c.NormalizedDomain == domain);
    }

    public async Task AddAsync(Company company)
    {
        await _context.Companies.AddAsync(company);
    }

    public Task UpdateAsync(Company company)
    {
        _context.Companies.Update(company);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}