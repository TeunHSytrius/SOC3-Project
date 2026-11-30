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
    public static readonly string[] All =
    [
        Analist,
        SeniorAnalist,
        Beheerder,
        Klant,
        Accountmanager,
        TicketIntakeOfficer,
        SecurityCoordinator,
        SystemOwner,
        SocTeamleider,
    ];

    // Interne rollen waarvoor 2FA verplicht is
    public static readonly string[] InternalRoles =
    [
        Analist,
        SeniorAnalist,
        Beheerder,
        TicketIntakeOfficer,
        SecurityCoordinator,
        SystemOwner,
        SocTeamleider,
    ];
}
