using System.Data;
using System.Text.RegularExpressions;
using IntegrationAssistant.API.Services;
using IntegrationAssistant.Application.Services;
using IntegrationAssistant.Domain.Entities;
using IntegrationAssistant.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IntegrationAssistant.API.Controllers;

[ApiController]
[Route("api/companies")]
public sealed class CompanyBulkController : ControllerBase
{
    private const int MaximumBatchSize = 1_000_000;
    private const int RowsPerBatch = 10_000;
    private const int MaximumIndex = 9_999_999;
    private static readonly Regex NamePrefixPattern = new("^[a-z0-9-]+$", RegexOptions.Compiled);

    private readonly AppDbContext _context;
    private readonly ICompanyCacheInvalidator _cacheInvalidator;
    private readonly IIntegrationSearchIndex _searchIndex;

    public CompanyBulkController(
        AppDbContext context,
        ICompanyCacheInvalidator cacheInvalidator,
        IIntegrationSearchIndex searchIndex)
    {
        _context = context;
        _cacheInvalidator = cacheInvalidator;
        _searchIndex = searchIndex;
    }

    [HttpPost("bulk")]
    [ProducesResponseType(typeof(BulkCreateCompaniesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BulkCreateCompaniesResponse>> CreateCompanies(
        [FromBody] BulkCreateCompaniesRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Count is < 1 or > MaximumBatchSize)
        {
            return BadRequest($"Kayıt sayısı 1 ile {MaximumBatchSize} arasında olmalıdır.");
        }

        if (request.StartIndex < 1 || request.StartIndex + (long)request.Count - 1 > MaximumIndex)
        {
            return BadRequest($"Başlangıç indeksi 1 ile {MaximumIndex} arasında olmalıdır.");
        }

        var namePrefix = request.NamePrefix?.ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(namePrefix) ||
            namePrefix.Length > 50 ||
            !NamePrefixPattern.IsMatch(namePrefix))
        {
            return BadRequest("Şirket adı öneki yalnızca en fazla 50 küçük harf, rakam veya tire içerebilir.");
        }

        if (request.MinimumScore is < 0 or > 100 ||
            request.MaximumScore is < 0 or > 100 ||
            request.MinimumScore > request.MaximumScore)
        {
            return BadRequest("Skor aralığı 0 ile 100 arasında olmalı ve minimum skor maksimum skoru aşmamalıdır.");
        }

        var finalIndex = request.StartIndex + request.Count - 1;
        var firstName = $"{namePrefix}{request.StartIndex:D7}";
        var lastName = $"{namePrefix}{finalIndex:D7}";
        var createdAt = DateTime.UtcNow;
        var connection = _context.Database.GetDbConnection() as SqlConnection
            ?? throw new InvalidOperationException("Toplu şirket ekleme yalnızca SQL Server ile desteklenir.");
        var shouldCloseConnection = connection.State != ConnectionState.Open;

        if (shouldCloseConnection)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

            var namesAreAvailable = await EnsureNamesAreAvailableAsync(
                connection,
                transaction,
                namePrefix,
                firstName,
                lastName,
                firstName.Length,
                cancellationToken);
            if (!namesAreAvailable)
            {
                return Conflict($"'{firstName}' ile '{lastName}' arasındaki şirket adlarından en az biri zaten mevcut.");
            }

            using (var table = CreateCompanyTable())
            using (var bulkCopy = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, transaction)
            {
                DestinationTableName = "[dbo].[Companies]",
                BatchSize = RowsPerBatch,
                BulkCopyTimeout = 0
            })
            {
                foreach (DataColumn column in table.Columns)
                {
                    bulkCopy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
                }

                for (var batchStart = 0; batchStart < request.Count; batchStart += RowsPerBatch)
                {
                    table.Clear();
                    var batchCount = Math.Min(RowsPerBatch, request.Count - batchStart);

                    for (var row = 0; row < batchCount; row++)
                    {
                        var index = request.StartIndex + batchStart + row;
                        var name = $"{namePrefix}{index:D7}";
                        var domain = $"{name}.example";
                        var score = Random.Shared.Next(request.MinimumScore, request.MaximumScore + 1);
                        table.Rows.Add(name, domain, domain, score, createdAt, false);
                    }

                    await bulkCopy.WriteToServerAsync(table, cancellationToken);
                }
            }

            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            if (shouldCloseConnection)
            {
                await connection.CloseAsync();
            }
        }

        await _cacheInvalidator.InvalidateAsync(cancellationToken);

        var insertedCompanies = _context.Companies
            .AsNoTracking()
            .Where(company =>
                company.LastSuccessfulSyncAt == createdAt &&
                company.Name.StartsWith(namePrefix) &&
                company.Name.Length == firstName.Length &&
                company.Name.CompareTo(firstName) >= 0 &&
                company.Name.CompareTo(lastName) <= 0)
            .OrderBy(company => company.Id)
            .AsAsyncEnumerable();

        await _searchIndex.IndexCompaniesAsync(insertedCompanies, cancellationToken);

        return Ok(new BulkCreateCompaniesResponse(
            request.Count,
            namePrefix,
            request.StartIndex,
            finalIndex,
            request.MinimumScore,
            request.MaximumScore));
    }

    private static async Task<bool> EnsureNamesAreAvailableAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string namePrefix,
        string firstName,
        string lastName,
        int nameLength,
        CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(
            """
            SELECT TOP (1) 1
            FROM [dbo].[Companies] WITH (UPDLOCK, HOLDLOCK)
            WHERE [Name] LIKE @prefix
              AND LEN([Name]) = @nameLength
              AND [Name] >= @firstName
              AND [Name] <= @lastName;
            """,
            connection,
            transaction);
        command.Parameters.Add("@prefix", SqlDbType.NVarChar, 51).Value = $"{namePrefix}%";
        command.Parameters.Add("@nameLength", SqlDbType.Int).Value = nameLength;
        command.Parameters.Add("@firstName", SqlDbType.NVarChar, 100).Value = firstName;
        command.Parameters.Add("@lastName", SqlDbType.NVarChar, 100).Value = lastName;

        return await command.ExecuteScalarAsync(cancellationToken) is null;
    }

    private static DataTable CreateCompanyTable()
    {
        var table = new DataTable();
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Domain", typeof(string));
        table.Columns.Add("NormalizedDomain", typeof(string));
        table.Columns.Add("Score", typeof(int));
        table.Columns.Add("LastSuccessfulSyncAt", typeof(DateTime));
        table.Columns.Add("IsDeleted", typeof(bool));
        return table;
    }
}

public sealed class BulkCreateCompaniesRequest
{
    public int Count { get; set; } = 1_000_000;
    public string NamePrefix { get; set; } = "company";
    public int StartIndex { get; set; } = 1;
    public int MinimumScore { get; set; } = 0;
    public int MaximumScore { get; set; } = 100;
}

public sealed record BulkCreateCompaniesResponse(
    int InsertedCount,
    string NamePrefix,
    int FirstIndex,
    int LastIndex,
    int MinimumScore,
    int MaximumScore);
