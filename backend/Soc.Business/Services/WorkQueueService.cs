using System.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

[Flags]
public enum WorkQueueView
{
    None = 0,
    Own = 1,
    AssignedTickets = 2,
    Scope = 4
}

public sealed record WorkQueueFilter(
    Guid? OrganizationId,
    AlertStatus? Status,
    PriorityLevel? Priority,
    DateTimeOffset? From,
    DateTimeOffset? To,
    WorkQueueSort Sort,
    int Page,
    int PageSize);

public enum WorkQueueSort
{
    Oldest,
    Newest,
    Priority
}

// US-04: one shared query over the assigned tenants in workflow storage.
// One row per alert; a linked ticket and investigation lead responsibility (docs/WORKQUEUE.md §2).
public sealed class WorkQueueService(
    SocDbContext db,
    TenantDbFactory factory,
    SocService platform,
    SlaPolicyCatalog policies)
{
    internal const string AuditAction = "Werkvoorraad geraadpleegd";
    internal const string DetailAuditAction = "Werkvoorraaditem geraadpleegd";

    private static readonly AlertStatus[] ClosedAlertStatuses = [AlertStatus.Dismissed, AlertStatus.Resolved];
    private static readonly TicketStatus[] ClosedTicketStatuses = [TicketStatus.Resolved, TicketStatus.Closed];

    public static WorkQueueView ViewFor(string role) => RolePolicy.WorkQueueViewFor(role);

    internal static async Task<Dictionary<Guid, Dictionary<Guid, WorkQueueView>>> AllowedScopes(
        SocDbContext db, AppUser user, bool includeAssignedTickets = true)
    {
        var grants = await new RolePolicy(db).ScopedRolesAsync(user);
        var allowed = grants.Select(grant => (grant.TenantId, grant.ScopeId, View: ViewFor(grant.Role)))
            .Where(grant => grant.View != WorkQueueView.None &&
                (includeAssignedTickets || grant.View != WorkQueueView.AssignedTickets))
            .GroupBy(grant => grant.TenantId)
            .ToDictionary(tenant => tenant.Key, tenant => tenant.GroupBy(grant => grant.ScopeId)
                .ToDictionary(scope => scope.Key, scope => scope.Aggregate(WorkQueueView.None, (view, grant) => view | grant.View)));
        Require(allowed.Count > 0);
        return allowed;
    }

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

        // FIFO is the default order (TO §4.2, §9.1; FO AC-02).
        var sort = (string.IsNullOrWhiteSpace(query.Sort) ? "oldest" : query.Sort) switch
        {
            "oldest" => WorkQueueSort.Oldest,
            "newest" => WorkQueueSort.Newest,
            "priority" => WorkQueueSort.Priority,
            _ => throw new SocException(400, "Ongeldige sortering.")
        };
        Require(query.From is null || query.To is null || query.From <= query.To,
            "De begindatum ligt na de einddatum.", 400);
        Require(query.PageSize is >= 1 and <= WorkQueueLimits.MaxPageSize, "Ongeldige paginagrootte.", 400);
        Require(query.Page >= 1 && (long)query.Page * query.PageSize <= WorkQueueLimits.MaxResultWindow,
            "Ongeldige pagina. Verfijn de filters om verder te zoeken.", 400);

        return new WorkQueueFilter(query.OrganizationId, status, priority, query.From, query.To,
            sort, query.Page, query.PageSize);
    }

    public async Task<WorkQueuePage> Query(AppUser user, WorkQueueQuery query)
    {
        var allowed = await AllowedScopes(db, user);
        var filter = Validate(query);
        Require(filter.OrganizationId is not { } tenantId || allowed.ContainsKey(tenantId));
        var workspaces = (await platform.Workspaces(user, filter.OrganizationId))
            .Where(workspace => allowed.ContainsKey(workspace.Tenant.Id))
            .Select(workspace => (workspace.Tenant, Scopes: workspace.Scopes
                .Where(allowed[workspace.Tenant.Id].ContainsKey).ToList()))
            .ToList();

        // Every tenant returns at most its first page*pageSize rows; the merged order decides the page.
        var window = filter.Page * filter.PageSize;
        var rows = new List<(Tenant Tenant, Row Row)>();
        var now = DateTimeOffset.UtcNow;
        var total = 0;

        foreach (var (tenant, scopes) in workspaces)
        {
            await using var tenantDb = factory.Open(tenant);
            var alerts = Filtered(Visible(tenantDb.Alerts.AsNoTracking(), user.Id, scopes, allowed[tenant.Id]), filter);

            total += await alerts.CountAsync();

            var ordered = filter.Sort switch
            {
                WorkQueueSort.Newest => alerts.OrderByDescending(alert => alert.CreatedAt).ThenByDescending(alert => alert.Id),
                WorkQueueSort.Priority => alerts
                    .OrderByDescending(PriorityRank)
                    .ThenBy(alert => alert.CreatedAt)
                    .ThenBy(alert => alert.Id),
                _ => alerts.OrderBy(alert => alert.CreatedAt).ThenBy(alert => alert.Id)
            };

            rows.AddRange((await Project(ordered.Take(window)).ToListAsync()).Select(row => (tenant, row)));
        }

        var page = Order(rows, filter.Sort)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(entry => ToItem(entry.Row, entry.Tenant, ViewForRow(entry.Row, user.Id, allowed[entry.Tenant.Id][entry.Row.ScopeId]),
                Indicator(entry.Row, entry.Tenant, now)))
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
        var allowed = await AllowedScopes(db, user);
        if (!allowed.TryGetValue(organizationId, out var views))
        {
            throw new SocException(404, "Melding niet gevonden.");
        }

        var (tenant, scopes) = (await platform.Workspaces(user))
            .FirstOrDefault(candidate => candidate.Tenant.Id == organizationId);
        if (tenant is null)
        {
            throw new SocException(404, "Melding niet gevonden.");
        }

        await using var tenantDb = factory.Open(tenant);
        var alerts = Visible(tenantDb.Alerts.AsNoTracking(), user.Id,
                scopes.Where(views.ContainsKey), views)
            .Where(alert => alert.Id == alertId);

        var row = await Project(alerts).SingleOrDefaultAsync()
            ?? throw new SocException(404, "Melding niet gevonden.");

        var view = ViewForRow(row, user.Id, views[row.ScopeId]);
        var indicator = Indicator(row, tenant, DateTimeOffset.UtcNow);
        var item = (await WithOwnerNames([ToItem(row, tenant, view, indicator)])).Single();
        var ticket = await TicketDetail(tenantDb, row, view == WorkQueueView.AssignedTickets);
        if (view == WorkQueueView.AssignedTickets)
        {
            await AuditDetail(user, tenant, tenantDb, item, alertId);
            return new WorkQueueDetail { Item = item, Ticket = ticket, Sla = indicator, Restricted = true };
        }

        // US-05: at most one character past the limit is read, so truncation is detectable without loading it all.
        var extra = await alerts
            .Select(alert => new
            {
                alert.Description,
                alert.Triage,
                alert.OccurredAt,
                alert.FirstHandledAt,
                Original = alert.RawPayload.Substring(0, AlertDetailLimits.MaxOriginalLength + 1),
                alert.NormalizedPayload
            })
            .SingleAsync();
        var alertHistory = await alerts
            .SelectMany(alert => alert.History)
            .Select(entry => new WorkQueueHistoryEvent(entry.At, entry.Actor, entry.Text, "Alert"))
            .ToListAsync();

        var ticketHistory = ticket is null
            ? []
            : await tenantDb.CaseEvents.AsNoTracking()
                .Where(entry => entry.CaseId == ticket.Id)
                .Select(entry => new WorkQueueHistoryEvent(entry.At, entry.Actor, entry.Text, "Ticket"))
                .ToListAsync();

        var original = NullIfBlank(extra.Original);
        var truncated = original is not null && original.Length > AlertDetailLimits.MaxOriginalLength;
        var ocsf = OcsfFields.Extract(extra.NormalizedPayload);

        await AuditDetail(user, tenant, tenantDb, item, alertId);

        return new WorkQueueDetail
        {
            Item = item,
            Sla = indicator,
            Description = NullIfBlank(extra.Description),
            Classification = NullIfBlank(extra.Triage),
            OccurredAt = extra.OccurredAt,
            FirstHandledAt = extra.FirstHandledAt,
            History = alertHistory.Concat(ticketHistory)
                .OrderBy(entry => entry.At)
                .ThenBy(entry => entry.Origin, StringComparer.Ordinal)
                .ToList(),
            Original = truncated ? original![..AlertDetailLimits.MaxOriginalLength] : original,
            OriginalTruncated = truncated,
            OcsfFields = ocsf,
            SourceIp = ocsf?.FirstOrDefault(field => field.Path == OcsfFields.SourceIpPath)?.Value,
            Ticket = ticket
        };
    }

    // The ticket's own values; the work queue item keeps showing the leading (effective) values.
    private async Task AuditDetail(AppUser user, Tenant tenant, TenantDbContext tenantDb, WorkQueueItem item, Guid alertId)
    {
        LogTenant(tenantDb, item.ScopeId, user.Id.ToString(), DetailAuditAction, alertId.ToString());
        await tenantDb.SaveChangesAsync();
        await platform.Log(user, DetailAuditAction, tenant.Id, alertId.ToString());
    }

    private async Task<WorkQueueTicketDetail?> TicketDetail(TenantDbContext tenantDb, Row row, bool restricted)
    {
        if (row.TicketId is not { } ticketId)
        {
            return null;
        }

        var ticket = await tenantDb.Cases.AsNoTracking()
            .Where(candidate => candidate.Id == ticketId)
            .Select(candidate => new
            {
                candidate.Id,
                candidate.Number,
                Title = restricted ? null : candidate.Title,
                candidate.Status,
                candidate.Priority,
                candidate.OwnerId,
                candidate.Deadline
            })
            .SingleAsync();

        var ownerName = ticket.OwnerId is { } ownerId
            ? await db.Users.Where(user => user.Id == ownerId).Select(user => user.Name).SingleOrDefaultAsync()
            : null;

        return new WorkQueueTicketDetail
        {
            Id = ticket.Id,
            Number = ticket.Number,
            Title = NullIfBlank(ticket.Title),
            Status = ticket.Status.ToString(),
            Priority = ticket.Priority?.ToString(),
            OwnerId = ticket.OwnerId,
            OwnerName = ownerName,
            Deadline = ticket.Deadline,
            InvestigationStatus = restricted ? null : row.InvestigationStatus?.ToString()
        };
    }

    internal static IQueryable<Alert> Visible(
        IQueryable<Alert> alerts,
        Guid userId,
        IEnumerable<Guid> scopes,
        Dictionary<Guid, WorkQueueView> views)
    {
        var fullScopes = scopes.Where(scope => views[scope].HasFlag(WorkQueueView.Scope)).ToArray();
        var ownScopes = scopes.Where(scope => views[scope].HasFlag(WorkQueueView.Own)).ToArray();

        var ticketScopes = scopes.Where(scope => views[scope].HasFlag(WorkQueueView.AssignedTickets)).ToArray();

        // Same rule as Responsible(): only the current leading responsible sees the work.
        return alerts.Where(alert => fullScopes.Contains(alert.ScopeId) ||
            ticketScopes.Contains(alert.ScopeId) && alert.Case != null && alert.Case.OwnerId == userId ||
            ownScopes.Contains(alert.ScopeId) && (
                (alert.CaseId == null && alert.OwnerId == userId) ||
                (alert.Case != null && alert.Case.Investigation != null && alert.Case.Investigation.OwnerId != null &&
                    alert.Case.Investigation.OwnerId == userId) ||
                (alert.Case != null && (alert.Case.Investigation == null || alert.Case.Investigation.OwnerId == null) &&
                    alert.Case.OwnerId == userId)));
    }

    private static IQueryable<Alert> Filtered(IQueryable<Alert> alerts, WorkQueueFilter filter)
    {
        // Open work follows the leading entity: a linked ticket stays open until it is resolved or closed.
        alerts = filter.Status is { } status
            ? alerts.Where(alert => alert.Status == status)
            : alerts.Where(alert =>
                (alert.Case == null && !ClosedAlertStatuses.Contains(alert.Status)) ||
                (alert.Case != null && !ClosedTicketStatuses.Contains(alert.Case.Status)));

        if (filter.Priority is { } priority)
        {
            alerts = alerts.Where(alert =>
                (alert.Case != null && alert.Case.Priority != null ? alert.Case.Priority : alert.Priority) == priority);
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
        Guid? InvestigationOwnerId,
        DateTimeOffset? FirstHandledAt,
        DateTimeOffset? TicketCreatedAt,
        DateTimeOffset? TicketCompletedAt,
        DateTimeOffset? TicketDeadline,
        string? SlaHistory);

    private static IQueryable<Row> Project(IQueryable<Alert> alerts) => alerts.Select(alert => new Row(
        alert.Id,
        alert.Number,
        alert.ScopeId,
        alert.Title,
        alert.Source,
        alert.Status,
        alert.Case != null && alert.Case.Priority != null ? alert.Case.Priority : alert.Priority,
        alert.CreatedAt,
        alert.Case != null && alert.Case.Deadline != null ? alert.Case.Deadline : alert.Deadline,
        alert.OwnerId,
        alert.CaseId,
        alert.Case != null ? alert.Case.Number : null,
        alert.Case != null ? (TicketStatus?)alert.Case.Status : null,
        alert.Case != null ? alert.Case.OwnerId : null,
        alert.Case != null && alert.Case.Investigation != null ? (InvestigationStatus?)alert.Case.Investigation.Status : null,
        alert.Case != null && alert.Case.Investigation != null ? alert.Case.Investigation.OwnerId : null,
        alert.FirstHandledAt,
        alert.Case == null ? null : (DateTimeOffset?)alert.Case.CreatedAt,
        alert.Case == null ? null : alert.Case.Investigation == null
            ? alert.Case.ClosedAt : alert.Case.Investigation.CompletedAt ?? alert.Case.ClosedAt,
        alert.Case == null ? null : alert.Case.Deadline,
        alert.Case == null || alert.Case.Investigation == null ? null : alert.Case.Investigation.HistoricalSlaResultJson));

    private SlaIndicatorDto? Indicator(Row row, Tenant tenant, DateTimeOffset now)
    {
        var response = WorkflowSla.Response(policies, tenant, new SlaMilestones(row.CreatedAt, row.FirstHandledAt), now);
        var resolution = WorkflowSla.Resolution(policies, tenant, new SlaMilestones(row.TicketCreatedAt, row.TicketCompletedAt),
            row.TicketDeadline, row.SlaHistory, now)?.Resolution;
        return WorkflowSla.Indicator(response, resolution);
    }

    // A ticket owner with an analyst role only gets full detail when leading that work.
    private static WorkQueueView ViewForRow(Row row, Guid userId, WorkQueueView views)
    {
        if (views.HasFlag(WorkQueueView.Scope))
        {
            return WorkQueueView.Scope;
        }
        var (ownerId, _) = Responsible(row.AlertOwnerId, row.TicketId, row.TicketOwnerId, row.InvestigationOwnerId);
        return views.HasFlag(WorkQueueView.Own) && ownerId == userId
            ? WorkQueueView.Own
            : WorkQueueView.AssignedTickets;
    }

    private static WorkQueueItem ToItem(Row row, Tenant tenant, WorkQueueView view, SlaIndicatorDto? indicator)
    {
        var restricted = view == WorkQueueView.AssignedTickets;
        var (ownerId, responsibleFor) = Responsible(
            row.AlertOwnerId, row.TicketId, row.TicketOwnerId, restricted ? null : row.InvestigationOwnerId);
        var measurement = row.TicketId.HasValue ? indicator?.Resolution : indicator?.Response;

        return new WorkQueueItem
        {
            Id = row.Id,
            Number = row.Number,
            OrganizationId = tenant.Id,
            OrganizationName = tenant.Name,
            ScopeId = row.ScopeId,
            Title = restricted ? null : NullIfBlank(row.Title),
            Source = restricted ? null : NullIfBlank(row.Source),
            Status = row.Status.ToString(),
            Priority = row.Priority?.ToString(),
            OwnerId = ownerId,
            ResponsibleFor = responsibleFor,
            ReceivedAt = row.CreatedAt,
            Deadline = measurement?.Deadline ?? row.Deadline,
            SlaStatus = measurement?.Deadline is not null ? measurement.Status.ToString() : null,
            TicketId = row.TicketId,
            TicketNumber = row.TicketNumber,
            TicketStatus = row.TicketStatus?.ToString(),
            TicketOwnerId = row.TicketOwnerId,
            InvestigationStatus = row.InvestigationStatus?.ToString()
        };
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    // Priority is stored as text, so SQL ranks it explicitly; no priority ranks lowest.
    private static readonly System.Linq.Expressions.Expression<Func<Alert, int>> PriorityRank = alert =>
        (alert.Case != null && alert.Case.Priority != null ? alert.Case.Priority : alert.Priority) == PriorityLevel.Immediate ? 5
        : (alert.Case != null && alert.Case.Priority != null ? alert.Case.Priority : alert.Priority) == PriorityLevel.Urgent ? 4
        : (alert.Case != null && alert.Case.Priority != null ? alert.Case.Priority : alert.Priority) == PriorityLevel.High ? 3
        : (alert.Case != null && alert.Case.Priority != null ? alert.Case.Priority : alert.Priority) == PriorityLevel.Moderate ? 2
        : (alert.Case != null && alert.Case.Priority != null ? alert.Case.Priority : alert.Priority) == PriorityLevel.Low ? 1
        : 0;

    // Same order as SQL Server, including its uniqueidentifier ordering for ties.
    private static IEnumerable<(Tenant Tenant, Row Row)> Order(
        IEnumerable<(Tenant Tenant, Row Row)> rows, WorkQueueSort sort) => sort switch
        {
            WorkQueueSort.Newest => rows.OrderByDescending(entry => entry.Row.CreatedAt)
                .ThenByDescending(entry => new SqlGuid(entry.Row.Id)),
            WorkQueueSort.Priority => rows.OrderByDescending(entry => (int?)entry.Row.Priority ?? 0)
                .ThenBy(entry => entry.Row.CreatedAt).ThenBy(entry => new SqlGuid(entry.Row.Id)),
            _ => rows.OrderBy(entry => entry.Row.CreatedAt).ThenBy(entry => new SqlGuid(entry.Row.Id))
        };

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

        if (workspaces.Count == 0)
        {
            await platform.Log(user, AuditAction, target: AuditTarget(filter, 0));
            return;
        }

        foreach (var (tenant, _) in workspaces)
        {
            var results = items.Count(item => item.OrganizationId == tenant.Id);
            await platform.Log(user, AuditAction, tenant.Id, AuditTarget(filter, results));
        }
    }

    private static string AuditTarget(WorkQueueFilter filter, int count) =>
        $"status={filter.Status?.ToString() ?? "open"};priority={filter.Priority?.ToString() ?? "*"};" +
        $"sort={filter.Sort.ToString().ToLowerInvariant()};page={filter.Page};results={count}";
}
