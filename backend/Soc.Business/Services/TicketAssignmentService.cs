using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed record TicketAssignmentRequest(
    Guid OwnerId, string? Priority, string? RowVersion, DateTimeOffset? OverrideDeadline, string? OverrideReason);

public sealed record TicketPolicyDeadline(Guid TenantId, string PolicyVersion, DateTimeOffset Deadline);

public sealed record TicketAssignmentResult(
    Guid TicketId, Guid OwnerId, PriorityLevel Priority, DateTimeOffset Deadline, TicketStatus Status, string RowVersion);

public sealed class TicketAssignmentService(SocDbContext platform, TenantDbFactory factory)
{
    // The calling workflow supplies the selected alert and the policy deadline calculated on the server.
    public async Task<TicketAssignmentResult> AssignAsync(
        AppUser coordinator,
        Tenant tenant,
        Guid scopeId,
        Guid ticketId,
        Guid classifiedAlertId,
        TicketAssignmentRequest request,
        TicketPolicyDeadline policy,
        CancellationToken cancellationToken = default)
    {
        Require(tenant.SchemaName == $"tenant_{tenant.Id:N}" && tenant.Id == policy.TenantId &&
            !string.IsNullOrWhiteSpace(policy.PolicyVersion),
            "Er is geen toepasbaar SLA-beleid voor deze klant.", 409);

        await new OperationalAccess(platform).RequireAsync(coordinator, tenant.Id, scopeId,
            Models.ScopePermission.AssignSystemOwner);

        await using var db = factory.Open(tenant);
        var ticket = await db.Cases
            .SingleOrDefaultAsync(item => item.Id == ticketId && item.ScopeId == scopeId, cancellationToken)
            ?? throw new SocException(404, "Ticket niet gevonden.");
        var validation = new TicketAssignmentValidation(platform);
        var (owner, priority) = await validation.ValidateAsync(coordinator, tenant.Id, ticket,
            request.OwnerId, request.Priority, request.RowVersion, cancellationToken);

        var triage = await db.Alerts
            .Where(alert => alert.Id == classifiedAlertId && alert.ScopeId == scopeId && alert.CaseId == ticket.Id)
            .Select(alert => new { alert.Triage, alert.FirstHandledAt, alert.ClassifiedAt, alert.ClassificationReason })
            .SingleOrDefaultAsync(cancellationToken);
        Require(triage is not null && TicketAssignmentValidation.IsEligibleForAssignment(
                triage.Triage, triage.FirstHandledAt, triage.ClassifiedAt, triage.ClassificationReason),
            "Het ticket heeft nog geen afgeronde classificatie voor onderzoek.", 409);
        Require(ticket.Status is TicketStatus.Open or TicketStatus.UnderInvestigation,
            "In deze ticketstatus is toewijzen niet mogelijk.", 409);

        var deadline = request.OverrideDeadline ?? policy.Deadline;
        Require(policy.Deadline >= ticket.CreatedAt, "De SLA-deadline ligt voor het ontstaan van het ticket.", 409);
        Require(deadline >= ticket.CreatedAt, "De deadline ligt voor het ontstaan van het ticket.", 400);
        var reason = deadline != policy.Deadline ? request.OverrideReason?.Trim() : null;
        Require(deadline == policy.Deadline || !string.IsNullOrWhiteSpace(reason),
            "Geef een motivatie voor de afwijkende deadline.", 400);
        Require(reason is null || reason.Length <= 500, "De motivatie mag maximaal 500 tekens bevatten.", 400);

        var audit = JsonSerializer.Serialize(new
        {
            TicketId = ticket.Id,
            ClassifiedAlertId = classifiedAlertId,
            PreviousOwnerId = ticket.OwnerId,
            OwnerId = owner.Id,
            Priority = priority.ToString(),
            policy.PolicyVersion,
            PolicyDeadline = policy.Deadline,
            Deadline = deadline,
            HasOverrideReason = reason is not null
        });

        ticket.OwnerId = owner.Id;
        ticket.Owner = owner.UserName;
        ticket.Priority = priority;
        ticket.Deadline = deadline;
        ticket.Status = TicketStatus.UnderInvestigation;
        if (reason is not null)
        {
            db.CaseEvents.Add(new CaseEvent
            {
                CaseId = ticket.Id,
                ScopeId = ticket.ScopeId,
                At = DateTimeOffset.UtcNow,
                Actor = coordinator.Id.ToString(),
                Kind = "DeadlineOverride",
                Text = reason,
                Visible = false
            });
        }
        LogTenant(db, ticket.ScopeId, coordinator.Id.ToString(), "TicketAssigned", audit, "Ticket", ticket.Id);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new SocException(409, "Dit record is ondertussen gewijzigd. Vernieuw de gegevens.");
        }

        return new TicketAssignmentResult(ticket.Id, owner.Id, priority, deadline, ticket.Status,
            Convert.ToBase64String(ticket.RowVersion));
    }
}
