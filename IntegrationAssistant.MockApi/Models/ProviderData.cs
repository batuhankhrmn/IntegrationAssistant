namespace IntegrationAssistant.MockApi.Models;

public class ProviderCompany
{
    public string Domain { get; set; } = string.Empty;
    public int RiskScore { get; set; } // 0-100 arası yeni puan
}

public class PaginatedResponse<T>
{
    public int CurrentPage { get; set; }
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
    public IEnumerable<T> Items { get; set; } = new List<T>();
}