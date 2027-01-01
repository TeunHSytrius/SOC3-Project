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

        var access = new OperationalAccess(platform);
        await access.RequireAsync(coordinator, tenantId, ticket.ScopeId, ScopePermission.AssignSystemOwner);

        CheckVersion(ticket.RowVersion, rowVersion);

        var owner = await access.Assignees(tenantId, ticket.ScopeId, SocRoles.SystemOwner)
            .SingleOrDefaultAsync(user => user.Id == ownerId, cancellationToken);

        Require(owner is not null, "Deze eigenaar kan het ticket niet krijgen.");
        return (owner!, selectedPriority);
    }
}
