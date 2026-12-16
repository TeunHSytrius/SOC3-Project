namespace Soc.Data.Entities;

public class Investigation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ScopeId { get; set; }
    public Guid CaseId { get; set; }
    public ResearchCase Ticket { get; set; } = null!;
    public Guid? OwnerId { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public InvestigationStatus Status { get; set; } = InvestigationStatus.Open;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public string? Summary { get; set; }
    public string? Conclusion { get; set; }
    public string? HistoricalSlaResultJson { get; set; }
}
