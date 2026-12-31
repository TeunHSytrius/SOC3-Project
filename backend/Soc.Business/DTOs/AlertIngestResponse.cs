namespace Soc.Business.DTOs;

public sealed record AlertIngestResponse(
    Guid AlertId,
    DateTimeOffset ReceivedAt
    );
