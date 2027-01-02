namespace Soc.Business.DTOs;

/// <summary>US-15: the execution a System Owner records before the ticket goes to the analyst for validation.</summary>
public sealed record RecordExecutionRequest(
    string? Assessment,
    string? ActionType,
    string? Actions,
    string? Target,
    DateTimeOffset? PerformedAt,
    string? Result,
    string? EvidenceReference,
    string? TicketRowVersion);

/// <summary>US-15-AC04: a blocked or rejected solution goes back to a coordinator with a reason.</summary>
public sealed record ReturnExecutionRequest(
    string? Reason,
    string? Explanation,
    Guid CoordinatorId,
    string? TicketRowVersion);

public sealed record ExecutionCoordinator(Guid Id, string Name);

/// <summary>One stored execution record from the ticket timeline.</summary>
public sealed record ExecutionRecord
{
    public string Assessment { get; init; } = "";
    public string ActionType { get; init; } = "";
    public string Actions { get; init; } = "";
    public string Target { get; init; } = "";
    public DateTimeOffset PerformedAt { get; init; }
    public string Result { get; init; } = "";
    public string EvidenceReference { get; init; } = "";
    public Guid PerformedById { get; init; }
    public string PerformedBy { get; init; } = "";

    /// <summary>Server time of the registration; PerformedAt is the time the System Owner entered.</summary>
    public DateTimeOffset RecordedAt { get; init; }
}

/// <summary>US-15: the execution state of the ticket behind one alert and what the current user may do.</summary>
public sealed record TicketExecution
{
    public Guid AlertId { get; init; }
    public Guid TicketId { get; init; }
    public string TicketStatus { get; init; } = "";
    public IReadOnlyList<ExecutionRecord> Records { get; init; } = [];

    /// <summary>True for the assigned System Owner while the ticket is under investigation.</summary>
    public bool CanRecord { get; init; }

    /// <summary>Name of the analyst who receives the ticket for validation; only filled when CanRecord is true.</summary>
    public string? Analyst { get; init; }

    /// <summary>Coordinators in the same customer and scope; only filled when CanRecord is true.</summary>
    public IReadOnlyList<ExecutionCoordinator> Coordinators { get; init; } = [];

    public string TicketRowVersion { get; init; } = "";
}
