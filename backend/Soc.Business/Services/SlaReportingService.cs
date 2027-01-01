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
    public async Task<IReadOnlyList<SlaReportCustomer>> QueryAsync(
        AppUser user, Guid? organizationId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        Require(from < to, "De rapportageperiode is ongeldig.", 400);
        var workspaces = await platform.Workspaces(user, organizationId, role: SocRoles.SocTeamleider);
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
                        new SlaAssessment(policy, SlaPolicyCatalog.Boundaries, now, measurement, WorkflowSla.NotStarted)));
                }
            }

            foreach (var ticket in tickets)
            {
                var assessment = WorkflowSla.Resolution(policies, tenant,
                    new SlaMilestones(ticket.CreatedAt, ticket.Investigation?.CompletedAt ?? ticket.ClosedAt),
                    ticket.Deadline, ticket.Investigation?.HistoricalSlaResultJson, now);
                if (assessment is not null)
                {
                    rows.Add(new ScopedSlaAssessment(ticket.ScopeId, assessment with { Response = WorkflowSla.NotStarted }));
                }
            }

            var authorized = new Dictionary<Guid, IReadOnlySet<Guid>> { [tenant.Id] = scopes.ToHashSet() };
            var totals = SlaReport.Summarize(rows, authorized, new SlaReportPeriod(from, to), tenant.Id).Single();
            var policyNow = policies.At(tenant, now);
            var agreement = policyNow is null ? null : new SlaAgreement(policyNow.Version,
                policyNow.Response.Duration.TotalMinutes, policyNow.Resolution.Duration.TotalMinutes);
            results.Add(new SlaReportCustomer(tenant.Name, agreement, totals, alerts.Count + tickets.Count - rows.Count));
            foreach (var scope in scopes)
            {
                LogTenant(target, scope, user.Id.ToString(), "SLA-rapportage geraadpleegd", null, "SlaReport");
            }
            await target.SaveChangesAsync(cancellationToken);
        }

        return results;
    }
}
