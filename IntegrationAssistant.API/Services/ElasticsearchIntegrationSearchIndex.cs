using System.Net;
using System.Text;
using System.Text.Json;
using IntegrationAssistant.Application.Services;
using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IntegrationAssistant.API.Services;

public sealed class ElasticsearchIntegrationSearchIndex : IIntegrationSearchIndex
{
    private const string IndexName = "integration-assistant-search";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly AppDbContext _dbContext;
    private readonly ILogger<ElasticsearchIntegrationSearchIndex> _logger;
    private bool _indexEnsured;

    public ElasticsearchIntegrationSearchIndex(
        HttpClient httpClient,
        AppDbContext dbContext,
        ILogger<ElasticsearchIntegrationSearchIndex> logger)
    {
        _httpClient = httpClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task RebuildAsync(CancellationToken cancellationToken = default)
    {
        await EnsureIndexAsync(cancellationToken);

        const int batchSize = 5_000;
        var companyCount = 0;
        var lastCompanyId = 0;
        while (true)
        {
            var companies = await _dbContext.Companies
                .AsNoTracking()
                .Where(company => company.Id > lastCompanyId)
                .OrderBy(company => company.Id)
                .Take(batchSize)
                .ToListAsync(cancellationToken);
            if (companies.Count == 0)
            {
                break;
            }

            var documents = companies.Select(company => (
                Id: $"company-{company.Id}",
                Document: CreateCompanyDocument(company)));
            await BulkIndexAsync(documents, cancellationToken, refresh: false);
            companyCount += companies.Count;
            lastCompanyId = companies[^1].Id;
        }

        var resultCount = 0;
        var lastResultId = 0;
        while (true)
        {
            var results = await _dbContext.SyncJobResults
                .AsNoTracking()
                .Include(result => result.Job)
                .Where(result => result.Id > lastResultId)
                .OrderBy(result => result.Id)
                .Take(batchSize)
                .ToListAsync(cancellationToken);
            if (results.Count == 0)
            {
                break;
            }

            var documents = results.Select(result => (
                Id: $"sync-result-{result.Id}",
                Document: CreateSyncResultDocument(result)));
            await BulkIndexAsync(documents, cancellationToken, refresh: false);
            resultCount += results.Count;
            lastResultId = results[^1].Id;
        }

        using (var refreshResponse = await _httpClient.PostAsync(
            $"{IndexName}/_refresh",
            content: null,
            cancellationToken))
        {
            refreshResponse.EnsureSuccessStatusCode();
        }

        _logger.LogInformation(
            "Elasticsearch indeksi SQL Server'dan yeniden oluşturuldu: {CompanyCount} şirket, {ResultCount} senkronizasyon sonucu.",
            companyCount,
            resultCount);
    }

    public async Task IndexCompanyAsync(Company company, CancellationToken cancellationToken = default)
    {
        await EnsureIndexAsync(cancellationToken);
        var document = CreateCompanyDocument(company);
        using var response = await _httpClient.PutAsJsonAsync(
            $"{IndexName}/_doc/company-{company.Id}?refresh=wait_for",
            document,
            JsonOptions,
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task IndexCompaniesAsync(
        IAsyncEnumerable<Company> companies,
        CancellationToken cancellationToken = default)
    {
        await EnsureIndexAsync(cancellationToken);
        var batch = new List<(string Id, IntegrationSearchResult Document)>(5_000);

        await foreach (var company in companies.WithCancellation(cancellationToken))
        {
            batch.Add((
                Id: $"company-{company.Id}",
                Document: CreateCompanyDocument(company)));

            if (batch.Count == 5_000)
            {
                await BulkIndexAsync(batch, cancellationToken, refresh: false);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await BulkIndexAsync(batch, cancellationToken, refresh: false);
        }

        using var refreshResponse = await _httpClient.PostAsync(
            $"{IndexName}/_refresh",
            content: null,
            cancellationToken);
        refreshResponse.EnsureSuccessStatusCode();
    }

    public async Task IndexSyncResultsAsync(
        IEnumerable<SyncJobResult> results,
        CancellationToken cancellationToken = default)
    {
        var syncResults = results.ToList();
        if (syncResults.Count == 0)
        {
            return;
        }

        try
        {
            await EnsureIndexAsync(cancellationToken);
            var documents = syncResults.Select(result => (
                Id: $"sync-result-{result.Id}",
                Document: CreateSyncResultDocument(result)));
            await BulkIndexAsync(documents, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                exception,
                "Senkronizasyon sonuçları Elasticsearch'e yazılamadı; SQL Server kayıtları korunuyor.");
        }
    }

    public async Task<IReadOnlyList<IntegrationSearchResult>> SearchAsync(
        string query,
        int limit,
        string? documentType = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureIndexAsync(cancellationToken);

        var filters = string.IsNullOrWhiteSpace(documentType)
            ? Array.Empty<object>()
            : new object[]
            {
                new { term = new Dictionary<string, string> { ["documentType"] = documentType } }
            };
        object searchQuery = documentType == "company" && query.Contains('.')
            ? new
            {
                term = new Dictionary<string, string>
                {
                    ["domain.keyword"] = query
                }
            }
            : new
            {
                multi_match = new
                {
                    query,
                    fields = new[]
                    {
                        "name^2",
                        "domain^3",
                        "sourceRecordId",
                        "outcome",
                        "errorCode",
                        "errorSummary"
                    },
                    type = "best_fields"
                }
            };
        var request = new
        {
            size = limit,
            query = new
            {
                @bool = new
                {
                    must = new[] { searchQuery },
                    filter = filters,
                    must_not = new[]
                    {
                        new { term = new Dictionary<string, bool> { ["isDeleted"] = true } }
                    }
                }
            }
        };

        using var response = await _httpClient.PostAsJsonAsync(
            $"{IndexName}/_search",
            request,
            JsonOptions,
            cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var searchResponse = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
        var hits = searchResponse.RootElement
            .GetProperty("hits")
            .GetProperty("hits");

        return hits.EnumerateArray()
            .Select(hit => hit.GetProperty("_source").Deserialize<IntegrationSearchResult>(JsonOptions))
            .Where(result => result is not null)
            .Select(result => result!)
            .ToList();
    }

    private async Task EnsureIndexAsync(CancellationToken cancellationToken)
    {
        if (_indexEnsured)
        {
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Head, IndexName);
        using var headResponse = await _httpClient.SendAsync(request, cancellationToken);

        if (headResponse.StatusCode == HttpStatusCode.NotFound)
        {
            const string mapping = """
                {
                  "mappings": {
                    "properties": {
                      "documentType": { "type": "keyword" },
                      "name": { "type": "text" },
                      "domain": {
                        "type": "text",
                        "fields": {
                          "keyword": { "type": "keyword" }
                        }
                      },
                      "sourceRecordId": { "type": "text" },
                      "outcome": { "type": "keyword" },
                      "errorCode": { "type": "keyword" },
                      "errorSummary": { "type": "text" },
                      "isDeleted": { "type": "boolean" }
                    }
                  }
                }
                """;

            using var createResponse = await _httpClient.PutAsync(
                IndexName,
                new StringContent(mapping, Encoding.UTF8, "application/json"),
                cancellationToken);
            createResponse.EnsureSuccessStatusCode();
        }
        else
        {
            headResponse.EnsureSuccessStatusCode();
            const string mapping = """
                {
                  "properties": {
                    "domain": {
                      "type": "text",
                      "fields": {
                        "keyword": { "type": "keyword" }
                      }
                    }
                  }
                }
                """;
            using var updateResponse = await _httpClient.PutAsync(
                $"{IndexName}/_mapping",
                new StringContent(mapping, Encoding.UTF8, "application/json"),
                cancellationToken);
            updateResponse.EnsureSuccessStatusCode();
        }

        _indexEnsured = true;
    }

    private async Task BulkIndexAsync(
        IEnumerable<(string Id, IntegrationSearchResult Document)> documents,
        CancellationToken cancellationToken,
        bool refresh = true)
    {
        var content = new StringBuilder();
        foreach (var (id, document) in documents)
        {
            content.Append(JsonSerializer.Serialize(new { index = new { _id = id } }, JsonOptions))
                .Append('\n');
            content.Append(JsonSerializer.Serialize(document, JsonOptions))
                .Append('\n');
        }

        if (content.Length == 0)
        {
            return;
        }

        using var response = await _httpClient.PostAsync(
            $"{IndexName}/_bulk?refresh={(refresh ? "wait_for" : "false")}",
            new StringContent(content.ToString(), Encoding.UTF8, "application/x-ndjson"),
            cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var bulkResponse = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
        if (bulkResponse.RootElement.TryGetProperty("errors", out var hasErrors) && hasErrors.GetBoolean())
        {
            throw new HttpRequestException("Elasticsearch, toplu indeksleme sırasında bazı kayıtları reddetti.");
        }
    }

    private static IntegrationSearchResult CreateCompanyDocument(Company company) => new()
    {
        DocumentType = "company",
        CompanyId = company.Id,
        Name = company.Name,
        Domain = company.Domain,
        Score = company.Score,
        LastSuccessfulSyncAt = company.LastSuccessfulSyncAt,
        IsDeleted = company.IsDeleted
    };

    private static IntegrationSearchResult CreateSyncResultDocument(SyncJobResult result) => new()
    {
        DocumentType = "syncResult",
        JobId = result.JobId,
        SourceRecordId = result.SourceRecordId,
        Outcome = result.Outcome,
        ErrorCode = result.ErrorCode,
        ErrorSummary = result.ErrorSummary,
        JobStartedAt = result.Job?.StartedAt
    };
}
