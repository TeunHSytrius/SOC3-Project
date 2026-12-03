namespace Soc.Data.Entities;
using System.ComponentModel.DataAnnotations;

public class Organization
{
    [Key]
    public Guid OrgId { get; set; }
    [Required]
    public string Name { get; set; }

    //used by organization controller
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? DeactivatedAt { get; set; }

    public ICollection<TenantOrganisation> CustomerOrganizations { get; set; } = new List<TenantOrganisation>();

}
