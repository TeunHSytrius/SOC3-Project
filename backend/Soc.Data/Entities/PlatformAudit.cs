namespace Soc.Data.Entities;

public class PlatformAudit
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public string Actor { get; set; } = "";

    public string Action { get; set; } = "";

    public string? ActorType { get; set; }
    public string? Result { get; set; }
    public string? ObjectType { get; set; }
    public Guid? ObjectId { get; set; }
    public Guid? ScopeId { get; set; }

    public Guid? TenantId
    {
        get; set;
    }

    public string? Target
    {
        get; set;
    }
}
