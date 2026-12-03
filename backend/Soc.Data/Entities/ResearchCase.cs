namespace Soc.Data.Entities;


using System.ComponentModel.DataAnnotations;

public class ResearchCase
{
    public Guid ResearchCaseId { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";

    [Required]
    public string Summary { get; set; }

    [Required]
    public ConfidentialityLevel ConfidentialityLevel { get; set; }

    public Guid ScopeId { get; set; }

    //waar dient deze nummer voor?
    public string Number { get; set; } = "";

    public PriorityLevel Priority { get; set; }

    public TicketStatus Status { get; set; } = TicketStatus.Open;

    //was owner ga ervanuit dat dit de case eigenaar is
    // heb express geen required tag gegeven nog
    public Guid EmployeeId { get; set; }
    public string Employee { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ClosedAt { get; set; }


    public string Conclusion { get; set; } = "";

    public bool CustomerVisible { get; set; }

    public byte[] RowVersion { get; set; } = [];
    public List<Alert> Alerts { get; set; } = [];

    public List<CaseEvent> Entries { get; set; } = [];

    public List<Observable> Observables { get; set; } = [];
}
