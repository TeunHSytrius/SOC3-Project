using Soc.Data.Entities;

namespace Soc.Business.Services;

public sealed record SlaTarget(TimeSpan Duration, TimeSpan WarningTime);

public sealed record SlaPolicyVersion(Guid TenantId, string Version, SlaTarget Response, SlaTarget Resolution);

// The policy integration supplies boundary choices explicitly.
public sealed record SlaBoundaryRules(
    bool WarnAtThreshold, bool ExpireAtDeadline, bool CompletionAtDeadlineIsOnTime);

public sealed record SlaMilestones(DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt);

public enum SlaMeasurementStatus
{
    NotStarted,
    OnTrack,
    Warning,
    Overdue,
    Met,
    Breached
}

public sealed record SlaMeasurement(
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? Deadline,
    TimeSpan? Elapsed,
    TimeSpan? Remaining,
    SlaMeasurementStatus Status,
    DateTimeOffset? PolicyDeadline = null);

public sealed record SlaAssessment(
    SlaPolicyVersion Policy,
    SlaBoundaryRules Boundaries,
    DateTimeOffset AssessedAt,
    SlaMeasurement Response,
    SlaMeasurement Resolution);

public static class SlaCalculator
{
    public static SlaAssessment Assess(
        Guid tenantId,
        SlaPolicyVersion policy,
        SlaBoundaryRules boundaries,
        SlaMilestones response,
        SlaMilestones resolution,
        DateTimeOffset assessedAt,
        DateTimeOffset? effectiveResolutionDeadline = null)
    {
        ValidatePolicy(tenantId, policy);

        return new SlaAssessment(policy, boundaries, assessedAt,
            Measure(policy.Response, boundaries, response, assessedAt),
            Measure(policy.Resolution, boundaries, resolution, assessedAt, effectiveResolutionDeadline));
    }

    public static SlaMeasurement AssessAlertResponse(
        Guid tenantId, SlaPolicyVersion policy, SlaBoundaryRules boundaries, Alert alert, DateTimeOffset assessedAt)
    {
        return AssessAlertResponse(tenantId, policy, boundaries,
            new SlaMilestones(alert.CreatedAt, alert.FirstHandledAt), assessedAt);
    }

    internal static SlaMeasurement AssessAlertResponse(
        Guid tenantId, SlaPolicyVersion policy, SlaBoundaryRules boundaries, SlaMilestones milestones, DateTimeOffset assessedAt)
    {
        ValidatePolicy(tenantId, policy);
        return Measure(policy.Response, boundaries, milestones, assessedAt);
    }

    private static void ValidatePolicy(Guid tenantId, SlaPolicyVersion policy)
    {
        if (tenantId == Guid.Empty || policy.TenantId != tenantId || string.IsNullOrWhiteSpace(policy.Version))
        {
            throw new ArgumentException("Een SLA-beleidsversie voor de opgegeven organisatie is vereist.", nameof(policy));
        }
    }

    private static SlaMeasurement Measure(
        SlaTarget target, SlaBoundaryRules boundaries, SlaMilestones milestones, DateTimeOffset assessedAt,
        DateTimeOffset? effectiveDeadline = null)
    {
        if (target.Duration <= TimeSpan.Zero || target.WarningTime < TimeSpan.Zero || target.WarningTime > target.Duration)
        {
            throw new ArgumentException("De SLA-termijn en waarschuwingstijd zijn ongeldig.", nameof(target));
        }

        if (milestones.StartedAt is not DateTimeOffset startedAt)
        {
            if (milestones.CompletedAt.HasValue)
            {
                throw new ArgumentException("Een eindmoment vereist een startmoment.", nameof(milestones));
            }

            return new SlaMeasurement(null, null, null, null, null, SlaMeasurementStatus.NotStarted);
        }

        var measuredUntil = milestones.CompletedAt ?? assessedAt;
        if (measuredUntil < startedAt || measuredUntil > assessedAt)
        {
            throw new ArgumentException("De SLA-tijdstippen vallen buiten de meetperiode.", nameof(milestones));
        }

        var policyDeadline = startedAt.ToUniversalTime().Add(target.Duration);
        var deadline = effectiveDeadline?.ToUniversalTime() ?? policyDeadline;
        if (deadline < startedAt)
        {
            throw new ArgumentException("De geldende SLA-deadline ligt voor het startmoment.", nameof(effectiveDeadline));
        }

        var remaining = deadline - measuredUntil;
        return new SlaMeasurement(startedAt, milestones.CompletedAt, deadline,
            measuredUntil - startedAt, remaining, Status(remaining, target.WarningTime, boundaries, milestones.CompletedAt.HasValue),
            deadline == policyDeadline ? null : policyDeadline);
    }

    private static SlaMeasurementStatus Status(
        TimeSpan remaining, TimeSpan warningTime, SlaBoundaryRules boundaries, bool completed)
    {
        if (completed)
        {
            return remaining > TimeSpan.Zero || (remaining == TimeSpan.Zero && boundaries.CompletionAtDeadlineIsOnTime)
                ? SlaMeasurementStatus.Met
                : SlaMeasurementStatus.Breached;
        }

        if (remaining < TimeSpan.Zero || (remaining == TimeSpan.Zero && boundaries.ExpireAtDeadline))
        {
            return SlaMeasurementStatus.Overdue;
        }

        return remaining < warningTime || (remaining == warningTime && boundaries.WarnAtThreshold)
            ? SlaMeasurementStatus.Warning
            : SlaMeasurementStatus.OnTrack;
    }
}
