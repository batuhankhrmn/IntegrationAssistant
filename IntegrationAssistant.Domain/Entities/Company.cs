namespace IntegrationAssistant.Domain.Entities;

public class Company
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string NormalizedDomain { get; set; } = string.Empty;
    public int Score { get; set; }
    public DateTime? LastSuccessfulSyncAt { get; set; }

    public bool IsDeleted { get; set; } = false;
}