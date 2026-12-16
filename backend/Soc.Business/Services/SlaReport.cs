namespace Soc.Business.Services;

public sealed record ScopedSlaAssessment(Guid ScopeId, SlaAssessment Assessment);

public sealed record SlaReportPeriod(DateTimeOffset FromInclusive, DateTimeOffset ToExclusive);

public sealed record SlaReportTotals(
    int Started,
    int CompletedOnTime,
    int CompletedLate,
    int Overdue,
    int InWarning,
    decimal? OnTimePercentage,
    double? AverageCompletedSeconds);

public sealed record SlaPolicyReport(string Version, SlaReportTotals Response, SlaReportTotals Resolution);

public sealed record SlaOrganizationReport(
    Guid OrganizationId, SlaReportTotals Response, SlaReportTotals Resolution, IReadOnlyList<SlaPolicyReport> Versions);

public static class SlaReport
{
    // The caller supplies workspaces from the server-side authorization result.
    public static IReadOnlyList<SlaOrganizationReport> Summarize(
        IEnumerable<ScopedSlaAssessment> assessments,
        IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> authorizedScopes,
        SlaReportPeriod period,
        Guid? organizationId = null)
    {
        if (period.FromInclusive >= period.ToExclusive)
        {
            throw new ArgumentException("The SLA report period must have a positive duration.", nameof(period));
        }

        var visible = assessments.Where(row =>
            authorizedScopes.TryGetValue(row.Assessment.Policy.TenantId, out var scopes) && scopes.Contains(row.ScopeId))
            .ToLookup(row => row.Assessment.Policy.TenantId, row => row.Assessment);

        return authorizedScopes.Keys
            .Where(id => organizationId is null || id == organizationId)
            .Order()
            .Select(id => SummarizeOrganization(id, visible[id], period))
            .ToList();
    }

    private static SlaOrganizationReport SummarizeOrganization(
        Guid organizationId, IEnumerable<SlaAssessment> assessments, SlaReportPeriod period)
    {
        var inPeriod = assessments.Where(assessment =>
            StartsInPeriod(assessment.Response, period) || StartsInPeriod(assessment.Resolution, period)).ToList();
        var versions = inPeriod.GroupBy(assessment => assessment.Policy.Version, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new SlaPolicyReport(
                group.Key,
                Aggregate(group.Select(assessment => assessment.Response), period),
                Aggregate(group.Select(assessment => assessment.Resolution), period)))
            .ToList();

        return new SlaOrganizationReport(
            organizationId,
            Aggregate(inPeriod.Select(assessment => assessment.Response), period),
            Aggregate(inPeriod.Select(assessment => assessment.Resolution), period),
            versions);
    }

    private static bool StartsInPeriod(SlaMeasurement measurement, SlaReportPeriod period) =>
        measurement.StartedAt >= period.FromInclusive && measurement.StartedAt < period.ToExclusive;

    private static SlaReportTotals Aggregate(IEnumerable<SlaMeasurement> measurements, SlaReportPeriod period)
    {
        var rows = measurements.Where(measurement => StartsInPeriod(measurement, period)).ToList();
        var onTime = rows.Count(measurement => measurement.Status == SlaMeasurementStatus.Met);
        var late = rows.Count(measurement => measurement.Status == SlaMeasurementStatus.Breached);
        var overdue = rows.Count(measurement => measurement.Status == SlaMeasurementStatus.Overdue);
        var warning = rows.Count(measurement => measurement.Status == SlaMeasurementStatus.Warning);
        var decided = onTime + late + overdue;
        var average = rows.Where(measurement => measurement.CompletedAt.HasValue)
            .Average(measurement => measurement.Elapsed?.TotalSeconds);

        return new SlaReportTotals(rows.Count, onTime, late, overdue, warning,
            decided == 0 ? null : onTime * 100m / decided, average);
    }
}
