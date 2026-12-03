namespace Soc.Data.Entities;
using System.ComponentModel.DataAnnotations;
using Enums;

public class Alert
{
    [Key]
    public Guid AlertId { get; set; } = Guid.NewGuid();

    [Required]
    public String AlertTitle { get; set; } = "";

    [Required]
    [MaxLength(300)]
    public string AlertDescription { get; set; } = "";

    [Required]
    public String AlertType { get; set; }

    [Required]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    // deadline hoeft er niet in. dit kan berekent worden
    public DateTimeOffset Deadline { get; set; }

    [Required]
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; }

    public Guid? EmployeeId { get; set; }
    public AppUser Employee { get; set; }

    //zit er tijdelijk nog ff in
    public Ticket? Ticket { get; set; }

    [Required]
    public ConfidentialityLevel ConfidentialityLevel { get; set; }

    public Guid? SourceIntegrationId { get; set; }

    public string? ExternalEventId { get; set; }

    public string? PayloadHash { get; set; }

    public DateTimeOffset? OccurredAt { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public Guid ScopeId { get; set; }

    public string Number { get; set; } = "";



    public string Source { get; set; } = "";

    public string RawPayload { get; set; } = "";

    public string? NormalizedPayload { get; set; }

    public PriorityLevel Priority { get; set; }

    public AlertStatus Status { get; set; } = AlertStatus.New;

    public DateTimeOffset? FirstHandledAt { get; set; }

    public Guid? OwnerId { get; set; }

    public string? Owner { get; set; }

    public string? Triage { get; set; }

    public Guid? CaseId { get; set; }

    public ResearchCase? Case { get; set; }

    public List<AlertEvent> History { get; set; } = [];
}
