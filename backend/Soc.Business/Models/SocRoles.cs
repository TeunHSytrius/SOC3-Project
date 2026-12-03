using System.Collections.Frozen;

namespace Soc.Business.Models;

// Centrale rolcatalogus (US-45A).
// Rolmapping SOC-procesrollen (te bevestigen met het team):
//   Ticket Intake Officer → TicketIntakeOfficer
//   Security Analyst      → Analist / SeniorAnalist
//   Security Coordinator  → SecurityCoordinator
//   System Owner          → SystemOwner
//   SOC-teamleider        → SocTeamleider
//   Systeembeheerder      → Beheerder
public static class SocRoles
{
    // Bestaande rollen
    public const string Analist = "Analist";
    public const string SeniorAnalist = "Senior analist";
    public const string Beheerder = "Beheerder";
    public const string Klant = "Klant";
    public const string Accountmanager = "Accountmanager";

    // Nieuwe SOC-procesrollen (US-45A)
    public const string TicketIntakeOfficer = "Ticket Intake Officer";
    public const string SecurityCoordinator = "Security Coordinator";
    public const string SystemOwner = "System Owner";
    public const string SocTeamleider = "SOC-teamleider";

    // Alle geldige rolwaarden — bron van waarheid voor validatie
    public static FrozenSet<string> All { get; } = new[]
    {
        Analist,
        SeniorAnalist,
        Beheerder,
        Klant,
        Accountmanager,
        TicketIntakeOfficer,
        SecurityCoordinator,
        SystemOwner,
        SocTeamleider,
    }.ToFrozenSet(StringComparer.Ordinal);

    // Interne rollen waarvoor 2FA verplicht is
    public static FrozenSet<string> InternalRoles { get; } = new[]
    {
        Analist,
        SeniorAnalist,
        Beheerder,
        TicketIntakeOfficer,
        SecurityCoordinator,
        SystemOwner,
        SocTeamleider,
    }.ToFrozenSet(StringComparer.Ordinal);
}
