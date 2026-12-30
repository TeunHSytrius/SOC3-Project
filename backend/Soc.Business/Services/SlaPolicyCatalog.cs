using Microsoft.Extensions.Configuration;
using Soc.Data.Entities;

namespace Soc.Business.Services;

public sealed class SlaPolicyCatalog(IConfiguration configuration)
{
    // Temporary rules documented in SLA-CALCULATION.md pending the US-39 contract.
    internal static readonly SlaBoundaryRules Boundaries = new(true, true, true);

    public SlaPolicyVersion? At(Tenant tenant, DateTimeOffset instant)
    {
        var versions = configuration.GetSection($"Sla:Policies:{tenant.Id:D}").Get<PolicySettings[]>() ?? [];
        if (versions.Length == 0 && configuration.GetValue<bool>("Demo:Enabled"))
        {
            return new SlaPolicyVersion(tenant.Id, "demo-v1",
                Target(tenant.ResponseMinutes, Math.Min(15, tenant.ResponseMinutes)), Target(1440, 60));
        }

        if (versions.Any(item => string.IsNullOrWhiteSpace(item.Version) || item.EffectiveFrom == default) ||
            versions.Select(item => item.Version).Distinct(StringComparer.Ordinal).Count() != versions.Length ||
            versions.Select(item => item.EffectiveFrom).Distinct().Count() != versions.Length)
        {
            throw new InvalidOperationException("SLA-versies vereisen unieke namen en ingangsdatums.");
        }

        var active = versions.Where(item => item.EffectiveFrom <= instant).MaxBy(item => item.EffectiveFrom);
        return active is null ? null : new SlaPolicyVersion(tenant.Id, active.Version!,
            Target(active.ResponseMinutes, active.ResponseWarningMinutes),
            Target(active.ResolutionMinutes, active.ResolutionWarningMinutes));
    }

    private static SlaTarget Target(int minutes, int warningMinutes)
    {
        if (minutes <= 0 || warningMinutes < 0 || warningMinutes > minutes)
        {
            throw new InvalidOperationException("SLA-termijnen en waarschuwingen moeten geldig zijn.");
        }

        return new SlaTarget(TimeSpan.FromMinutes(minutes), TimeSpan.FromMinutes(warningMinutes));
    }

    private sealed class PolicySettings
    {
        public string? Version { get; set; }
        public DateTimeOffset EffectiveFrom { get; set; }
        public int ResponseMinutes { get; set; }
        public int ResponseWarningMinutes { get; set; }
        public int ResolutionMinutes { get; set; }
        public int ResolutionWarningMinutes { get; set; }
    }
}
