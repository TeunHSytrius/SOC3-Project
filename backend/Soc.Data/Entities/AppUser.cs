using Microsoft.AspNetCore.Identity;
namespace Soc.Data.Entities;


// ik zie dit voor nu ff als een medewerker vanwege de rol attribute

public class AppUser : IdentityUser<Guid>
{
    public string Name { get; set; } = "";

    public string Role { get; set; } = "Analist";

    public bool IsActive { get; set; } = true;

    public DateTimeOffset? DeletedAt { get; set; }
}
