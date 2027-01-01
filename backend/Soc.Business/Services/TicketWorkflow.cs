using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed record TicketOwnerOption(Guid Id, string Name);

public sealed record TicketAssignmentOptions(string RowVersion, DateTimeOffset Deadline, IReadOnlyList<TicketOwnerOption> Owners);

public sealed class TicketWorkflow(
    SocDbContext db, TenantDbFactory factory, SocService platform,
    SlaPolicyCatalog policies, TicketAssignmentService assignment)
{
    public async Task<TicketAssignmentOptions?> OptionsAsync(AppUser user, Guid tenantId, Guid alertId)
    {
        var (tenant, alert, ticket) = await LoadAsync(user, tenantId, alertId);
        await using var audit = factory.Open(tenant);
        LogTenant(audit, alert.ScopeId, user.Id.ToString(), "Tickettoewijzing geraadpleegd", null, "Alert", alert.Id);
        await audit.SaveChangesAsync();
        var policy = ticket is null ? null : policies.At(tenant, ticket.CreatedAt);
        if (ticket is null || policy is null || !TicketAssignmentValidation.IsEligibleForAssignment(
                alert.Triage, alert.FirstHandledAt, alert.ClassifiedAt, alert.ClassificationReason) ||
            ticket.Status is not (TicketStatus.Open or TicketStatus.UnderInvestigation))
        {
            return null;
        }

        var owners = await new OperationalAccess(db).Assignees(tenant.Id, alert.ScopeId, SocRoles.SystemOwner)
            .OrderBy(owner => owner.Name)
            .Select(owner => new TicketOwnerOption(owner.Id, owner.Name)).ToListAsync();

        return new TicketAssignmentOptions(Convert.ToBase64String(ticket.RowVersion),
            WorkflowSla.AssessResolution(tenant, policy, new SlaMilestones(ticket.CreatedAt, null), DateTimeOffset.UtcNow)
                .Resolution.Deadline!.Value, owners);
    }

    public Task<TicketAssignmentResult> AssignAsync(AppUser user, Guid tenantId, Guid alertId, TicketAssignmentRequest request) =>
        platform.AuditOperation(user, "TicketAssigned", "Ticket", () => AssignCoreAsync(user, tenantId, alertId, request));

    private async Task<TicketAssignmentResult> AssignCoreAsync(AppUser user, Guid tenantId, Guid alertId, TicketAssignmentRequest request)
    {
        var (tenant, alert, ticket) = await LoadAsync(user, tenantId, alertId);
        if (ticket is null)
        {
            throw new SocException(409, "Deze melding heeft geen gekoppeld ticket.");
        }

        var policy = policies.At(tenant, ticket.CreatedAt)
            ?? throw new SocException(409, "Er is geen geldende SLA-versie voor dit ticket.");
        var deadline = WorkflowSla.AssessResolution(tenant, policy, new SlaMilestones(ticket.CreatedAt, null), DateTimeOffset.UtcNow)
                .Resolution.Deadline!.Value;

        return await assignment.AssignAsync(user, tenant, alert.ScopeId, ticket.Id, alert.Id, request,
            new TicketPolicyDeadline(tenant.Id, policy.Version, deadline));
    }

    private async Task<(Tenant Tenant, Alert Alert, ResearchCase? Ticket)> LoadAsync(AppUser user, Guid tenantId, Guid alertId)
    {
        var scopes = await new OperationalAccess(db).ScopesAsync(user, tenantId, ScopePermission.AssignSystemOwner);
        if (scopes.Length == 0)
        {
            throw new SocException(404, "Melding niet gevonden.");
        }

        var tenant = await platform.Tenant(tenantId);
        await using var target = factory.Open(tenant);
        var result = await target.Alerts.AsNoTracking()
            .Where(alert => alert.Id == alertId && scopes.Contains(alert.ScopeId))
            .Select(alert => new
            {
                Alert = new Alert { Id = alert.Id, ScopeId = alert.ScopeId, CreatedAt = alert.CreatedAt,
                    FirstHandledAt = alert.FirstHandledAt, Triage = alert.Triage,
                    ClassifiedAt = alert.ClassifiedAt, ClassificationReason = alert.ClassificationReason },
                Ticket = alert.Case
            }).SingleOrDefaultAsync() ?? throw new SocException(404, "Melding niet gevonden.");
        return (tenant, result.Alert, result.Ticket);
    }
}
