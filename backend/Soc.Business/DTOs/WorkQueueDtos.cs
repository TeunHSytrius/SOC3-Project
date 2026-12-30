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

    /// <summary>Response for an unlinked alert, resolution for a linked ticket. Null without an applicable SLA.</summary>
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
    public SlaIndicatorDto? Sla { get; init; }
    public bool Restricted { get; init; }
    public string? Description { get; init; }
    public string? Classification { get; init; }
    public DateTimeOffset? OccurredAt { get; init; }
    public DateTimeOffset? FirstHandledAt { get; init; }
    /// <summary>Alert and ticket history merged, oldest first; Origin tells which one.</summary>
    public IReadOnlyList<WorkQueueHistoryEvent> History { get; init; } = [];

    /// <summary>US-05: the payload as received, as plain text. Null when nothing was stored.</summary>
    public string? Original { get; init; }

    /// <summary>True when Original was cut at <see cref="AlertDetailLimits.MaxOriginalLength"/> characters.</summary>
    public bool OriginalTruncated { get; init; }

    /// <summary>US-05: present OCSF fields from the normalized payload. Null when not normalized (US-02).</summary>
    public IReadOnlyList<AlertDetailField>? OcsfFields { get; init; }

    /// <summary>OCSF src_endpoint.ip when present.</summary>
    public string? SourceIp { get; init; }

    /// <summary>US-05: the linked ticket, with its own values. Null when the alert is not linked.</summary>
    public WorkQueueTicketDetail? Ticket { get; init; }
}

public static class AlertDetailLimits
{
    /// <summary>64 KB of text; longer payloads are cut and flagged.</summary>
    public const int MaxOriginalLength = 64 * 1024;
}

public sealed record AlertDetailField(string Path, string Value);

public sealed record WorkQueueTicketDetail
{
    public Guid Id { get; init; }
    public string Number { get; init; } = "";
    public string? Title { get; init; }
    public string Status { get; init; } = "";
    public string? Priority { get; init; }
    public Guid? OwnerId { get; init; }
    public string? OwnerName { get; init; }
    public DateTimeOffset? Deadline { get; init; }
    public string? InvestigationStatus { get; init; }
}

/// <summary>One history line. Origin is "Alert" or "Ticket".</summary>
public sealed record WorkQueueHistoryEvent(DateTimeOffset At, string Actor, string Text, string Origin = "Alert");

public sealed record WorkQueuePage
{
    public IReadOnlyList<WorkQueueItem> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
