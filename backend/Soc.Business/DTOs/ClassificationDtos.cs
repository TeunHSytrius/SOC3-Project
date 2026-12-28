namespace Soc.Business.DTOs;

public sealed record ClassifyAlertRequest(
    string? Outcome,
    string? Category,
    string? Severity,
    string? Impact,
    string? Findings,
    string? Reason,
    string? AlertRowVersion);
