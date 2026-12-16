using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed record SlaAgreement(string Version, double ResponseMinutes, double ResolutionMinutes);

public sealed record SlaReportCustomer(string Name, SlaAgreement? CurrentPolicy, SlaOrganizationReport Totals, int MissingPolicy);

public sealed class SlaReportingService(SocService platform, TenantDbFactory factory, SlaPolicyCatalog policies)
{
    internal static readonly SlaMeasurement NotStarted = new(null, null, null, null, null, SlaMeasurementStatus.NotStarted);

    public async Task<IReadOnlyList<SlaReportCustomer>> QueryAsync(
        AppUser user, Guid? organizationId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        Require(user.Role == SocRoles.SocTeamleider);
        var now = DateTimeOffset.UtcNow;
        Require(from < to, "De rapportageperiode is ongeldig.", 400);
        var workspaces = await platform.Workspaces(user, organizationId);
        var results = new List<SlaReportCustomer>();
        foreach (var (tenant, scopes) in workspaces.OrderBy(workspace => workspace.Tenant.Name))
        {
            await using var target = factory.Open(tenant);
            var alerts = await target.Alerts.AsNoTracking()
                .Where(alert => scopes.Contains(alert.ScopeId) && alert.CreatedAt >= from && alert.CreatedAt < to && alert.CreatedAt <= now)
                .Select(alert => new Alert { ScopeId = alert.ScopeId, CreatedAt = alert.CreatedAt, FirstHandledAt = alert.FirstHandledAt })
                .ToListAsync(cancellationToken);
            var tickets = await target.Cases.AsNoTracking()
                .Where(ticket => scopes.Contains(ticket.ScopeId) && ticket.CreatedAt >= from && ticket.CreatedAt < to && ticket.CreatedAt <= now)
                .Include(ticket => ticket.Investigation)
                .ToListAsync(cancellationToken);

            var rows = new List<ScopedSlaAssessment>(alerts.Count + tickets.Count);
            foreach (var alert in alerts)
            {
                if (policies.At(tenant, alert.CreatedAt) is { } policy)
                {
                    var measurement = SlaCalculator.AssessAlertResponse(
                        tenant.Id, policy, SlaPolicyCatalog.Boundaries, alert, now);
                    rows.Add(new ScopedSlaAssessment(alert.ScopeId,
                        new SlaAssessment(policy, SlaPolicyCatalog.Boundaries, now, measurement, NotStarted)));
                }
            }

            foreach (var ticket in tickets)
            {
                if (ticket.Investigation?.HistoricalSlaResultJson is { } history)
                {
                    var assessment = InvestigationSlaHistory.Deserialize(history);
                    Require(assessment.Policy.TenantId == tenant.Id, "De opgeslagen SLA-meting heeft een ongeldige klantbinding.", 409);
                    rows.Add(new ScopedSlaAssessment(ticket.ScopeId, assessment with { Response = NotStarted }));
                }
                else if (policies.At(tenant, ticket.CreatedAt) is { } policy)
                {
                    rows.Add(new ScopedSlaAssessment(ticket.ScopeId, TicketWorkflow.Resolution(tenant, ticket, policy, now)));
                }
            }

            var authorized = new Dictionary<Guid, IReadOnlySet<Guid>> { [tenant.Id] = scopes.ToHashSet() };
            var totals = SlaReport.Summarize(rows, authorized, new SlaReportPeriod(from, to), tenant.Id).Single();
            var policyNow = policies.At(tenant, now);
            var agreement = policyNow is null ? null : new SlaAgreement(policyNow.Version,
                policyNow.Response.Duration.TotalMinutes, policyNow.Resolution.Duration.TotalMinutes);
            results.Add(new SlaReportCustomer(tenant.Name, agreement, totals, alerts.Count + tickets.Count - rows.Count));
        }

        return results;
    }
}
