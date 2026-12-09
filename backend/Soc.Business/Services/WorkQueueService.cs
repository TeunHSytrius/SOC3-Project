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

// US-04: one shared list query over the tenant schemas the user is assigned to.
public sealed class WorkQueueService(
    SocDbContext db,
    TenantDbFactory factory,
    SocService platform)
{
    internal const string AuditAction = "Werkvoorraad geraadpleegd";

    private static readonly AlertStatus[] ClosedStatuses = [AlertStatus.Dismissed, AlertStatus.Resolved];

    // Proposed mapping until the US-45 rights matrix is confirmed; see docs/WORKQUEUE.md.
    public static WorkQueueView ViewFor(string role) => role switch
    {
        SocRoles.Analist => WorkQueueView.Own,
        SocRoles.SeniorAnalist or SocRoles.SecurityCoordinator or SocRoles.SocTeamleider => WorkQueueView.Scope,
        _ => WorkQueueView.None
    };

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
        Require(query.Page is >= 1 and <= WorkQueueLimits.MaxPage, "Ongeldige pagina.", 400);
        Require(query.PageSize is >= 1 and <= WorkQueueLimits.MaxPageSize, "Ongeldige paginagrootte.", 400);

        return new WorkQueueFilter(query.OrganizationId, status, priority, query.From, query.To,
            sort == "oldest", query.Page, query.PageSize);
    }

    public async Task<WorkQueuePage> Query(AppUser user, WorkQueueQuery query)
    {
        var view = ViewFor(user.Role);
        Require(view != WorkQueueView.None);

        var filter = Validate(query);
        var workspaces = await platform.Workspaces(user, filter.OrganizationId);

        // Every tenant returns its first page*pageSize rows; the merged order then decides the page.
        var window = filter.Page * filter.PageSize;
        var rows = new List<WorkQueueItem>();
        var total = 0;

        foreach (var (tenant, scopes) in workspaces)
        {
            await using var tenantDb = factory.Open(tenant);
            var alerts = Filter(tenantDb.Alerts.AsNoTracking(), filter, view, user.Id, scopes);

            total += await alerts.CountAsync();

            var ordered = filter.Oldest
                ? alerts.OrderBy(alert => alert.CreatedAt).ThenBy(alert => alert.Id)
                : alerts.OrderByDescending(alert => alert.CreatedAt).ThenByDescending(alert => alert.Id);

            var tenantRows = await ordered
                .Take(window)
                .Select(alert => new
                {
                    alert.Id,
                    alert.Number,
                    alert.ScopeId,
                    alert.Title,
                    alert.Source,
                    alert.Status,
                    alert.Priority,
                    alert.OwnerId,
                    alert.CreatedAt,
                    alert.Deadline,
                    alert.CaseId
                })
                .ToListAsync();

            rows.AddRange(tenantRows.Select(alert => new WorkQueueItem
            {
                Id = alert.Id,
                Number = alert.Number,
                OrganizationId = tenant.Id,
                OrganizationName = tenant.Name,
                ScopeId = alert.ScopeId,
                Title = string.IsNullOrWhiteSpace(alert.Title) ? null : alert.Title,
                Source = string.IsNullOrWhiteSpace(alert.Source) ? null : alert.Source,
                Status = alert.Status.ToString(),
                Priority = alert.Priority?.ToString(),
                OwnerId = alert.OwnerId,
                ReceivedAt = alert.CreatedAt,
                Deadline = alert.Deadline,
                TicketId = alert.CaseId
            }));
        }

        var page = Order(rows, filter.Oldest)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToList();

        var items = await WithOwnerNames(page);

        await platform.Log(user, AuditAction, filter.OrganizationId, AuditTarget(filter, items.Count));

        return new WorkQueuePage
        {
            Items = items,
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = total
        };
    }

    private static IQueryable<Alert> Filter(
        IQueryable<Alert> alerts,
        WorkQueueFilter filter,
        WorkQueueView view,
        Guid userId,
        List<Guid> scopes)
    {
        alerts = alerts.Where(alert => scopes.Contains(alert.ScopeId));

        if (view == WorkQueueView.Own)
        {
            alerts = alerts.Where(alert =>
                alert.OwnerId == userId ||
                (alert.Case != null &&
                    (alert.Case.OwnerId == userId ||
                        (alert.Case.Investigation != null && alert.Case.Investigation.OwnerId == userId))));
        }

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

    private static string AuditTarget(WorkQueueFilter filter, int count) =>
        $"status={filter.Status?.ToString() ?? "open"};priority={filter.Priority?.ToString() ?? "*"};" +
        $"sort={(filter.Oldest ? "oldest" : "newest")};page={filter.Page};results={count}";
}
