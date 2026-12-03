namespace Soc.Data.Entities;
using System.ComponentModel.DataAnnotations;

public class CaseEvent
{
    [Key]
    public Guid CaseEventId { get; set; } = Guid.NewGuid();

    public Guid ScopeId { get; set; }

    [Required]
    public Guid CaseId {  get; set; }
    [Required]
    public ResearchCase ResearchCase { get; set; }

    [Required]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public string Content { get; set; } = "";

    [Required]
    public Guid Author { get; set; }
    public AppUser Employee { get; set; }

    [Required]
    public ConfidentialityLevel ConfidentialityLevel { get; set; }

}
