
namespace Soc.Business.DTOs;

public sealed record RegisterTicketRequest(
    string? Title,
    string? Description,
    string? AlertRowVersion);

public sealed record HandoverTicketRequest(
    Guid AnalystId,
    string? Explanation,
    string? AlertRowVersion,
    string? TicketRowVersion);

public sealed record TicketIntakeResponse(
    Guid OrganizationId,
    Guid ScopeId,
    Guid AlertId,
    Guid TicketId,
    string TicketNumber,
    string Source,
    string Title,
    string Description,
    string AlertStatus,
    string TicketStatus,
    Guid? OwnerId,
    DateTimeOffset ReceivedAt,
    DateTimeOffset RegisteredAt,
    string AlertRowVersion,
    string TicketRowVersion);

public sealed record TicketIntakeItem(
    Guid AlertId,
    Guid ScopeId,
    string AlertNumber,
    string Title,
    string Description,
    string Source,
    string AlertStatus,
    DateTimeOffset ReceivedAt,
    Guid? TicketId,
    string? TicketNumber,
    DateTimeOffset? RegisteredAt,
    string AlertRowVersion,
    string? TicketRowVersion);

public sealed record TicketIntakePage(
    IReadOnlyList<TicketIntakeItem> Items,
    int Page,
    bool HasMore);

public sealed record IntakeAnalyst(
    Guid Id,
    string Name);
