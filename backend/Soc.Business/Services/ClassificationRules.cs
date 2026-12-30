using Soc.Business.DTOs;
using static Soc.Business.Services.SocService;

namespace Soc.Business.Services;

public static class TriageOutcomes
{
    public const string FalsePositive = "FalsePositive";
    public const string ExpectedActivity = "ExpectedActivity";
    public const string Investigate = "Investigate";
    public const string ConfirmedIncident = "ConfirmedIncident";

    public static IReadOnlyList<string> All { get; } =
        [FalsePositive, ExpectedActivity, Investigate, ConfirmedIncident];

    // Dutch wording for the ticket history, as in FO §4.1.
    public static string Label(string outcome) => outcome switch
    {
        FalsePositive => "false positive",
        ExpectedActivity => "verwacht gedrag",
        Investigate => "nader onderzoek",
        ConfirmedIncident => "bevestigd incident",
        _ => outcome
    };
}

public sealed record ValidClassification(
    string Outcome,
    string Category,
    string Severity,
    string Impact,
    string Findings,
    string Reason);

// US-07: allowed values and required fields; see docs/CLASSIFICATION.md §2.
// The outcomes follow FO §4.1 and TO §4.2. Category, severity and impact are a proposal to be confirmed.
public static class ClassificationRules
{
    public const int MaxFindingsLength = 4000;
    public const int MaxReasonLength = 2000;

    public static IReadOnlyList<string> Categories { get; } =
    [
        "Malware",
        "Phishing",
        "UnauthorizedAccess",
        "DataLeak",
        "NetworkAttack",
        "Vulnerability",
        "PolicyViolation",
        "Other"
    ];

    public static IReadOnlyList<string> Severities { get; } = ["Low", "Medium", "High", "Critical"];

    public static IReadOnlyList<string> Impacts { get; } = ["None", "Limited", "Significant", "Severe"];

    public static ValidClassification Validate(ClassifyAlertRequest request)
    {
        Require(TriageOutcomes.All.Contains(request.Outcome), "Kies een geldige uitkomst.", 400);
        Require(Categories.Contains(request.Category), "Kies een geldige categorie.", 400);
        Require(Severities.Contains(request.Severity), "Kies een geldige ernst.", 400);
        Require(Impacts.Contains(request.Impact), "Kies een geldige impact.", 400);

        return new ValidClassification(
            request.Outcome!,
            request.Category!,
            request.Severity!,
            request.Impact!,
            Text(request.Findings, MaxFindingsLength, "bevindingen"),
            // FO AC-04: an outcome is never stored without a reason.
            Text(request.Reason, MaxReasonLength, "toelichting"));
    }

    private static string Text(string? value, int max, string field)
    {
        var text = value?.Trim() ?? "";
        Require(text.Length > 0, $"Vul de {field} in.", 400);
        Require(text.Length <= max, $"De {field} mag maximaal {max} tekens bevatten.", 400);
        return text;
    }
}
