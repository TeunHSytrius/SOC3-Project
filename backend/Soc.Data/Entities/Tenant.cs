namespace Soc.Data.Entities;
using System.ComponentModel.DataAnnotations;

/*

 Tenant is the new costumer in this consolidation.
Ik verwijder niet per se properties maar ik voeg wel toe en verander.
om ze de entities te consolideren tot een architectuur.
als ik niet weet wat het is hou ik het erin. en zet ik een comment met een vraagteken.

*/
public class Tenant
{
    [Key]
    public Guid TenantId { get; set; } = Guid.NewGuid();

    //figure out how to clean this p by seperating org and cust
    public string Name { get; set; } = "";

    public string FirstName { get; set; } = "";


    public string LastName { get; set; } = "";


    public string Email { get; set; }

    public ICollection<TenantOrganisation>  CustomerOrganizations { get; set; } = new List<TenantOrganisation>();

    //? obsolete tijd kan uit contract worden gehaald
    public int ResponseMinutes { get; set; } = 60;


    public bool IsActive { get; set; } = true;


    //? vgm is created at overbodig want dat is een sql feature?

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? DeactivatedAt { get; set; }
}
