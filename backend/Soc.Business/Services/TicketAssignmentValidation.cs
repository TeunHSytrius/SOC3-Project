using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

// The caller loads the ticket from the target tenant schema before validating it.
public sealed class TicketAssignmentValidation(SocDbContext platform)
{
    // US-07 provides the verifiable classification record: ClassifiedAt marks a complete classification
    // and the reason is its explanation. An outcome without both is not enough for assignment.
    internal static bool IsEligibleForAssignment(
        string? triage, DateTimeOffset? firstHandledAt, DateTimeOffset? classifiedAt, string? reason) =>
        firstHandledAt.HasValue && classifiedAt.HasValue && !string.IsNullOrWhiteSpace(reason) &&
        triage is (TriageOutcomes.Investigate or TriageOutcomes.ConfirmedIncident);

    public async Task<(AppUser Owner, PriorityLevel Priority)> ValidateAsync(
        AppUser coordinator,
        Guid tenantId,
        ResearchCase ticket,
        Guid ownerId,
        string? priority,
        string? rowVersion,
        CancellationToken cancellationToken = default)
    {
        Require(coordinator is { IsActive: true, DeletedAt: null });
        Require(ownerId != coordinator.Id, "Je kunt het ticket niet aan jezelf toewijzen.");
        Require(ownerId != Guid.Empty, "Kies een eigenaar.", 400);
        Require(!int.TryParse(priority, out _), "Ongeldige prioriteit.", 400);
        var selectedPriority = Priority(priority);

        var coordinatorHasScope = await (
            from assignment in platform.Assignments
            join scope in platform.Scopes on assignment.ScopeId equals scope.Id
            join tenant in platform.Tenants on scope.TenantId equals tenant.Id
            where assignment.Role == SocRoles.SecurityCoordinator && assignment.UserId == coordinator.Id && assignment.ScopeId == ticket.ScopeId &&
                assignment.TenantId == tenantId && tenant.Id == tenantId && tenant.IsActive
            select assignment.Id).AnyAsync(cancellationToken);
        Require(coordinatorHasScope);

        CheckVersion(ticket.RowVersion, rowVersion);

        var owner = await platform.Users.AsNoTracking().SingleOrDefaultAsync(user =>
            user.Id == ownerId && user.IsActive && user.DeletedAt == null &&
            platform.Assignments.Any(assignment => assignment.UserId == user.Id && assignment.Role == SocRoles.SystemOwner &&
                assignment.TenantId == tenantId && assignment.ScopeId == ticket.ScopeId),
            cancellationToken);

        Require(owner is not null, "Deze eigenaar kan het ticket niet krijgen.");
        return (owner!, selectedPriority);
    }
}
