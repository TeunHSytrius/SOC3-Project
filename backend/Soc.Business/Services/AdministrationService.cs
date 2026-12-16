using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;
using System.Globalization;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed class AdministrationService(SocDbContext db)
{
    private const int MaxPageSize = 100;

    public async Task<AuditPageResponse> Audit(
        AppUser user,
        string? search,
        string? actor,
        string? organization,
        string? action,
        string? result,
        string? startDate,
        string? endDate,
        string? sort,
        int page,
        int pageSize)
    {
        Admin(user);

        Require(page >= 1, "Het paginanummer moet minimaal 1 zijn.", 400);
        Require(pageSize >= 1 && pageSize <= MaxPageSize,
            $"Het aantal resultaten moet tussen 1 en {MaxPageSize} liggen.", 400);

        var start = ParseDate(startDate, "Begindatum", inclusiveEnd: false);
        var endExclusive = ParseDate(endDate, "Einddatum", inclusiveEnd: true);

        Require(start is null || endExclusive is null || start < endExclusive,
            "De einddatum mag niet vóór de begindatum liggen.", 400);

        if (!string.IsNullOrWhiteSpace(result))
        {
            var normalizedResult = result.Trim().ToLowerInvariant();
            Require(normalizedResult is "unknown" or "success" or "denied",
                "Ongeldige resultaatwaarde.", 400);
            result = normalizedResult;
        }

        Guid? organizationId = null;
        bool noOrganization = false;
        if (!string.IsNullOrWhiteSpace(organization))
        {
            if (organization.Trim().Equals("no-customer", StringComparison.OrdinalIgnoreCase))
            {
                noOrganization = true;
            }
            else
            {
                Require(Guid.TryParse(organization, out var parsedOrganization),
                    "Ongeldige organisatie.", 400);
                organizationId = parsedOrganization;
            }
        }

        Require(sort is null or "newest" or "oldest",
            "Ongeldige sorteervolgorde.", 400);

        var query = db.Audit.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(entry =>
                entry.Actor.Contains(term) ||
                entry.Action.Contains(term) ||
                (entry.Target != null && entry.Target.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(actor))
        {
            var actorFilter = actor.Trim();
            query = query.Where(entry => entry.Actor == actorFilter);
        }

        if (organizationId is not null)
        {
            query = query.Where(entry => entry.TenantId == organizationId);
        }
        if (noOrganization)
        {
            query = query.Where(entry => entry.TenantId == null);
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            var actionFilter = action.Trim();
            query = query.Where(entry => entry.Action == actionFilter);
        }

        if (start is not null)
        {
            query = query.Where(entry => entry.CreatedAt >= start.Value);
        }

        if (endExclusive is not null)
        {
            query = query.Where(entry => entry.CreatedAt < endExclusive.Value);
        }

        if (!string.IsNullOrWhiteSpace(result))
        {
            // Historical records do not have a result field. They are reported honestly
            // as unknown; success and denied cannot be inferred from the stored data.
            query = result == "unknown"
                ? query
                : query.Where(_ => false);
        }

        var total = await query.CountAsync();

        var sorted = sort == "oldest"
            ? query.OrderBy(entry => entry.CreatedAt).ThenBy(entry => entry.Id)
            : query.OrderByDescending(entry => entry.CreatedAt).ThenByDescending(entry => entry.Id);

        var records = await sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(entry => new AuditRow(
                entry.Id,
                entry.CreatedAt,
                entry.Actor,
                null,
                entry.Action,
                entry.TenantId,
                entry.Target,
                null,
                "unknown"))
            .ToListAsync();

        return new AuditPageResponse(
            records,
            page,
            pageSize,
            total,
            (int)Math.Ceiling(total / (double)pageSize));
    }

    private static DateTimeOffset? ParseDate(
        string? value,
        string fieldName,
        bool inclusiveEnd)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        Require(DateTime.TryParseExact(
                value.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date),
            $"Ongeldige {fieldName.ToLowerInvariant()}. Gebruik yyyy-MM-dd.", 400);

        var utc = new DateTimeOffset(
            DateTime.SpecifyKind(date, DateTimeKind.Utc),
            TimeSpan.Zero);

        return inclusiveEnd ? utc.AddDays(1) : utc;
    }

    public record AuditRow(Guid Id, DateTimeOffset CreatedAt, string Actor,
        string? ActorType, string Action, Guid? OrganizationId, string? Target,
        Guid? ScopeId, string? Result);

    public record AuditPageResponse(
        IReadOnlyList<AuditRow> Items,
        int Page,
        int PageSize,
        int Total,
        int PageCount);
}
