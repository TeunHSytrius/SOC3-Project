
using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Business.Services;

public sealed class WorkflowTransitionService(SocDbContext db)
{
    public static void CheckCurrent<TStatus>(
        TStatus currentStatus,
        TStatus expectedStatus,
        Guid? currentOwnerId,
        Guid? expectedOwnerId)
        where TStatus : struct, Enum
    {
        SocService.Require(
            EqualityComparer<TStatus>.Default.Equals(
                currentStatus, expectedStatus),
            "Deze statusovergang is niet toegestaan.",
            409);

        SocService.Require(
            currentOwnerId == expectedOwnerId,
            "De huidige eigenaar komt niet overeen.",
            409);
    }

    public async Task<AppUser> RequireActiveOwnerAsync(
        Guid tenantId,
        Guid scopeId,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        var owner = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user =>
                user.Id == ownerId &&
                user.IsActive &&
                user.DeletedAt == null &&
                db.Assignments.Any(assignment =>
                    assignment.UserId == user.Id &&
                    assignment.TenantId == tenantId &&
                    assignment.ScopeId == scopeId) &&
                db.Scopes.Any(scope =>
                    scope.Id == scopeId &&
                    scope.TenantId == tenantId) &&
                db.Tenants.Any(tenant =>
                    tenant.Id == tenantId &&
                    tenant.IsActive),
                cancellationToken);

        return owner ?? throw new SocException(
            403,
            "De gebruiker is niet bevoegd voor deze werkruimte.");
    }

    public static void AddHandoverHistory(
        TenantDbContext tenantDb,
        ResearchCase ticket,
        AppUser actor,
        AppUser recipient,
        string? explanation,
        DateTimeOffset occurredAt)
    {
        var reason = SocService.Required(explanation, 2000);

        tenantDb.CaseEvents.Add(new CaseEvent
        {
            CaseId = ticket.Id,
            ScopeId = ticket.ScopeId,
            At = occurredAt,
            Actor = actor.Id.ToString(),
            Kind = "Handover",
            Text = $"Overdracht naar {recipient.Id:D}: {reason}",
            Visible = false
        });
    }
}
