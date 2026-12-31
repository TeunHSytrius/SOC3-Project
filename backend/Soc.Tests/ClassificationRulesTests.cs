using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

// US-07-T01 and T02 without a database: allowed values, required fields and who may classify when.
public sealed class ClassificationRulesTests
{
    private static readonly ClassifyAlertRequest Valid = new(
        TriageOutcomes.ConfirmedIncident, "Malware", "High", "Significant",
        "  Onbekend proces maakt verbinding met een extern adres.  ", "Bevestigd op het werkstation.", null);

    public static TheoryData<string> Outcomes => new(TriageOutcomes.All);

    [Theory]
    [MemberData(nameof(Outcomes))]
    public void EveryOutcome_IsAcceptedAndTextIsTrimmed(string outcome)
    {
        var result = ClassificationRules.Validate(Valid with
        {
            Outcome = outcome
        });

        Assert.Equal(outcome, result.Outcome);
        Assert.Equal("Onbekend proces maakt verbinding met een extern adres.", result.Findings);
    }

    [Fact]
    public void Outcomes_FollowTheFunctionalDesign() =>
        Assert.Equal(["FalsePositive", "ExpectedActivity", "Investigate", "ConfirmedIncident"], TriageOutcomes.All);

    [Fact]
    public void Outcomes_HaveDutchLabelsForTheHistory() =>
        Assert.Equal(["false positive", "verwacht gedrag", "nader onderzoek", "bevestigd incident"],
            TriageOutcomes.All.Select(TriageOutcomes.Label));

    public static TheoryData<string, ClassifyAlertRequest> Invalid => new()
    {
        { "geen uitkomst", Valid with { Outcome = null } },
        { "onbekende uitkomst", Valid with { Outcome = "Closed" } },
        { "andere hoofdletters", Valid with { Outcome = "falsepositive" } },
        { "geen categorie", Valid with { Category = "" } },
        { "onbekende categorie", Valid with { Category = "Ransom" } },
        { "geen ernst", Valid with { Severity = null } },
        { "onbekende ernst", Valid with { Severity = "4" } },
        { "geen impact", Valid with { Impact = null } },
        { "onbekende impact", Valid with { Impact = "Huge" } },
        { "geen bevindingen", Valid with { Findings = "   " } },
        { "te lange bevindingen", Valid with { Findings = new string('a', ClassificationRules.MaxFindingsLength + 1) } },
        { "geen toelichting", Valid with { Reason = null } },
        { "te lange toelichting", Valid with { Reason = new string('a', ClassificationRules.MaxReasonLength + 1) } }
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void MissingOrUnknownInput_IsRejected(string scenario, ClassifyAlertRequest request)
    {
        var exception = Assert.Throws<SocException>(() => ClassificationRules.Validate(request));
        Assert.True(exception.Status == 400, scenario);
    }

    [Theory]
    [InlineData(AlertStatus.PendingReview, true)]
    [InlineData(AlertStatus.UnderReview, true)]
    [InlineData(AlertStatus.New, false)]
    [InlineData(AlertStatus.Escalated, false)]
    [InlineData(AlertStatus.Dismissed, false)]
    [InlineData(AlertStatus.Resolved, false)]
    public void Classification_IsOnlyPossibleDuringReview(AlertStatus status, bool allowed)
    {
        var analyst = User(SocRoles.Analist);
        var alert = Assigned(analyst, status);

        Assert.Equal(allowed, ClassificationService.IsAssignedAnalysis(analyst, alert, RolePolicy.IsAnalystRole(analyst.Role)));
        if (allowed)
        {
            ClassificationService.RequireAssignedAnalysis(analyst, alert, RolePolicy.IsAnalystRole(analyst.Role));
        }
        else
        {
            Assert.Equal(409, Rejected(analyst, alert));
        }
    }

    [Fact]
    public void Classification_RequiresIntakeAndAssignment()
    {
        var analyst = User(SocRoles.Analist);

        var withoutTicket = Assigned(analyst, AlertStatus.PendingReview);
        withoutTicket.Case = null;
        Assert.Equal(409, Rejected(analyst, withoutTicket));

        var closedTicket = Assigned(analyst, AlertStatus.UnderReview);
        closedTicket.Case!.Status = TicketStatus.Closed;
        Assert.Equal(409, Rejected(analyst, closedTicket));

        // Senior analysts see the whole scope but do not classify the work of a colleague.
        var alert = Assigned(analyst, AlertStatus.PendingReview);
        Assert.Equal(403, Rejected(User(SocRoles.SeniorAnalist), alert));
        Assert.Equal(403, Rejected(User(SocRoles.Analist), alert));

        var senior = User(SocRoles.SeniorAnalist);
        Assert.True(ClassificationService.IsAssignedAnalysis(senior, Assigned(senior, AlertStatus.PendingReview), RolePolicy.IsAnalystRole(senior.Role)));
    }

    [Theory]
    [InlineData(SocRoles.TicketIntakeOfficer)]
    [InlineData(SocRoles.SecurityCoordinator)]
    [InlineData(SocRoles.SystemOwner)]
    [InlineData(SocRoles.SocTeamleider)]
    [InlineData(SocRoles.Beheerder)]
    [InlineData(SocRoles.Klant)]
    [InlineData(SocRoles.Accountmanager)]
    public void OtherRoles_CannotClassify_EvenWhenAssigned(string role)
    {
        var user = User(role);
        Assert.Equal(403, Rejected(user, Assigned(user, AlertStatus.PendingReview)));
    }

    // The upgrade script in TenantDbFactory.Classification.cs must describe the same columns as the model.
    [Theory]
    [InlineData("ClassificationCategory", "nvarchar(50)")]
    [InlineData("ClassificationSeverity", "nvarchar(50)")]
    [InlineData("ClassificationImpact", "nvarchar(50)")]
    [InlineData("ClassificationFindings", "nvarchar(4000)")]
    [InlineData("ClassificationReason", "nvarchar(2000)")]
    [InlineData("ClassifiedAt", "datetimeoffset")]
    [InlineData("ClassifiedById", "uniqueidentifier")]
    public void Model_CreatesNullableClassificationColumns(string column, string type)
    {
        using var db = new TenantDbContext(
            new DbContextOptionsBuilder<TenantDbContext>().UseSqlServer("Server=unused").Options,
            $"tenant_{Guid.NewGuid():N}");

        Assert.Contains($"[{column}] {type} NULL", db.Database.GenerateCreateScript());
    }

    private static int Rejected(AppUser user, Alert alert) =>
        Assert.Throws<SocException>(() => ClassificationService.RequireAssignedAnalysis(user, alert, RolePolicy.IsAnalystRole(user.Role))).Status;

    private static AppUser User(string role) => new() { Id = Guid.NewGuid(), Role = role, IsActive = true };

    private static Alert Assigned(AppUser user, AlertStatus status) => new()
    {
        Status = status,
        OwnerId = user.Id,
        Case = new ResearchCase { OwnerId = user.Id, Status = TicketStatus.Open }
    };
}
