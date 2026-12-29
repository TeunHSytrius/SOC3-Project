namespace Soc.Data.Entities;

public sealed class PlatformRoleAssignment
{
    public Guid UserId
    {
        get; set;
    }
    public bool CanReadAudit
    {
        get; set;
    }
}
