using IntegrationAssistant.Domain.Entities;

namespace IntegrationAssistant.Domain.Interfaces;

public interface ICompanyRepository
{
    Task<IEnumerable<Company>> GetAllAsync();
    Task<Company?> GetByDomainAsync(string domain);
    Task AddAsync(Company company);
    Task UpdateAsync(Company company);
    Task SaveChangesAsync();
}