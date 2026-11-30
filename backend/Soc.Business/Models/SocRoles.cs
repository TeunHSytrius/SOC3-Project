namespace Soc.Business.Models;

/// <summary>
/// Bevat alle ondersteunde rolwaarden voor het SOC-platform.
/// Dit is de centrale bron van waarheid voor rollen — gebruik deze constanten
/// in plaats van hardcoded strings, zodat frontend en vervolgstories dezelfde
/// waarden kennen (US-45A).
///
/// Rolmapping t.o.v. SOC-procesrollen (te bevestigen met het team):
///   Ticket Intake Officer  → TicketIntakeOfficer
///   Security Analyst       → Analist / SeniorAnalist (bestaande rollen)
///   Security Coordinator   → SecurityCoordinator
///   System Owner           → SystemOwner
///   SOC-teamleider         → SocTeamleider
///   Systeembeheerder       → Beheerder (bestaande beheerdersrol)
///
/// Afbakening (US-45A): één rol per gebruiker, geen nieuwe werkvoorraad- of
/// ticketrechten, geen nieuwe tabellen. Meerdere rollen en objecttoewijzing
/// blijven in US-45 en US-48.
/// </summary>
public static class SocRoles
{
    // ── Bestaande rollen (ongewijzigd) ──────────────────────────────────────

    /// <summary>Interne analist. Vereist 2FA. Kan cases en tickets inzien.</summary>
    public const string Analist = "Analist";

    /// <summary>Interne senior analist. Vereist 2FA. Uitgebreide analyse-rechten (toekomstige stories).</summary>
    public const string SeniorAnalist = "Senior analist";

    /// <summary>Systeembeheerder. Vereist 2FA. Enige rol met toegang tot beheerfuncties.</summary>
    public const string Beheerder = "Beheerder";

    /// <summary>Externe klantgebruiker. Geen 2FA-verplichting. Gekoppeld aan precies één organisatie.</summary>
    public const string Klant = "Klant";

    /// <summary>Accountmanager. Geen 2FA-verplichting. Extern-gericht.</summary>
    public const string Accountmanager = "Accountmanager";

    // ── Nieuwe SOC-procesrollen (US-45A) ────────────────────────────────────

    /// <summary>
    /// Ticket Intake Officer. Interne rol. Vereist 2FA.
    /// Verantwoordelijk voor de eerste beoordeling en registratie van tickets.
    /// Precieze werkvoorraad- en ticketrechten worden uitgewerkt in US-45/US-48.
    /// </summary>
    public const string TicketIntakeOfficer = "Ticket Intake Officer";

    /// <summary>
    /// Security Coordinator. Interne rol. Vereist 2FA.
    /// Coördineert het SOC-proces en de taakverdeling.
    /// Precieze rechten worden uitgewerkt in vervolgstories.
    /// </summary>
    public const string SecurityCoordinator = "Security Coordinator";

    /// <summary>
    /// System Owner. Interne rol. Vereist 2FA.
    /// Eigenaar van een of meer systemen binnen de SOC-scope.
    /// Precieze object-autorisatie wordt uitgewerkt in US-48.
    /// </summary>
    public const string SystemOwner = "System Owner";

    /// <summary>
    /// SOC-teamleider. Interne rol. Vereist 2FA.
    /// Leidinggevende binnen het SOC-team met overzichtsrechten.
    /// Precieze rechten worden uitgewerkt in vervolgstories.
    /// </summary>
    public const string SocTeamleider = "SOC-teamleider";

    // ── Hulpsets ────────────────────────────────────────────────────────────

    /// <summary>
    /// Alle geldige rolwaarden. Dit is de bron van waarheid voor validatie
    /// in de service-laag. Vervang <c>SocService.Roles</c> met deze array.
    /// </summary>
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

    /// <summary>
    /// Interne rollen waarvoor 2FA verplicht is.
    /// </summary>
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
