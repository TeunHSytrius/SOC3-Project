using System.Collections.Frozen;

namespace Soc.Business.Models;

// De nieuwe rolwaarden zijn de Engelstalige procesrollen uit US-45A.
public static class SocRoles
{
    public const string Analist = "Analist";
    public const string SeniorAnalist = "Senior analist";
    public const string Beheerder = "Beheerder";
    public const string Klant = "Klant";
    public const string Accountmanager = "Accountmanager";
    public const string TicketIntakeOfficer = "Ticket Intake Officer";
    public const string SecurityCoordinator = "Security Coordinator";
    public const string SystemOwner = "System Owner";
    public const string SocTeamleider = "SOC-teamleider";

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
