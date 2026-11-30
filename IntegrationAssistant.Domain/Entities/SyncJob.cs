namespace IntegrationAssistant.Domain.Entities;

public class SyncJob
{
    public int Id { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    
    public int UpdatedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int UnmatchedCount { get; set; }
    public int InvalidCount { get; set; }
    public int FailedCount { get; set; }

    public ICollection<SyncJobResult> JobResults { get; set; } = new List<SyncJobResult>();
}