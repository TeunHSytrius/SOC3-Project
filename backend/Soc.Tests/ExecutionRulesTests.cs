using System.Text.Json;
using Soc.Business.DTOs;
using Soc.Business.Services;

namespace Soc.Tests;

// US-15-T02 and T04 without a database: required fields, time checks, the stored JSON and the history line.
public sealed class ExecutionRulesTests
{
    private static readonly DateTimeOffset Created = new(2027, 1, 2, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);

    private static readonly RecordExecutionRequest Valid = new(
        "  Advies is passend voor dit account.  ", "AccountBlocked", "Account geblokkeerd en sessies beeindigd.",
        "j.jansen@klant.nl", new DateTimeOffset(2027, 1, 2, 11, 30, 0, TimeSpan.FromHours(1)),
        "Aanmelden is niet meer mogelijk.", "CHG-1234", null);

    private static readonly ReturnExecutionRequest ValidReturn = new(
        ExecutionRules.Blocked, " Geen beheerrechten op het systeem. ", Guid.NewGuid(), null);

    public static TheoryData<string> ActionTypes => new(ExecutionRules.ActionTypes);

    [Theory]
    [MemberData(nameof(ActionTypes))]
    public void EveryActionType_IsAcceptedAndTextIsTrimmed(string type)
    {
        var result = ExecutionRules.Validate(Valid with
        {
            ActionType = type
        }, Created, Now);

        Assert.Equal(type, result.ActionType);
        Assert.Equal("Advies is passend voor dit account.", result.Assessment);
    }

    [Fact]
    public void PerformedAt_IsStoredInUtc()
    {
        var result = ExecutionRules.Validate(Valid, Created, Now);

        Assert.Equal(TimeSpan.Zero, result.PerformedAt.Offset);
        Assert.Equal(new DateTimeOffset(2027, 1, 2, 10, 30, 0, TimeSpan.Zero), result.PerformedAt);
    }

    public static TheoryData<RecordExecutionRequest> Incomplete => new(
        Valid with { Assessment = null },
        Valid with { Assessment = "   " },
        Valid with { ActionType = null },
        Valid with { ActionType = "Onbekend" },
        Valid with { Actions = "" },
        Valid with { Target = " " },
        Valid with { PerformedAt = null },
        Valid with { Result = null },
        Valid with { EvidenceReference = "" },
        Valid with { Actions = new string('a', ExecutionRules.MaxActionsLength + 1) },
        Valid with { Target = new string('a', ExecutionRules.MaxTargetLength + 1) });

    [Theory]
    [MemberData(nameof(Incomplete))]
    public void MissingOrInvalidField_IsRejected(RecordExecutionRequest request)
    {
        var exception = Assert.Throws<SocException>(() => ExecutionRules.Validate(request, Created, Now));
        Assert.Equal(400, exception.Status);
    }

    [Fact]
    public void PerformedAt_MustLieBetweenTicketAndNow()
    {
        Assert.Equal(400, Assert.Throws<SocException>(() => ExecutionRules.Validate(
            Valid with { PerformedAt = Created.AddMinutes(-1) }, Created, Now)).Status);
        Assert.Equal(400, Assert.Throws<SocException>(() => ExecutionRules.Validate(
            Valid with { PerformedAt = Now.AddMinutes(1) }, Created, Now)).Status);
        Assert.Equal(Created, ExecutionRules.Validate(Valid with { PerformedAt = Created }, Created, Now).PerformedAt);
        Assert.Equal(Now, ExecutionRules.Validate(Valid with { PerformedAt = Now }, Created, Now).PerformedAt);
    }

    [Fact]
    public void Return_NeedsBlockOrRejectionAndAnExplanation()
    {
        var valid = ExecutionRules.ValidateReturn(ValidReturn);
        Assert.Equal((ExecutionRules.Blocked, "Geen beheerrechten op het systeem."), (valid.Reason, valid.Explanation));
        Assert.Equal(ExecutionRules.Rejected,
            ExecutionRules.ValidateReturn(ValidReturn with { Reason = ExecutionRules.Rejected }).Reason);

        foreach (var request in new[]
        {
            ValidReturn with { Reason = null },
            ValidReturn with { Reason = "Anders" },
            ValidReturn with { Explanation = " " },
            ValidReturn with { Explanation = new string('a', ExecutionRules.MaxExplanationLength + 1) }
        })
        {
            Assert.Equal(400, Assert.Throws<SocException>(() => ExecutionRules.ValidateReturn(request)).Status);
        }
    }

    [Fact]
    public void StoredExecution_IsVersionedJsonAndReadsBack()
    {
        var performer = Guid.NewGuid();
        var valid = ExecutionRules.Validate(Valid, Created, Now);
        var text = ExecutionRules.Serialize(valid, performer);

        using var json = JsonDocument.Parse(text);
        Assert.Equal(1, json.RootElement.GetProperty("version").GetInt32());
        Assert.Equal("CHG-1234", json.RootElement.GetProperty("evidenceReference").GetString());

        var record = ExecutionRules.ReadExecution(text, "System Owner", Now);
        Assert.NotNull(record);
        Assert.Equal(
            (valid.Assessment, valid.ActionType, valid.Actions, valid.Target, valid.PerformedAt, valid.Result,
                valid.EvidenceReference, performer, "System Owner", Now),
            (record!.Assessment, record.ActionType, record.Actions, record.Target, record.PerformedAt, record.Result,
                record.EvidenceReference, record.PerformedById, record.PerformedBy, record.RecordedAt));
        Assert.Null(ExecutionRules.ReadExecution("Vrije tekst", "System Owner", Now));
    }

    [Fact]
    public void HistoryText_IsReadableDutch()
    {
        var execution = ExecutionRules.Serialize(ExecutionRules.Validate(Valid, Created, Now), Guid.NewGuid());
        Assert.Equal(
            "Uitvoering geregistreerd (account geblokkeerd) op j.jansen@klant.nl: Aanmelden is niet meer mogelijk. Bewijs: CHG-1234",
            ExecutionRules.HistoryText(ExecutionRules.ExecutionKind, execution));

        var returned = ExecutionRules.Serialize(ExecutionRules.ValidateReturn(ValidReturn), Guid.NewGuid());
        Assert.Equal("Teruggestuurd naar coordinator wegens blokkade: Geen beheerrechten op het systeem.",
            ExecutionRules.HistoryText(ExecutionRules.ReturnKind, returned));

        // Other history is shown as stored.
        Assert.Equal("Ticket toegewezen", ExecutionRules.HistoryText("Assignment", "Ticket toegewezen"));
        Assert.Equal("kapot", ExecutionRules.HistoryText(ExecutionRules.ExecutionKind, "kapot"));
    }

    [Fact]
    public void Labels_AreDutchAndUnknownValuesStayVisible()
    {
        Assert.Equal(
            ["account geblokkeerd", "inloggegevens gereset", "patch geïnstalleerd", "configuratie aangepast",
                "systeem geïsoleerd", "malware verwijderd", "overige actie"],
            ExecutionRules.ActionTypes.Select(ExecutionRules.ActionLabel));
        Assert.Equal(["blokkade", "afwijzing"], ExecutionRules.ReturnReasons.Select(ExecutionRules.ReasonLabel));
        Assert.Equal("Oud", ExecutionRules.ActionLabel("Oud"));
    }
}
