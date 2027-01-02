using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

// US-15: the assigned System Owner records the execution and sends the ticket to the analyst for validation,
// or returns it to a coordinator with a reason (docs/EXECUTION.md). Reading follows the work queue.
public sealed class ExecutionService(
    SocDbContext db,
    TenantDbFactory factory,
    SocService platform,
    TimeProvider clock)
{
    public const string ReadAuditAction = "Uitvoering geraadpleegd";
    public const string RecordAuditAction = "Uitvoering geregistreerd";
    public const string ReturnAuditAction = "Ticket teruggestuurd naar coordinator";

    public async Task<TicketExecution> Get(AppUser user, Guid organizationId, Guid alertId)
    {
        var (tenant, tenantDb, alert, canRecord) = await OpenAlert(user, organizationId, alertId);
        await using (tenantDb)
        {
            var ticket = alert.Case ?? throw new SocException(404, "Deze melding heeft geen ticket.");
            LogTenant(tenantDb, ticket.ScopeId, user.Id.ToString(), ReadAuditAction, ticket.Id.ToString(), "Ticket", ticket.Id);
            await tenantDb.SaveChangesAsync();
            await platform.Log(user, ReadAuditAction, tenant.Id, ticket.Id.ToString(), ticket.ScopeId);

            return await ToDto(user, tenant, tenantDb, alert, canRecord);
        }
    }

    public Task<TicketExecution> Record(AppUser user, Guid organizationId, Guid alertId, RecordExecutionRequest request) =>
        platform.AuditOperation(user, RecordAuditAction, "Ticket", () => RecordCore(user, organizationId, alertId, request));

    private async Task<TicketExecution> RecordCore(
        AppUser user,
        Guid organizationId,
        Guid alertId,
        RecordExecutionRequest request)
    {
        var (tenant, tenantDb, alert, canRecord) = await OpenAlert(user, organizationId, alertId);
        await using (tenantDb)
        {
            RequireAssignedExecution(user, alert, canRecord);
            var ticket = alert.Case!;
            var now = clock.GetUtcNow();
            var valid = ExecutionRules.Validate(request, ticket.CreatedAt, now);
            CheckVersion(ticket.RowVersion, request.TicketRowVersion);

            // US-15-AC03: the analyst who handled the alert (US-07) validates the execution.
            var analyst = await ValidatingAnalyst(tenant.Id, alert)
                ?? throw new SocException(409, "De analist van deze melding is niet meer beschikbaar. Stuur het ticket terug naar de coordinator.");

            ticket.Status = TicketStatus.UnderReview;
            ticket.OwnerId = analyst.Id;
            ticket.Owner = analyst.UserName;

            AddHistory(tenantDb, ticket, user, now, ExecutionRules.ExecutionKind, ExecutionRules.Serialize(valid, user.Id));
            LogTenant(tenantDb, ticket.ScopeId, user.Id.ToString(), RecordAuditAction, ticket.Id.ToString(), "Ticket", ticket.Id);

            await Save(tenantDb);
            await platform.Log(user, RecordAuditAction, tenant.Id, ticket.Id.ToString(), ticket.ScopeId);

            return await ToDto(user, tenant, tenantDb, alert, canRecord);
        }
    }

    public Task Return(AppUser user, Guid organizationId, Guid alertId, ReturnExecutionRequest request) =>
        platform.AuditOperation(user, ReturnAuditAction, "Ticket", async () =>
        {
            await ReturnCore(user, organizationId, alertId, request);
            return true;
        });

    private async Task ReturnCore(AppUser user, Guid organizationId, Guid alertId, ReturnExecutionRequest request)
    {
        var (tenant, tenantDb, alert, canRecord) = await OpenAlert(user, organizationId, alertId);
        await using (tenantDb)
        {
            RequireAssignedExecution(user, alert, canRecord);
            var ticket = alert.Case!;
            var valid = ExecutionRules.ValidateReturn(request);
            CheckVersion(ticket.RowVersion, request.TicketRowVersion);
            Require(request.CoordinatorId != Guid.Empty, "Kies een coordinator.", 400);

            // US-15-AC04: only the confirmed route back to a coordinator; no free handover to other users.
            var coordinator = await CoordinatorsIn(tenant.Id, ticket.ScopeId)
                .SingleOrDefaultAsync(candidate => candidate.Id == request.CoordinatorId)
                ?? throw new SocException(403, "De ontvanger moet een Security Coordinator binnen deze scope zijn.");

            // The ticket stays under investigation, so the coordinator can assign it again (US-06).
            ticket.OwnerId = coordinator.Id;
            ticket.Owner = coordinator.UserName;

            AddHistory(tenantDb, ticket, user, clock.GetUtcNow(), ExecutionRules.ReturnKind,
                ExecutionRules.Serialize(valid, coordinator.Id));
            LogTenant(tenantDb, ticket.ScopeId, user.Id.ToString(), ReturnAuditAction, ticket.Id.ToString(), "Ticket", ticket.Id);

            await Save(tenantDb);
            await platform.Log(user, ReturnAuditAction, tenant.Id, ticket.Id.ToString(), ticket.ScopeId);
        }
    }

    public static bool IsAssignedExecution(AppUser user, Alert alert, bool canRecord) =>
        canRecord && alert.Case is { Status: TicketStatus.UnderInvestigation } ticket && ticket.OwnerId == user.Id;

    public static void RequireAssignedExecution(AppUser user, Alert alert, bool canRecord)
    {
        Require(canRecord);
        Require(alert.Case is not null, "Deze melding heeft geen ticket.", 409);
        // US-15-AC01: only the System Owner the ticket is assigned to.
        Require(alert.Case!.OwnerId == user.Id, "Alleen de toegewezen System Owner kan de uitvoering registreren.");
        Require(IsAssignedExecution(user, alert, canRecord), "Deze statusovergang is niet toegestaan.", 409);
    }

    // Unknown, other customer and outside your assignment all give the same 404, as in the work queue.
    private async Task<(Tenant Tenant, TenantDbContext Db, Alert Alert, bool CanRecord)> OpenAlert(
        AppUser user,
        Guid organizationId,
        Guid alertId)
    {
        var allowed = await OperationalAccess.AllowedScopes(db, user);
        Require(allowed.ContainsKey(organizationId), "Melding niet gevonden.", 404);
        var views = allowed[organizationId];
        var (tenant, scopes) = (await platform.Workspaces(user))
            .FirstOrDefault(candidate => candidate.Tenant.Id == organizationId);
        if (tenant is null)
        {
            throw new SocException(404, "Melding niet gevonden.");
        }

        var tenantDb = factory.Open(tenant);
        var alert = await OperationalAccess.Visible(tenantDb.Alerts, user.Id, scopes.Where(views.ContainsKey), views)
            .Include(candidate => candidate.Case)
            .SingleOrDefaultAsync(candidate => candidate.Id == alertId);
        if (alert is null)
        {
            await tenantDb.DisposeAsync();
            throw new SocException(404, "Melding niet gevonden.");
        }

        var canRecord = await new RolePolicy(db).AllowsAsync(user, tenant.Id, alert.ScopeId, ScopePermission.RecordExecution);
        return (tenant, tenantDb, alert, canRecord);
    }

    private async Task<TicketExecution> ToDto(
        AppUser user,
        Tenant tenant,
        TenantDbContext tenantDb,
        Alert alert,
        bool canRecord)
    {
        var ticket = alert.Case!;
        var entries = await tenantDb.CaseEvents.AsNoTracking()
            .Where(entry => entry.CaseId == ticket.Id && entry.Kind == ExecutionRules.ExecutionKind)
            .OrderBy(entry => entry.At)
            .ToListAsync();
        var records = entries
            .Select(entry => ExecutionRules.ReadExecution(entry.Text, entry.Actor, entry.At))
            .OfType<ExecutionRecord>()
            .ToList();

        var mayRecord = IsAssignedExecution(user, alert, canRecord);
        var analyst = mayRecord ? await ValidatingAnalyst(tenant.Id, alert) : null;

        return new TicketExecution
        {
            AlertId = alert.Id,
            TicketId = ticket.Id,
            TicketStatus = ticket.Status.ToString(),
            Records = records,
            CanRecord = mayRecord,
            Analyst = analyst?.Name,
            Coordinators = mayRecord
                ? await CoordinatorsIn(tenant.Id, ticket.ScopeId)
                    .OrderBy(candidate => candidate.Name)
                    .ThenBy(candidate => candidate.Id)
                    .Select(candidate => new ExecutionCoordinator(candidate.Id, candidate.Name))
                    .ToListAsync()
                : [],
            TicketRowVersion = Convert.ToBase64String(ticket.RowVersion)
        };
    }

    // The analyst must still be active and hold an analyst role in the same customer and scope.
    private async Task<AppUser?> ValidatingAnalyst(Guid tenantId, Alert alert)
    {
        if (alert.OwnerId is not { } analystId)
        {
            return null;
        }

        var access = new OperationalAccess(db);
        return await access.Assignees(tenantId, alert.ScopeId, SocRoles.Analist)
                .SingleOrDefaultAsync(candidate => candidate.Id == analystId)
            ?? await access.Assignees(tenantId, alert.ScopeId, SocRoles.SeniorAnalist)
                .SingleOrDefaultAsync(candidate => candidate.Id == analystId);
    }

    private IQueryable<AppUser> CoordinatorsIn(Guid tenantId, Guid scopeId) =>
        new OperationalAccess(db).Assignees(tenantId, scopeId, SocRoles.SecurityCoordinator);

    private static void AddHistory(
        TenantDbContext tenantDb,
        ResearchCase ticket,
        AppUser user,
        DateTimeOffset at,
        string kind,
        string text) =>
        tenantDb.CaseEvents.Add(new CaseEvent
        {
            ScopeId = ticket.ScopeId,
            CaseId = ticket.Id,
            At = at,
            Actor = user.Name,
            Kind = kind,
            Text = text,
            Visible = false
        });

    private static async Task Save(TenantDbContext tenantDb)
    {
        try
        {
            await tenantDb.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new SocException(409, "Dit record is ondertussen gewijzigd. Vernieuw de gegevens.");
        }
    }
}
