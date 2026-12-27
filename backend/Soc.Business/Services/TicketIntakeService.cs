
using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed class TicketIntakeService(
    SocDbContext db,
    TenantDbFactory factory,
    SocService platform,
    WorkflowTransitionService workflow,
    TimeProvider timeProvider)
{
    public const string RegistrationAuditAction =
        "Ticket geregistreerd";

    public const string HandoverAuditAction =
        "Ticket overgedragen naar analyse";

    private const int PageSize = 50;

    public async Task<TicketIntakePage> ListAsync(
        AppUser user,
        Guid organizationId,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var (tenant, scopes) = await GetWorkspaceAsync(
            user, organizationId);

        Require(
            page is >= 1 and <= 200,
            "Ongeldige pagina.",
            400);

        await using var tenantDb = factory.Open(tenant);

        var alerts = await tenantDb.Alerts
            .AsNoTracking()
            .Where(alert =>
                scopes.Contains(alert.ScopeId) &&
                alert.Status == AlertStatus.New &&
                alert.OwnerId == null &&
                (alert.CaseId == null ||
                    (alert.Case != null &&
                     alert.Case.Status == TicketStatus.Open &&
                     alert.Case.OwnerId == user.Id)))
            .OrderBy(alert => alert.CreatedAt)
            .ThenBy(alert => alert.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize + 1)
            .Select(alert => new
            {
                alert.Id,
                alert.ScopeId,
                alert.Number,
                alert.Title,
                alert.Description,
                alert.Source,
                alert.Status,
                alert.CreatedAt,
                alert.CaseId,
                alert.RowVersion,
                TicketNumber = alert.Case != null
                    ? alert.Case.Number : null,
                RegisteredAt = alert.Case != null
                    ? (DateTimeOffset?)alert.Case.CreatedAt : null,
                TicketRowVersion = alert.Case != null
                    ? alert.Case.RowVersion : null
            })
            .ToListAsync(cancellationToken);

        var items = alerts.Take(PageSize)
            .Select(alert => new TicketIntakeItem(
                alert.Id,
                alert.ScopeId,
                alert.Number,
                alert.Title,
                alert.Description,
                alert.Source,
                alert.Status.ToString(),
                alert.CreatedAt,
                alert.CaseId,
                alert.TicketNumber,
                alert.RegisteredAt,
                Convert.ToBase64String(alert.RowVersion),
                alert.TicketRowVersion is null
                    ? null
                    : Convert.ToBase64String(
                        alert.TicketRowVersion)))
            .ToList();

        foreach (var scopeId in scopes)
        {
            LogTenant(
                tenantDb,
                scopeId,
                user.Id.ToString(),
                "Intake geraadpleegd",
                $"page={page}");
        }

        await SaveAsync(tenantDb, cancellationToken);

        return new TicketIntakePage(
            items,
            page,
            alerts.Count > PageSize);
    }

    public async Task<IReadOnlyList<IntakeAnalyst>> GetAnalystsAsync(
        AppUser user,
        Guid organizationId,
        Guid alertId,
        CancellationToken cancellationToken = default)
    {
        var (tenant, scopes) = await GetWorkspaceAsync(
            user, organizationId);

        await using var tenantDb = factory.Open(tenant);

        var alert = await GetAlertAsync(
            tenantDb, scopes, alertId, cancellationToken);

        var ticket = alert.Case
            ?? throw new SocException(
                409, "Deze melding is nog niet geregistreerd.");

        WorkflowTransitionService.CheckCurrent(
            alert.Status,
            AlertStatus.New,
            alert.OwnerId,
            null);

        WorkflowTransitionService.CheckCurrent(
            ticket.Status,
            TicketStatus.Open,
            ticket.OwnerId,
            user.Id);

        var analysts = await db.Users
            .AsNoTracking()
            .Where(analyst =>
                analyst.IsActive &&
                analyst.DeletedAt == null &&
                analyst.Id != user.Id &&
                (analyst.Role == SocRoles.Analist ||
                 analyst.Role == SocRoles.SeniorAnalist) &&
                db.Assignments.Any(assignment =>
                    assignment.UserId == analyst.Id &&
                    assignment.TenantId == tenant.Id &&
                    assignment.ScopeId == alert.ScopeId))
            .OrderBy(analyst => analyst.Name)
            .ThenBy(analyst => analyst.Id)
            .Select(analyst => new IntakeAnalyst(
                analyst.Id,
                analyst.Name))
            .ToListAsync(cancellationToken);

        LogTenant(
            tenantDb,
            alert.ScopeId,
            user.Id.ToString(),
            "Beschikbare analisten geraadpleegd",
            ticket.Id.ToString());

        await SaveAsync(tenantDb, cancellationToken);

        return analysts;
    }

    public async Task<TicketIntakeResponse> RegisterAsync(
        AppUser user,
        Guid organizationId,
        Guid alertId,
        RegisterTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        var (tenant, scopes) = await GetWorkspaceAsync(
            user, organizationId);

        await using var tenantDb = factory.Open(tenant);

        var alert = await GetAlertAsync(
            tenantDb, scopes, alertId, cancellationToken);

        Require(
            alert.CaseId is null,
            "Deze melding is al geregistreerd.",
            409);

        WorkflowTransitionService.CheckCurrent(
            alert.Status,
            AlertStatus.New,
            alert.OwnerId,
            null);

        CheckVersion(
            alert.RowVersion,
            request.AlertRowVersion);

        var title = Required(request.Title, 500);
        var description = Required(request.Description, 4000);
        var now = timeProvider.GetUtcNow();
        var ticketId = Guid.NewGuid();

        var ticket = new ResearchCase
        {
            Id = ticketId,
            ScopeId = alert.ScopeId,
            Number = $"TKT-{ticketId:N}",
            Title = title,
            Status = TicketStatus.Open,
            OwnerId = user.Id,
            CreatedAt = now
        };

        // Preserve the original alert ID and raw payload.
        alert.Title = title;
        alert.Description = description;
        alert.CaseId = ticket.Id;

        tenantDb.Cases.Add(ticket);

        tenantDb.CaseEvents.Add(new CaseEvent
        {
            ScopeId = ticket.ScopeId,
            CaseId = ticket.Id,
            At = now,
            Actor = user.Id.ToString(),
            Kind = "Registration",
            Text = $"Ticket geregistreerd vanuit melding {alert.Id:D}.",
            Visible = false
        });

        LogTenant(
            tenantDb,
            ticket.ScopeId,
            user.Id.ToString(),
            RegistrationAuditAction,
            ticket.Id.ToString());

        await SaveAsync(tenantDb, cancellationToken);

        return ToResponse(tenant, alert, ticket);
    }

    public async Task<TicketIntakeResponse> HandoverAsync(
        AppUser user,
        Guid organizationId,
        Guid alertId,
        HandoverTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        var (tenant, scopes) = await GetWorkspaceAsync(
            user, organizationId);

        await using var tenantDb = factory.Open(tenant);

        var alert = await GetAlertAsync(
            tenantDb, scopes, alertId, cancellationToken);

        var ticket = alert.Case
            ?? throw new SocException(
                409, "Deze melding is nog niet geregistreerd.");

        WorkflowTransitionService.CheckCurrent(
            alert.Status,
            AlertStatus.New,
            alert.OwnerId,
            null);

        WorkflowTransitionService.CheckCurrent(
            ticket.Status,
            TicketStatus.Open,
            ticket.OwnerId,
            user.Id);

        CheckVersion(
            alert.RowVersion,
            request.AlertRowVersion);

        CheckVersion(
            ticket.RowVersion,
            request.TicketRowVersion);

        Require(
            request.AnalystId != Guid.Empty &&
            request.AnalystId != user.Id,
            "Selecteer een bevoegde analist.",
            400);

        var explanation = Required(
            request.Explanation, 2000);

        var analyst = await workflow.RequireActiveOwnerAsync(
            tenant.Id,
            ticket.ScopeId,
            request.AnalystId,
            cancellationToken);

        Require(
            Analyst(analyst),
            "De ontvanger moet een analist zijn.");

        var now = timeProvider.GetUtcNow();

        alert.Status = AlertStatus.PendingReview;
        alert.OwnerId = analyst.Id;
        ticket.OwnerId = analyst.Id;

        WorkflowTransitionService.AddHandoverHistory(
            tenantDb,
            ticket,
            user,
            analyst,
            explanation,
            now);

        LogTenant(
            tenantDb,
            ticket.ScopeId,
            user.Id.ToString(),
            HandoverAuditAction,
            ticket.Id.ToString());

        await SaveAsync(tenantDb, cancellationToken);

        return ToResponse(tenant, alert, ticket);
    }

    private async Task<(Tenant Tenant, List<Guid> Scopes)>
        GetWorkspaceAsync(
            AppUser user,
            Guid organizationId)
    {
        Require(
            user.IsActive && user.DeletedAt is null,
            "Log opnieuw in.",
            401);

        Require(
            user.Role == SocRoles.TicketIntakeOfficer);

        var workspaces = await platform.Workspaces(
            user, organizationId);

        var workspace = workspaces.FirstOrDefault();

        Require(
            workspace.Tenant is not null,
            "Toegang geweigerd.");

        var scopes = await db.Scopes
            .AsNoTracking()
            .Where(scope =>
                scope.TenantId == organizationId &&
                workspace.Scopes.Contains(scope.Id))
            .Select(scope => scope.Id)
            .ToListAsync();

        Require(scopes.Count > 0);

        return (workspace.Tenant!, scopes);
    }

    private static async Task<Alert> GetAlertAsync(
        TenantDbContext tenantDb,
        List<Guid> scopes,
        Guid alertId,
        CancellationToken cancellationToken)
    {
        return await tenantDb.Alerts
            .Include(alert => alert.Case)
            .SingleOrDefaultAsync(
                alert => alert.Id == alertId &&
                    scopes.Contains(alert.ScopeId),
                cancellationToken)
            ?? throw new SocException(
                404, "Melding niet gevonden.");
    }

    private static async Task SaveAsync(
        TenantDbContext tenantDb,
        CancellationToken cancellationToken)
    {
        try
        {
            await tenantDb.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new SocException(
                409,
                "Dit record is ondertussen gewijzigd. " +
                "Vernieuw de gegevens.");
        }
    }

    private static TicketIntakeResponse ToResponse(
        Tenant tenant,
        Alert alert,
        ResearchCase ticket)
    {
        return new TicketIntakeResponse(
            tenant.Id,
            ticket.ScopeId,
            alert.Id,
            ticket.Id,
            ticket.Number,
            alert.Source,
            ticket.Title,
            alert.Description,
            alert.Status.ToString(),
            ticket.Status.ToString(),
            ticket.OwnerId,
            alert.CreatedAt,
            ticket.CreatedAt,
            Convert.ToBase64String(alert.RowVersion),
            Convert.ToBase64String(ticket.RowVersion));
    }
}
