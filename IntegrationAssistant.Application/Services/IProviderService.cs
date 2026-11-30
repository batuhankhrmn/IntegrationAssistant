namespace IntegrationAssistant.Application.Services;

// Dış API'den gelen verileri karşılayacak DTO'lar (Data Transfer Objects)
public class ProviderCompanyDto
{
    public string Domain { get; set; } = string.Empty;
    public int RiskScore { get; set; }
}

public class PaginatedProviderResponse
{
    public int CurrentPage { get; set; }
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
    public IEnumerable<ProviderCompanyDto> Items { get; set; } = new List<ProviderCompanyDto>();
}

// Servis Sözleşmesi
public interface IProviderService
{
    Task<PaginatedProviderResponse?> GetCompaniesAsync(int page, int pageSize);
}