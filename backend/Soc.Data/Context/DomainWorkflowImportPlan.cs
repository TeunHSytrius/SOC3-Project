using ConfidentialityLevel = Soc.Data.Domain.Entities.Enums.ConfidentialityLevel;
using Microsoft.EntityFrameworkCore;

namespace Soc.Data.Context;

public sealed record DomainCustomerBinding(int CustomerId, Guid TenantId, Guid ScopeId);

public sealed record DomainWorkflowImportItem(
    int AlertId, int CustomerId, int? TicketId, int? ResearchId,
    Guid? TenantId, Guid? ScopeId, string[] Findings)
{
    public bool CanImport => Findings.Length == 0;
}

public static class DomainWorkflowImportPlan
{
    public static async Task<IReadOnlyList<DomainWorkflowImportItem>> PrepareAsync(
        SocDbContext database, IEnumerable<DomainCustomerBinding> bindings)
    {
        var byCustomer = bindings.ToLookup(binding => binding.CustomerId);
        var multiOrganizationCustomers = (await database.CustomerOrganizations.AsNoTracking()
            .GroupBy(link => link.CustomerId)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key).ToListAsync()).ToHashSet();
        var scopes = await database.Scopes.AsNoTracking().ToDictionaryAsync(scope => scope.Id);
        var tenants = await database.Tenants.AsNoTracking().ToDictionaryAsync(tenant => tenant.Id);
        var alerts = await database.Alerts.AsNoTracking()
            .Select(alert => new { alert.AlertId, alert.CustomerId, alert.ConfidentialityLevel }).OrderBy(alert => alert.AlertId).ToListAsync();
        var tickets = (await database.Tickets.AsNoTracking()
            .Select(ticket => new { ticket.TicketId, ticket.AlertId, ticket.ResearchId }).ToListAsync())
            .ToLookup(ticket => ticket.AlertId);
        var researches = await database.Researches.AsNoTracking()
            .Select(research => new { research.ResearchId, research.TicketId, research.AlertID, research.ConfidentialityLevel }).ToListAsync();
        var researchByTicket = researches.ToLookup(research => research.TicketId);
        var researchByAlert = researches.ToLookup(research => research.AlertID);

        var results = new List<DomainWorkflowImportItem>(alerts.Count);
        foreach (var alert in alerts)
        {
            var findings = new List<string>();
            var customerBindings = byCustomer[alert.CustomerId].Distinct().ToArray();
            var ticket = tickets[alert.AlertId].SingleOrDefault();
            var research = ticket is null ? null : researchByTicket[ticket.TicketId].SingleOrDefault();
            DomainCustomerBinding? target = null;

            if (multiOrganizationCustomers.Contains(alert.CustomerId))
            {
                findings.Add("MultiOrganizationCustomerRequiresRecordReview");
            }
            else if (customerBindings.Length != 1)
            {
                findings.Add(customerBindings.Length == 0 ? "MissingCustomerScope" : "AmbiguousCustomerScope");
            }
            else
            {
                var candidate = customerBindings[0];
                if (!scopes.TryGetValue(candidate.ScopeId, out var scope) || scope.TenantId != candidate.TenantId ||
                    !tenants.TryGetValue(candidate.TenantId, out var tenant) ||
                    tenant.SchemaName != $"tenant_{candidate.TenantId:N}")
                {
                    findings.Add("InvalidTenantScope");
                }
                else
                {
                    target = candidate;
                }
            }

            // The old schema permits inconsistent AlertID and TicketId references.
            if ((research is not null && research.AlertID != alert.AlertId) ||
                (ticket?.ResearchId is int researchId && researchId != research?.ResearchId) ||
                researchByAlert[alert.AlertId].Any(item => item.TicketId != ticket?.TicketId))
            {
                findings.Add("InconsistentResearchLinks");
            }

            // The operational model has no field enforcing legacy confidentiality levels.
            if (alert.ConfidentialityLevel != ConfidentialityLevel.Public ||
                (research is not null && research.ConfidentialityLevel != ConfidentialityLevel.Public))
            {
                findings.Add("ConfidentialityRequiresReview");
            }

            results.Add(new DomainWorkflowImportItem(alert.AlertId, alert.CustomerId,
                ticket?.TicketId, research?.ResearchId, target?.TenantId, target?.ScopeId, findings.ToArray()));
        }

        return results;
    }
}
