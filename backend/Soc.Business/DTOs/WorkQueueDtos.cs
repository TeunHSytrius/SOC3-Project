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

    /// <summary>"newest" (default) or "oldest", on received time.</summary>
    public string? Sort { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = WorkQueueLimits.DefaultPageSize;
}

public static class WorkQueueLimits
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxPage = 500;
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
    public string? Priority { get; init; }
    public Guid? OwnerId { get; init; }
    public string? OwnerName { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
    public DateTimeOffset? Deadline { get; init; }

    /// <summary>Delivered by US-08. Null until the SLA indicator exists.</summary>
    public string? SlaStatus { get; init; }

    public Guid? TicketId { get; init; }
}

public sealed record WorkQueuePage
{
    public IReadOnlyList<WorkQueueItem> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
