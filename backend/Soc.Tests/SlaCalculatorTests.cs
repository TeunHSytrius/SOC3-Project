using Soc.Business.DTOs;
using Soc.Business.Services;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class SlaCalculatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly SlaBoundaryRules TestBoundaries = new(true, true, true);
    private static readonly SlaMilestones NotStarted = new(null, null);

    [Fact]
    public void UsesIndependentStartTimesAndTargetsForEachOrganization()
    {
        var response = new SlaMilestones(Start, Start.AddMinutes(25));
        var resolution = new SlaMilestones(Start.AddHours(1), null);
        var measuredAt = Start.AddHours(2);
        var otherTenant = Guid.NewGuid();

        var first = SlaCalculator.Assess(Tenant, Policy(Tenant, "v1", 30, 180), TestBoundaries, response, resolution, measuredAt);
        var second = SlaCalculator.Assess(otherTenant, Policy(otherTenant, "v1", 20, 90), TestBoundaries, response, resolution, measuredAt);

        Assert.Equal(new SlaMeasurement(Start, Start.AddMinutes(25), Start.AddMinutes(30),
            TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5), SlaMeasurementStatus.Met), first.Response);
        Assert.Equal(Start.AddHours(4), first.Resolution.Deadline);
        Assert.Equal(TimeSpan.FromHours(2), first.Resolution.Remaining);
        Assert.Equal(SlaMeasurementStatus.Breached, second.Response.Status);
        Assert.Equal(Start.AddMinutes(150), second.Resolution.Deadline);
        Assert.Equal(TimeSpan.FromMinutes(30), second.Resolution.Remaining);
    }

    [Fact]
    public void IndicatorCarriesSeparateDeadlinesAndActualMilestones()
    {
        var handledAt = Start.AddMinutes(25);
        var assessment = SlaCalculator.Assess(Tenant, Policy(Tenant, "v1", 30, 180), TestBoundaries,
            new SlaMilestones(Start, handledAt), new SlaMilestones(handledAt, null), handledAt.AddHours(1));

        var indicator = SlaIndicatorDto.FromAssessment(assessment);

        Assert.Equal(new SlaIndicatorMeasurementDto(Start, handledAt, Start.AddMinutes(30),
            300, SlaMeasurementStatus.Met), indicator.Response);
        Assert.Equal(new SlaIndicatorMeasurementDto(handledAt, null, handledAt.AddHours(3),
            7200, SlaMeasurementStatus.OnTrack), indicator.Resolution);
    }

    [Fact]
    public void AlertReactionStartsAtReceiptAndStopsAtFirstHandling()
    {
        var alert = new Alert { CreatedAt = Start, OccurredAt = Start.AddHours(-2) };
        var policy = Policy(Tenant, "v1", 30, 180);
        var atWarning = SlaCalculator.AssessAlertResponse(Tenant, policy, TestBoundaries, alert, Start.AddMinutes(25));

        Assert.Equal(Start, atWarning.StartedAt);
        Assert.Equal(Start.AddMinutes(30), atWarning.Deadline);
        Assert.Null(atWarning.CompletedAt);
        Assert.Equal(SlaMeasurementStatus.Warning, atWarning.Status);

        alert.FirstHandledAt = Start.AddMinutes(28);
        var completed = SlaCalculator.AssessAlertResponse(Tenant, policy, TestBoundaries, alert, Start.AddHours(4));

        Assert.Equal(alert.FirstHandledAt, completed.CompletedAt);
        Assert.Equal(TimeSpan.FromMinutes(28), completed.Elapsed);
        Assert.Equal(SlaMeasurementStatus.Met, completed.Status);
    }

    [Theory]
    [InlineData(-1, SlaMeasurementStatus.OnTrack)]
    [InlineData(0, SlaMeasurementStatus.Warning)]
    [InlineData(1, SlaMeasurementStatus.Warning)]
    public void WarningThresholdCanBeTestedToTheTick(int offset, SlaMeasurementStatus expected)
    {
        var atWarning = Start.AddMinutes(20);
        var assessment = Assess(atWarning.AddTicks(offset), TestBoundaries);
        Assert.Equal(expected, assessment.Response.Status);
    }

    [Theory]
    [InlineData(-1, SlaMeasurementStatus.Warning)]
    [InlineData(0, SlaMeasurementStatus.Overdue)]
    [InlineData(1, SlaMeasurementStatus.Overdue)]
    public void DeadlineCanBeTestedToTheTick(int offset, SlaMeasurementStatus expected)
    {
        var assessment = Assess(Start.AddMinutes(30).AddTicks(offset), TestBoundaries);
        Assert.Equal(expected, assessment.Response.Status);
    }

    [Fact]
    public void BoundaryRulesAndWarningWindowAreExplicitInputs()
    {
        var exclusive = new SlaBoundaryRules(false, false, false);
        var policy = Policy(Tenant, "v1", 30, 180);
        var widerWarning = policy with { Response = policy.Response with { WarningTime = TimeSpan.FromMinutes(15) } };
        var incomplete = new SlaMilestones(Start, null);
        var completed = new SlaMilestones(Start, Start.AddMinutes(30));

        Assert.Equal(SlaMeasurementStatus.OnTrack, Assess(Start.AddMinutes(20), exclusive).Response.Status);
        Assert.Equal(SlaMeasurementStatus.Warning, Assess(Start.AddMinutes(30), exclusive).Response.Status);
        Assert.Equal(SlaMeasurementStatus.Met,
            SlaCalculator.Assess(Tenant, policy, TestBoundaries, completed, NotStarted, Start.AddMinutes(30)).Response.Status);
        Assert.Equal(SlaMeasurementStatus.Breached,
            SlaCalculator.Assess(Tenant, policy, exclusive, completed, NotStarted, Start.AddMinutes(30)).Response.Status);
        Assert.Equal(SlaMeasurementStatus.Warning,
            SlaCalculator.Assess(Tenant, widerWarning, TestBoundaries, incomplete, NotStarted, Start.AddMinutes(16)).Response.Status);
        Assert.Equal(SlaMeasurementStatus.OnTrack, Assess(Start.AddMinutes(16), TestBoundaries).Response.Status);
    }

    [Fact]
    public void MissingMilestonesStayEmptyAndAStartedMeasurementKeepsRunning()
    {
        var assessment = Assess(Start.AddMinutes(15), TestBoundaries);
        Assert.Null(assessment.Response.CompletedAt);
        Assert.Equal(TimeSpan.FromMinutes(15), assessment.Response.Elapsed);
        Assert.Equal(new SlaMeasurement(null, null, null, null, null, SlaMeasurementStatus.NotStarted), assessment.Resolution);
    }

    [Fact]
    public void AssessmentRetainsOriginalPolicyVersionAndResult()
    {
        var completed = new SlaMilestones(Start, Start.AddMinutes(25));
        var original = SlaCalculator.Assess(Tenant, Policy(Tenant, "v1", 30, 180), TestBoundaries,
            completed, NotStarted, Start.AddHours(1));
        var recalculated = SlaCalculator.Assess(Tenant, Policy(Tenant, "v2", 20, 120), TestBoundaries,
            completed, NotStarted, Start.AddHours(2));

        Assert.Equal("v1", original.Policy.Version);
        Assert.Equal(Start.AddHours(1), original.AssessedAt);
        Assert.Equal(Start.AddMinutes(30), original.Response.Deadline);
        Assert.Equal(SlaMeasurementStatus.Met, original.Response.Status);
        Assert.Equal(SlaMeasurementStatus.Breached, recalculated.Response.Status);
    }

    [Fact]
    public void RejectsWrongTenantAndInvalidLifecycleTimestamps()
    {
        var policy = Policy(Tenant, "v1", 30, 180);
        Assert.Throws<ArgumentException>(() => SlaCalculator.Assess(Guid.NewGuid(), policy, TestBoundaries,
            NotStarted, NotStarted, Start));
        foreach (var invalid in new[]
        {
            new SlaMilestones(null, Start),
            new SlaMilestones(Start, Start.AddSeconds(-1)),
            new SlaMilestones(Start, Start.AddSeconds(1)),
            new SlaMilestones(Start.AddSeconds(1), null)
        })
        {
            Assert.Throws<ArgumentException>(() => SlaCalculator.Assess(Tenant, policy, TestBoundaries,
                invalid, NotStarted, Start));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(30, -1)]
    [InlineData(30, 31)]
    public void RejectsInvalidTargets(int durationMinutes, int warningMinutes)
    {
        var policy = Policy(Tenant, "v1", 30, 180) with
        {
            Response = new SlaTarget(TimeSpan.FromMinutes(durationMinutes), TimeSpan.FromMinutes(warningMinutes))
        };

        Assert.Throws<ArgumentException>(() => SlaCalculator.Assess(Tenant, policy, TestBoundaries,
            NotStarted, NotStarted, Start));
    }

    private static SlaAssessment Assess(DateTimeOffset time, SlaBoundaryRules boundaries) =>
        SlaCalculator.Assess(Tenant, Policy(Tenant, "v1", 30, 180), boundaries,
            new SlaMilestones(Start, null), NotStarted, time);

    private static SlaPolicyVersion Policy(Guid tenant, string version, int responseMinutes, int resolutionMinutes) =>
        new(tenant, version,
            new SlaTarget(TimeSpan.FromMinutes(responseMinutes), TimeSpan.FromMinutes(10)),
            new SlaTarget(TimeSpan.FromMinutes(resolutionMinutes), TimeSpan.FromMinutes(10)));
}
