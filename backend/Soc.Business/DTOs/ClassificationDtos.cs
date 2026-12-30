namespace Soc.Business.DTOs;

public sealed record ClassifyAlertRequest(
    string? Outcome,
    string? Category,
    string? Severity,
    string? Impact,
    string? Findings,
    string? Reason,
    string? AlertRowVersion);

public sealed record HandoverToCoordinatorRequest(
    Guid CoordinatorId,
    string? Explanation,
    string? AlertRowVersion,
    string? TicketRowVersion);

public sealed record ClassificationCoordinator(Guid Id, string Name);

/// <summary>US-07: the classification of one alert and what the current user may do with it.</summary>
public sealed record AlertClassification
{
    public Guid AlertId { get; init; }
    public Guid? TicketId { get; init; }

    /// <summary>Alert.Triage: one of the four outcomes of FO §4.1, or null before triage.</summary>
    public string? Outcome { get; init; }

    public string? Category { get; init; }
    public string? Severity { get; init; }
    public string? Impact { get; init; }
    public string? Findings { get; init; }

    /// <summary>Reason for the outcome. For Investigate this is the investigation need US-10 uses.</summary>
    public string? Reason { get; init; }

    /// <summary>Null until all required fields were stored through US-07.</summary>
    public DateTimeOffset? ClassifiedAt { get; init; }

    public string? ClassifiedBy { get; init; }
    public bool CanClassify { get; init; }
    public bool CanHandover { get; init; }

    /// <summary>Coordinators in the same customer and scope; only filled when CanHandover is true.</summary>
    public IReadOnlyList<ClassificationCoordinator> Coordinators { get; init; } = [];

    public string AlertRowVersion { get; init; } = "";
    public string? TicketRowVersion { get; init; }
}
