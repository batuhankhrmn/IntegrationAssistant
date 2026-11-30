using System.Net.Http.Json;
using IntegrationAssistant.Application.Services;

namespace IntegrationAssistant.Infrastructure.Services;

public class ProviderService : IProviderService
{
    private readonly HttpClient _httpClient;

    public ProviderService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<PaginatedProviderResponse?> GetCompaniesAsync(int page, int pageSize)
    {
        var url = $"api/provider/companies?page={page}&pageSize={pageSize}";
        
        //_httpClient.DefaultRequestHeaders.Add("X-Simulate-Error", "429"); Hata simülasyonu için kullanılabilir. Bu satırı test sırasında açabilirsiniz.
        
        var response = await _httpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<PaginatedProviderResponse>();
    }
}