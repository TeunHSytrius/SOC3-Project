using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

// US-07: human classification and the step from analysis to the coordinator (docs/CLASSIFICATION.md).
// Reading follows the work queue; writing is limited to the analyst who received the ticket at intake.
// The status, owner and handover checks follow the workflow contract of US-37 (docs/CLASSIFICATION.md §6).
public sealed class ClassificationService(
    SocDbContext db,
    TenantDbFactory factory,
    SocService platform,
    TimeProvider clock)
{
    public const string ReadAuditAction = "Classificatie geraadpleegd";
    public const string ClassifyAuditAction = "Melding geclassificeerd";
    public const string HandoverAuditAction = "Ticket overgedragen naar coordinator";

    public async Task<AlertClassification> Get(AppUser user, Guid organizationId, Guid alertId)
    {
        var (tenant, tenantDb, alert, analyst) = await OpenAlert(user, organizationId, alertId);
        await using (tenantDb)
        {
            LogTenant(tenantDb, alert.ScopeId, user.Id.ToString(), ReadAuditAction, alertId.ToString(), "Alert", alert.Id);
            await tenantDb.SaveChangesAsync();
            await platform.Log(user, ReadAuditAction, tenant.Id, alertId.ToString(), alert.ScopeId);

            return await ToDto(user, tenant, alert, analyst);
        }
    }

    public Task<AlertClassification> Classify(AppUser user, Guid organizationId, Guid alertId, ClassifyAlertRequest request) =>
        platform.AuditOperation(user, ClassifyAuditAction, "Alert", () => ClassifyCore(user, organizationId, alertId, request));

    private async Task<AlertClassification> ClassifyCore(
        AppUser user,
        Guid organizationId,
        Guid alertId,
        ClassifyAlertRequest request)
    {
        var (tenant, tenantDb, alert, analyst) = await OpenAlert(user, organizationId, alertId);
        await using (tenantDb)
        {
            RequireAssignedAnalysis(user, alert, analyst);
            var valid = ClassificationRules.Validate(request);
            CheckVersion(alert.RowVersion, request.AlertRowVersion);

            var now = clock.GetUtcNow();
            alert.Triage = valid.Outcome;
            alert.ClassificationCategory = valid.Category;
            alert.ClassificationSeverity = valid.Severity;
            alert.ClassificationImpact = valid.Impact;
            alert.ClassificationFindings = valid.Findings;
            alert.ClassificationReason = valid.Reason;
            alert.ClassifiedAt = now;
            alert.ClassifiedById = user.Id;
            // Classifying is the analyst's first handling unless an earlier step already recorded one (TO §9.1).
            alert.FirstHandledAt ??= now;
            // Every outcome keeps the alert open. Closing noise waits for a confirmed route (US-07-AC04).
            alert.Status = AlertStatus.UnderReview;

            AddHistory(tenantDb, alert.Case!, user, now, "Classification",
                $"Melding geclassificeerd als {TriageOutcomes.Label(valid.Outcome)}: {valid.Reason}");
            LogTenant(tenantDb, alert.ScopeId, user.Id.ToString(), ClassifyAuditAction, alertId.ToString(), "Alert", alert.Id);

            await Save(tenantDb);
            await platform.Log(user, ClassifyAuditAction, tenant.Id, alertId.ToString(), alert.ScopeId);

            return await ToDto(user, tenant, alert, analyst);
        }
    }

    public Task Handover(AppUser user, Guid organizationId, Guid alertId, HandoverToCoordinatorRequest request) =>
        platform.AuditOperation(user, HandoverAuditAction, "Ticket", async () =>
        {
            await HandoverCore(user, organizationId, alertId, request);
            return true;
        });

    private async Task HandoverCore(
        AppUser user,
        Guid organizationId,
        Guid alertId,
        HandoverToCoordinatorRequest request)
    {
        var (tenant, tenantDb, alert, analyst) = await OpenAlert(user, organizationId, alertId);
        await using (tenantDb)
        {
            RequireAssignedAnalysis(user, alert, analyst);
            var ticket = alert.Case!;
            Require(alert.Status == AlertStatus.UnderReview, "Deze statusovergang is niet toegestaan.", 409);
            Require(alert.ClassifiedAt is not null && alert.Triage == TriageOutcomes.ConfirmedIncident,
                "Alleen een bevestigd incident met een volledige classificatie kan naar de coordinator.", 409);
            CheckVersion(alert.RowVersion, request.AlertRowVersion);
            CheckVersion(ticket.RowVersion, request.TicketRowVersion);
            Require(request.CoordinatorId != Guid.Empty, "Kies een coordinator.", 400);
            var explanation = Required(request.Explanation, 2000);

            var coordinator = await ActiveCoordinator(tenant.Id, ticket.ScopeId, request.CoordinatorId);

            // Alert.OwnerId stays: it records who handled the alert. The ticket owner leads from here.
            alert.Status = AlertStatus.Escalated;
            ticket.OwnerId = coordinator.Id;

            AddHistory(tenantDb, ticket, user, clock.GetUtcNow(), "Handover",
                $"Overgedragen aan coordinator {coordinator.Name}: {explanation}");
            LogTenant(tenantDb, ticket.ScopeId, user.Id.ToString(), HandoverAuditAction, ticket.Id.ToString(), "Ticket", ticket.Id);

            await Save(tenantDb);
            await platform.Log(user, HandoverAuditAction, tenant.Id, ticket.Id.ToString(), ticket.ScopeId);
        }
    }

    public static bool IsAssignedAnalysis(AppUser user, Alert alert, bool analyst) =>
        analyst &&
        alert.Case is { Status: TicketStatus.Open } ticket &&
        alert.Status is AlertStatus.PendingReview or AlertStatus.UnderReview &&
        alert.OwnerId == user.Id &&
        ticket.OwnerId == user.Id;

    public static void RequireAssignedAnalysis(AppUser user, Alert alert, bool analyst)
    {
        Require(analyst);
        Require(alert.Case is not null && alert.Status != AlertStatus.New,
            "Deze melding is nog niet door de intake doorgezet.", 409);
        // A senior analyst sees the whole scope, but only the assigned analyst classifies.
        Require(alert.OwnerId == user.Id && alert.Case!.OwnerId == user.Id,
            "Alleen de toegewezen analist kan deze melding classificeren.");
        Require(IsAssignedAnalysis(user, alert, analyst), "Deze statusovergang is niet toegestaan.", 409);
    }

    // Unknown, other customer and outside your assignment all give the same 404, as in the work queue.
    private async Task<(Tenant Tenant, TenantDbContext Db, Alert Alert, bool Analyst)> OpenAlert(
        AppUser user,
        Guid organizationId,
        Guid alertId)
    {
        var allowed = await OperationalAccess.AllowedScopes(db, user, includeAssignedTickets: false);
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

        var canClassify = await new RolePolicy(db).AllowsAsync(user, tenant.Id, alert.ScopeId, ScopePermission.ClassifyAlert);
        return (tenant, tenantDb, alert, canClassify);
    }

    private async Task<AlertClassification> ToDto(AppUser user, Tenant tenant, Alert alert, bool analyst)
    {
        var canClassify = IsAssignedAnalysis(user, alert, analyst);
        var canHandover = canClassify && alert.ClassifiedAt is not null &&
            alert.Triage == TriageOutcomes.ConfirmedIncident;

        var classifiedBy = alert.ClassifiedById is { } analystId
            ? await db.Users.Where(candidate => candidate.Id == analystId)
                .Select(candidate => candidate.Name).SingleOrDefaultAsync()
            : null;

        return new AlertClassification
        {
            AlertId = alert.Id,
            TicketId = alert.CaseId,
            Outcome = string.IsNullOrWhiteSpace(alert.Triage) ? null : alert.Triage,
            Category = alert.ClassificationCategory,
            Severity = alert.ClassificationSeverity,
            Impact = alert.ClassificationImpact,
            Findings = alert.ClassificationFindings,
            Reason = alert.ClassificationReason,
            ClassifiedAt = alert.ClassifiedAt,
            ClassifiedBy = classifiedBy,
            CanClassify = canClassify,
            CanHandover = canHandover,
            Coordinators = canHandover ? await Coordinators(tenant.Id, alert.ScopeId) : [],
            AlertRowVersion = Convert.ToBase64String(alert.RowVersion),
            TicketRowVersion = alert.Case is null ? null : Convert.ToBase64String(alert.Case.RowVersion)
        };
    }

    // Only an active coordinator assigned to the same customer and scope can receive the ticket.
    private async Task<AppUser> ActiveCoordinator(Guid tenantId, Guid scopeId, Guid coordinatorId)
    {
        var coordinator = await CoordinatorsIn(tenantId, scopeId)
            .SingleOrDefaultAsync(candidate => candidate.Id == coordinatorId);
        return coordinator ?? throw new SocException(403, "De ontvanger moet een Security Coordinator binnen deze scope zijn.");
    }

    private IQueryable<AppUser> CoordinatorsIn(Guid tenantId, Guid scopeId) =>
        new OperationalAccess(db).Assignees(tenantId, scopeId, SocRoles.SecurityCoordinator);

    private Task<List<ClassificationCoordinator>> Coordinators(Guid tenantId, Guid scopeId) =>
        CoordinatorsIn(tenantId, scopeId)
            .OrderBy(candidate => candidate.Name)
            .ThenBy(candidate => candidate.Id)
            .Select(candidate => new ClassificationCoordinator(candidate.Id, candidate.Name))
            .ToListAsync();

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
