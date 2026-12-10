using System.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public enum WorkQueueView
{
    None,
    Own,
    Scope
}

public sealed record WorkQueueFilter(
    Guid? OrganizationId,
    AlertStatus? Status,
    PriorityLevel? Priority,
    DateTimeOffset? From,
    DateTimeOffset? To,
    bool Oldest,
    int Page,
    int PageSize);

// US-04: one shared query over the tenant schemas the user is assigned to.
// One row per alert; a linked ticket and investigation lead responsibility (docs/WORKQUEUE.md §2).
public sealed class WorkQueueService(
    SocDbContext db,
    TenantDbFactory factory,
    SocService platform)
{
    internal const string AuditAction = "Werkvoorraad geraadpleegd";
    internal const string DetailAuditAction = "Werkvoorraaditem geraadpleegd";

    private static readonly AlertStatus[] ClosedStatuses = [AlertStatus.Dismissed, AlertStatus.Resolved];

    // Proposed mapping until the US-45 rights matrix is confirmed; see docs/WORKQUEUE.md.
    public static WorkQueueView ViewFor(string role) => role switch
    {
        SocRoles.Analist => WorkQueueView.Own,
        SocRoles.SeniorAnalist or SocRoles.SecurityCoordinator or SocRoles.SocTeamleider => WorkQueueView.Scope,
        _ => WorkQueueView.None
    };

    // Without a ticket the alert owner is responsible. Once linked, the investigation owner leads,
    // falling back to the ticket owner; the earlier alert owner no longer counts.
    public static (Guid? OwnerId, string ResponsibleFor) Responsible(
        Guid? alertOwner,
        Guid? ticketId,
        Guid? ticketOwner,
        Guid? investigationOwner) =>
        ticketId is null ? (alertOwner, "Alert")
        : investigationOwner is not null ? (investigationOwner, "Investigation")
        : (ticketOwner, "Ticket");

    public static WorkQueueFilter Validate(WorkQueueQuery query)
    {
        AlertStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            Require(Enum.TryParse<AlertStatus>(query.Status, out var parsed) && Enum.IsDefined(parsed) &&
                !int.TryParse(query.Status, out _), "Ongeldige status.", 400);
            status = parsed;
        }

        PriorityLevel? priority = null;
        if (!string.IsNullOrWhiteSpace(query.Priority))
        {
            Require(!int.TryParse(query.Priority, out _), "Ongeldige prioriteit.", 400);
            priority = Priority(query.Priority);
        }

        var sort = string.IsNullOrWhiteSpace(query.Sort) ? "newest" : query.Sort;
        Require(sort is "newest" or "oldest", "Ongeldige sortering.", 400);
        Require(query.From is null || query.To is null || query.From <= query.To,
            "De begindatum ligt na de einddatum.", 400);
        Require(query.PageSize is >= 1 and <= WorkQueueLimits.MaxPageSize, "Ongeldige paginagrootte.", 400);
        Require(query.Page >= 1 && (long)query.Page * query.PageSize <= WorkQueueLimits.MaxResultWindow,
            "Ongeldige pagina. Verfijn de filters om verder te zoeken.", 400);

        return new WorkQueueFilter(query.OrganizationId, status, priority, query.From, query.To,
            sort == "oldest", query.Page, query.PageSize);
    }

    public async Task<WorkQueuePage> Query(AppUser user, WorkQueueQuery query)
    {
        var view = ViewFor(user.Role);
        Require(view != WorkQueueView.None);

        var filter = Validate(query);
        var workspaces = await platform.Workspaces(user, filter.OrganizationId);

        // Every tenant returns at most its first page*pageSize rows; the merged order decides the page.
        var window = filter.Page * filter.PageSize;
        var rows = new List<WorkQueueItem>();
        var total = 0;

        foreach (var (tenant, scopes) in workspaces)
        {
            await using var tenantDb = factory.Open(tenant);
            var alerts = Filtered(Visible(tenantDb.Alerts.AsNoTracking(), view, user.Id, scopes), filter);

            total += await alerts.CountAsync();

            var ordered = filter.Oldest
                ? alerts.OrderBy(alert => alert.CreatedAt).ThenBy(alert => alert.Id)
                : alerts.OrderByDescending(alert => alert.CreatedAt).ThenByDescending(alert => alert.Id);

            rows.AddRange((await Project(ordered.Take(window)).ToListAsync()).Select(row => ToItem(row, tenant)));
        }

        var page = Order(rows, filter.Oldest)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToList();

        var items = await WithOwnerNames(page);

        await AuditQuery(user, workspaces, filter, items);

        return new WorkQueuePage
        {
            Items = items,
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = total
        };
    }

    // Same visibility as the list, independent of filters and paging. Unknown and unauthorized give the same 404.
    public async Task<WorkQueueDetail> Detail(AppUser user, Guid organizationId, Guid alertId)
    {
        var view = ViewFor(user.Role);
        Require(view != WorkQueueView.None);

        var workspace = (await platform.Workspaces(user))
            .FirstOrDefault(candidate => candidate.Tenant.Id == organizationId);
        Require(workspace.Tenant is not null, "Melding niet gevonden.", 404);

        var (tenant, scopes) = workspace;
        await using var tenantDb = factory.Open(tenant);
        var alerts = Visible(tenantDb.Alerts.AsNoTracking(), view, user.Id, scopes)
            .Where(alert => alert.Id == alertId);

        var row = await Project(alerts).SingleOrDefaultAsync();
        Require(row is not null, "Melding niet gevonden.", 404);

        var extra = await alerts
            .Select(alert => new { alert.Description, alert.Triage, alert.OccurredAt, alert.FirstHandledAt })
            .SingleAsync();
        var history = await alerts
            .SelectMany(alert => alert.History)
            .OrderBy(entry => entry.At)
            .Select(entry => new WorkQueueHistoryEvent(entry.At, entry.Actor, entry.Text))
            .ToListAsync();

        var item = (await WithOwnerNames([ToItem(row!, tenant)])).Single();

        LogTenant(tenantDb, item.ScopeId, user.Id.ToString(), DetailAuditAction, alertId.ToString());
        await tenantDb.SaveChangesAsync();
        await platform.Log(user, DetailAuditAction, tenant.Id, alertId.ToString());

        return new WorkQueueDetail
        {
            Item = item,
            Description = NullIfBlank(extra.Description),
            Classification = NullIfBlank(extra.Triage),
            OccurredAt = extra.OccurredAt,
            FirstHandledAt = extra.FirstHandledAt,
            History = history
        };
    }

    private static IQueryable<Alert> Visible(
        IQueryable<Alert> alerts,
        WorkQueueView view,
        Guid userId,
        List<Guid> scopes)
    {
        alerts = alerts.Where(alert => scopes.Contains(alert.ScopeId));

        // Current responsibility only: after a transfer the former owner loses access.
        return view == WorkQueueView.Own
            ? alerts.Where(alert =>
                (alert.CaseId == null && alert.OwnerId == userId) ||
                (alert.Case != null &&
                    (alert.Case.OwnerId == userId ||
                        (alert.Case.Investigation != null && alert.Case.Investigation.OwnerId == userId))))
            : alerts;
    }

    private static IQueryable<Alert> Filtered(IQueryable<Alert> alerts, WorkQueueFilter filter)
    {
        alerts = filter.Status is { } status
            ? alerts.Where(alert => alert.Status == status)
            : alerts.Where(alert => !ClosedStatuses.Contains(alert.Status));

        if (filter.Priority is { } priority)
        {
            alerts = alerts.Where(alert => alert.Priority == priority);
        }

        if (filter.From is { } from)
        {
            alerts = alerts.Where(alert => alert.CreatedAt >= from);
        }

        if (filter.To is { } to)
        {
            alerts = alerts.Where(alert => alert.CreatedAt <= to);
        }

        return alerts;
    }

    private sealed record Row(
        Guid Id,
        string Number,
        Guid ScopeId,
        string Title,
        string Source,
        AlertStatus Status,
        PriorityLevel? Priority,
        DateTimeOffset CreatedAt,
        DateTimeOffset? Deadline,
        Guid? AlertOwnerId,
        Guid? TicketId,
        string? TicketNumber,
        TicketStatus? TicketStatus,
        Guid? TicketOwnerId,
        InvestigationStatus? InvestigationStatus,
        Guid? InvestigationOwnerId);

    private static IQueryable<Row> Project(IQueryable<Alert> alerts) => alerts.Select(alert => new Row(
        alert.Id,
        alert.Number,
        alert.ScopeId,
        alert.Title,
        alert.Source,
        alert.Status,
        alert.Priority,
        alert.CreatedAt,
        alert.Deadline,
        alert.OwnerId,
        alert.CaseId,
        alert.Case != null ? alert.Case.Number : null,
        alert.Case != null ? (TicketStatus?)alert.Case.Status : null,
        alert.Case != null ? alert.Case.OwnerId : null,
        alert.Case != null && alert.Case.Investigation != null ? (InvestigationStatus?)alert.Case.Investigation.Status : null,
        alert.Case != null && alert.Case.Investigation != null ? alert.Case.Investigation.OwnerId : null));

    private static WorkQueueItem ToItem(Row row, Tenant tenant)
    {
        var (ownerId, responsibleFor) = Responsible(
            row.AlertOwnerId, row.TicketId, row.TicketOwnerId, row.InvestigationOwnerId);

        return new WorkQueueItem
        {
            Id = row.Id,
            Number = row.Number,
            OrganizationId = tenant.Id,
            OrganizationName = tenant.Name,
            ScopeId = row.ScopeId,
            Title = NullIfBlank(row.Title),
            Source = NullIfBlank(row.Source),
            Status = row.Status.ToString(),
            Priority = row.Priority?.ToString(),
            OwnerId = ownerId,
            ResponsibleFor = responsibleFor,
            ReceivedAt = row.CreatedAt,
            Deadline = row.Deadline,
            TicketId = row.TicketId,
            TicketNumber = row.TicketNumber,
            TicketStatus = row.TicketStatus?.ToString(),
            TicketOwnerId = row.TicketOwnerId,
            InvestigationStatus = row.InvestigationStatus?.ToString()
        };
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    // Same order as SQL Server, including its uniqueidentifier ordering for ties.
    internal static IEnumerable<WorkQueueItem> Order(IEnumerable<WorkQueueItem> rows, bool oldest) => oldest
        ? rows.OrderBy(row => row.ReceivedAt).ThenBy(row => new SqlGuid(row.Id))
        : rows.OrderByDescending(row => row.ReceivedAt).ThenByDescending(row => new SqlGuid(row.Id));

    private async Task<List<WorkQueueItem>> WithOwnerNames(List<WorkQueueItem> page)
    {
        var ownerIds = page.Where(row => row.OwnerId.HasValue).Select(row => row.OwnerId!.Value).Distinct().ToList();
        var names = await db.Users
            .Where(user => ownerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name);

        return page.Select(row => row with
        {
            OwnerName = row.OwnerId is { } id && names.TryGetValue(id, out var name) ? name : null
        }).ToList();
    }

    // One platform row per queried customer and one tenant row per queried scope, without customer content.
    private async Task AuditQuery(
        AppUser user,
        List<(Tenant Tenant, List<Guid> Scopes)> workspaces,
        WorkQueueFilter filter,
        List<WorkQueueItem> items)
    {
        foreach (var (tenant, scopes) in workspaces)
        {
            await using var tenantDb = factory.Open(tenant);
            foreach (var scope in scopes)
            {
                var results = items.Count(item => item.OrganizationId == tenant.Id && item.ScopeId == scope);
                LogTenant(tenantDb, scope, user.Id.ToString(), AuditAction, AuditTarget(filter, results));
            }
            await tenantDb.SaveChangesAsync();
        }

        await platform.LogForTenants(
            user,
            AuditAction,
            workspaces.Select(workspace => workspace.Tenant.Id),
            AuditTarget(filter, items.Count));
    }

    private static string AuditTarget(WorkQueueFilter filter, int count) =>
        $"status={filter.Status?.ToString() ?? "open"};priority={filter.Priority?.ToString() ?? "*"};" +
        $"sort={(filter.Oldest ? "oldest" : "newest")};page={filter.Page};results={count}";
}
