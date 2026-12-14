namespace Soc.Business.DTOs;

/// <summary>Filters for GET api/v1/workqueue. All filters are optional and combine with AND.</summary>
public sealed record WorkQueueQuery
{
    public Guid? OrganizationId { get; init; }

    /// <summary>AlertStatus name. Without a status only open alerts are returned.</summary>
    public string? Status { get; init; }

    /// <summary>PriorityLevel name.</summary>
    public string? Priority { get; init; }

    /// <summary>Inclusive lower bound on the received time.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Inclusive upper bound on the received time.</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>"oldest" (default, FIFO), "newest" or "priority" (highest first, then FIFO).</summary>
    public string? Sort { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = WorkQueueLimits.DefaultPageSize;
}

public static class WorkQueueLimits
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    /// <summary>Deepest record a page may reach (page * pageSize). See docs/WORKQUEUE.md §3.</summary>
    public const int MaxResultWindow = 10_000;
}

/// <summary>One work queue row. Missing values stay null and are never filled in.</summary>
public sealed record WorkQueueItem
{
    public Guid Id { get; init; }
    public string Number { get; init; } = "";
    public Guid OrganizationId { get; init; }
    public string OrganizationName { get; init; } = "";
    public Guid ScopeId { get; init; }
    public string? Title { get; init; }
    public string? Source { get; init; }
    public string Status { get; init; } = "";
    /// <summary>Leading priority: the ticket priority once linked and set, otherwise the alert priority.</summary>
    public string? Priority { get; init; }

    /// <summary>Current responsible: the alert owner, or once linked the investigation or ticket owner.</summary>
    public Guid? OwnerId { get; init; }
    public string? OwnerName { get; init; }

    /// <summary>"Alert", "Ticket" or "Investigation": the entity that leads responsibility.</summary>
    public string ResponsibleFor { get; init; } = "Alert";
    public DateTimeOffset ReceivedAt { get; init; }

    /// <summary>Leading deadline: the ticket deadline once linked and set, otherwise the alert deadline.</summary>
    public DateTimeOffset? Deadline { get; init; }

    /// <summary>Delivered by US-08. Null until the SLA indicator exists.</summary>
    public string? SlaStatus { get; init; }

    public Guid? TicketId { get; init; }
    public string? TicketNumber { get; init; }
    public string? TicketStatus { get; init; }
    public Guid? TicketOwnerId { get; init; }
    public string? InvestigationStatus { get; init; }
}

/// <summary>One work queue record with the details US-05A prepared for (description, triage, history).</summary>
public sealed record WorkQueueDetail
{
    public WorkQueueItem Item { get; init; } = new();
    public string? Description { get; init; }
    public string? Classification { get; init; }
    public DateTimeOffset? OccurredAt { get; init; }
    public DateTimeOffset? FirstHandledAt { get; init; }
    public IReadOnlyList<WorkQueueHistoryEvent> History { get; init; } = [];
}

public sealed record WorkQueueHistoryEvent(DateTimeOffset At, string Actor, string Text);

public sealed record WorkQueuePage
{
    public IReadOnlyList<WorkQueueItem> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
