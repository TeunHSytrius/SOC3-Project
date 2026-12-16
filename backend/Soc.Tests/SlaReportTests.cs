using Soc.Business.Services;

namespace Soc.Tests;

public sealed class SlaReportTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SeparatesMeasurementsAndUsesHalfOpenPeriodAndOriginalPolicyVersions()
    {
        var tenant = Guid.NewGuid();
        var scope = Guid.NewGuid();
        var end = Start.AddHours(3);
        var rows = new[]
        {
            Assess(tenant, scope, "v1", Start, 10, Start.AddMinutes(10), 80),
            Assess(tenant, scope, "v2", Start.AddHours(1), 40, Start.AddHours(1).AddMinutes(45), null),
            Assess(tenant, scope, "v2", Start.AddHours(2), null, end, null),
            Assess(tenant, scope, "v2", Start.AddHours(2).AddMinutes(45), null, null, null),
            Assess(tenant, scope, "v2", end, null, null, null),
            Assess(tenant, scope, "v1", Start.AddTicks(-1), 10, null, null),
        };

        var report = Assert.Single(SlaReport.Summarize(rows, Workspaces(tenant, scope), new(Start, end)));

        Assert.Equal(new SlaReportTotals(4, 1, 1, 1, 1, 100m / 3m, 1500), report.Response);
        Assert.Equal(new SlaReportTotals(2, 1, 0, 0, 1, 100, 4800), report.Resolution);
        Assert.Collection(report.Versions,
            v1 =>
            {
                Assert.Equal("v1", v1.Version);
                Assert.Equal(100m, v1.Response.OnTimePercentage);
                Assert.Equal(100m, v1.Resolution.OnTimePercentage);
            },
            v2 =>
            {
                Assert.Equal("v2", v2.Version);
                Assert.Equal(0m, v2.Response.OnTimePercentage);
                Assert.Null(v2.Resolution.OnTimePercentage);
            });
    }

    [Fact]
    public void AggregationExcludesUnpermittedOrganizationsAndScopesAndHandlesEmptyData()
    {
        var tenant = Guid.NewGuid();
        var scope = Guid.NewGuid();
        var unrelatedScope = Guid.NewGuid();
        var unrelatedTenant = Guid.NewGuid();
        var rows = new[]
        {
            Assess(tenant, scope, "v1", Start, 10, null, null),
            Assess(tenant, unrelatedScope, "v1", Start, 29, null, null),
            Assess(unrelatedTenant, scope, "v1", Start, 29, null, null),
        };
        var workspaces = Workspaces(tenant, scope);
        var period = new SlaReportPeriod(Start, Start.AddDays(1));

        var report = Assert.Single(SlaReport.Summarize(rows, workspaces, period, tenant));
        Assert.Equal(new SlaReportTotals(1, 1, 0, 0, 0, 100, 600), report.Response);
        Assert.Equal(new SlaReportTotals(0, 0, 0, 0, 0, null, null), report.Resolution);
        Assert.Empty(SlaReport.Summarize(rows, workspaces, period, unrelatedTenant));
        Assert.Empty(Assert.Single(SlaReport.Summarize([], workspaces, period)).Versions);
        Assert.Throws<ArgumentException>(() => SlaReport.Summarize(rows, workspaces, new(Start, Start)));
    }

    private static Dictionary<Guid, IReadOnlySet<Guid>> Workspaces(Guid tenant, Guid scope) => new()
    {
        [tenant] = new HashSet<Guid> { scope }
    };

    private static ScopedSlaAssessment Assess(
        Guid tenant, Guid scope, string version, DateTimeOffset responseStart, int? responseMinutes,
        DateTimeOffset? resolutionStart, int? resolutionMinutes)
    {
        var policy = new SlaPolicyVersion(tenant, version,
            new SlaTarget(TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(10)),
            new SlaTarget(TimeSpan.FromMinutes(100), TimeSpan.FromMinutes(15)));
        var responseEnd = responseMinutes.HasValue ? responseStart.AddMinutes(responseMinutes.Value) : (DateTimeOffset?)null;
        var resolutionEnd = resolutionMinutes.HasValue ? resolutionStart?.AddMinutes(resolutionMinutes.Value) : null;
        return new ScopedSlaAssessment(scope, SlaCalculator.Assess(tenant, policy, new(true, true, true),
            new SlaMilestones(responseStart, responseEnd),
            new SlaMilestones(resolutionStart, resolutionEnd),
            Start.AddHours(3).AddMinutes(10)));
    }
}
