using Soc.Business.DTOs;
using Soc.Data.Entities;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

internal static class WorkflowSla
{
    internal static readonly SlaMeasurement NotStarted = new(null, null, null, null, null, SlaMeasurementStatus.NotStarted);

    internal static SlaMeasurement? Response(
        SlaPolicyCatalog policies, Tenant tenant, SlaMilestones milestones, DateTimeOffset now) =>
        milestones.StartedAt is { } start && policies.At(tenant, start) is { } policy
            ? SlaCalculator.AssessAlertResponse(tenant.Id, policy, SlaPolicyCatalog.Boundaries, milestones, now)
            : null;

    internal static SlaAssessment? Resolution(
        SlaPolicyCatalog policies, Tenant tenant, SlaMilestones milestones,
        DateTimeOffset? effectiveDeadline, string? history, DateTimeOffset now)
    {
        if (history is not null)
        {
            var assessment = InvestigationSlaHistory.Deserialize(history);
            Require(assessment.Policy.TenantId == tenant.Id, "De opgeslagen SLA-meting heeft een ongeldige klantbinding.", 409);
            return assessment;
        }

        return milestones.StartedAt is { } start && policies.At(tenant, start) is { } policy
            ? AssessResolution(tenant, policy, milestones, now, effectiveDeadline)
            : null;
    }

    internal static SlaAssessment AssessResolution(
        Tenant tenant, SlaPolicyVersion policy, SlaMilestones milestones,
        DateTimeOffset now, DateTimeOffset? effectiveDeadline = null) =>
        SlaCalculator.Assess(tenant.Id, policy, SlaPolicyCatalog.Boundaries, new SlaMilestones(null, null),
            milestones, now, effectiveDeadline);

    internal static SlaIndicatorDto? Indicator(SlaMeasurement? response, SlaMeasurement? resolution) =>
        response is null && resolution is null
            ? null
            : new SlaIndicatorDto(
                SlaIndicatorMeasurementDto.FromMeasurement(response ?? NotStarted),
                SlaIndicatorMeasurementDto.FromMeasurement(resolution ?? NotStarted));
}
