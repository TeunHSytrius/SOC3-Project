using System.Text.Json;
using Soc.Business.DTOs;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public sealed record ValidExecution(
    string Assessment,
    string ActionType,
    string Actions,
    string Target,
    DateTimeOffset PerformedAt,
    string Result,
    string EvidenceReference);

public sealed record ValidReturn(string Reason, string Explanation);

// US-15: required fields and the stored form of an execution; see docs/EXECUTION.md §2.
// TO 5.2 and bijlage A: actions are timeline entries (CaseEvent) with type, target, performer, time and result.
// The action types and return reasons are a proposal to be confirmed.
public static class ExecutionRules
{
    public const string ExecutionKind = "Execution";
    public const string ReturnKind = "ExecutionReturned";

    public const int MaxAssessmentLength = 2000;
    public const int MaxActionsLength = 4000;
    public const int MaxTargetLength = 500;
    public const int MaxResultLength = 2000;
    public const int MaxEvidenceLength = 1000;
    public const int MaxExplanationLength = 2000;

    public static IReadOnlyList<string> ActionTypes { get; } =
    [
        "AccountBlocked",
        "CredentialsReset",
        "PatchApplied",
        "ConfigurationChanged",
        "SystemIsolated",
        "MalwareRemoved",
        "Other"
    ];

    public const string Blocked = "Blocked";
    public const string Rejected = "Rejected";

    public static IReadOnlyList<string> ReturnReasons { get; } = [Blocked, Rejected];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Dutch wording for the ticket history.
    public static string ActionLabel(string type) => type switch
    {
        "AccountBlocked" => "account geblokkeerd",
        "CredentialsReset" => "inloggegevens gereset",
        "PatchApplied" => "patch geïnstalleerd",
        "ConfigurationChanged" => "configuratie aangepast",
        "SystemIsolated" => "systeem geïsoleerd",
        "MalwareRemoved" => "malware verwijderd",
        "Other" => "overige actie",
        _ => type
    };

    public static string ReasonLabel(string reason) => reason switch
    {
        Blocked => "blokkade",
        Rejected => "afwijzing",
        _ => reason
    };

    public static ValidExecution Validate(RecordExecutionRequest request, DateTimeOffset ticketCreatedAt, DateTimeOffset now)
    {
        Require(ActionTypes.Contains(request.ActionType), "Kies een geldig type actie.", 400);
        Require(request.PerformedAt is not null, "Vul het tijdstip van uitvoering in.", 400);
        // The action belongs to this ticket, so it cannot predate it or lie in the future.
        Require(request.PerformedAt >= ticketCreatedAt, "De uitvoering ligt voor het ontstaan van het ticket.", 400);
        Require(request.PerformedAt <= now, "Het tijdstip van uitvoering ligt in de toekomst.", 400);

        return new ValidExecution(
            Text(request.Assessment, MaxAssessmentLength, "de beoordeling"),
            request.ActionType!,
            Text(request.Actions, MaxActionsLength, "de uitgevoerde acties"),
            Text(request.Target, MaxTargetLength, "het doel"),
            request.PerformedAt!.Value.ToUniversalTime(),
            Text(request.Result, MaxResultLength, "het resultaat"),
            // US-15-AC02: the registration needs traceable evidence.
            Text(request.EvidenceReference, MaxEvidenceLength, "de bewijsreferentie"));
    }

    public static ValidReturn ValidateReturn(ReturnExecutionRequest request)
    {
        Require(ReturnReasons.Contains(request.Reason), "Kies blokkade of afwijzing.", 400);
        return new ValidReturn(request.Reason!, Text(request.Explanation, MaxExplanationLength, "de reden"));
    }

    // CaseEvent.Text of an execution: a versioned JSON object, so US-38 can read the fields back.
    public static string Serialize(ValidExecution execution, Guid performedById) =>
        JsonSerializer.Serialize(new StoredExecution(1, execution.Assessment, execution.ActionType, execution.Actions,
            execution.Target, execution.PerformedAt, execution.Result, execution.EvidenceReference, performedById), Json);

    public static string Serialize(ValidReturn value, Guid coordinatorId) =>
        JsonSerializer.Serialize(new StoredReturn(1, value.Reason, value.Explanation, coordinatorId), Json);

    public static ExecutionRecord? ReadExecution(string text, string performedBy, DateTimeOffset recordedAt)
    {
        var stored = TryRead<StoredExecution>(text);
        return stored is null ? null : new ExecutionRecord
        {
            Assessment = stored.Assessment,
            ActionType = stored.ActionType,
            Actions = stored.Actions,
            Target = stored.Target,
            PerformedAt = stored.PerformedAt,
            Result = stored.Result,
            EvidenceReference = stored.EvidenceReference,
            PerformedById = stored.PerformedById,
            PerformedBy = performedBy,
            RecordedAt = recordedAt
        };
    }

    // Readable history line; the work queue shows CaseEvent text as is.
    public static string HistoryText(string kind, string text)
    {
        if (kind == ExecutionKind && TryRead<StoredExecution>(text) is { } execution)
        {
            return $"Uitvoering geregistreerd ({ActionLabel(execution.ActionType)}) op {execution.Target}: " +
                $"{execution.Result} Bewijs: {execution.EvidenceReference}";
        }

        if (kind == ReturnKind && TryRead<StoredReturn>(text) is { } returned)
        {
            return $"Teruggestuurd naar coordinator wegens {ReasonLabel(returned.Reason)}: {returned.Explanation}";
        }

        return text;
    }

    private static T? TryRead<T>(string text) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Text(string? value, int max, string field)
    {
        var text = value?.Trim() ?? "";
        Require(text.Length > 0, $"Vul {field} in.", 400);
        Require(text.Length <= max, $"De invoer voor {field} mag maximaal {max} tekens bevatten.", 400);
        return text;
    }

    private sealed record StoredExecution(
        int Version,
        string Assessment,
        string ActionType,
        string Actions,
        string Target,
        DateTimeOffset PerformedAt,
        string Result,
        string EvidenceReference,
        Guid PerformedById);

    private sealed record StoredReturn(int Version, string Reason, string Explanation, Guid CoordinatorId);
}
