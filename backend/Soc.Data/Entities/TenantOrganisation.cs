namespace Soc.Data.Entities;
using System.ComponentModel.DataAnnotations;
public class TenantOrganisation
{
    [Key]
    public int TenantOrgId { get; set; }

    [Required]
    public Guid TenantId { get; set; }
    public  Tenant Tenant { get; set; }

    [Required]
    public int OrganisationId { get; set; }
    public  Organization Organization { get; set; }

    public  Contract? Contract { get; set; }

}
