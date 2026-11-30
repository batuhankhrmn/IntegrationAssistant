namespace IntegrationAssistant.Domain.Entities;

public class SyncJobResult
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public SyncJob Job { get; set; } = null!;
    
    public int? CompanyId { get; set; }
    public string? SourceRecordId { get; set; }
    
    public string Outcome { get; set; } = string.Empty; 
    public int AttemptCount { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorSummary { get; set;}

    public int RetryCount { get; set; } = 0;
}