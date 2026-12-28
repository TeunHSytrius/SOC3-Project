using Microsoft.EntityFrameworkCore;
using Soc.Business.DTOs;
using Soc.Business.Services;
using Soc.Data.Context;

namespace Soc.Tests;

// US-07-T02 without a database: allowed values and required fields.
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
        var result = ClassificationRules.Validate(Valid with { Outcome = outcome });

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
}
