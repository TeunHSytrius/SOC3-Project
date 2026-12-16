using Microsoft.Extensions.Configuration;
using Soc.Business.Services;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class SlaPolicyCatalogTests
{
    [Fact]
    public void SelectsPolicyVersionAtTheMeasurementStartForTheCorrectTenant()
    {
        var tenant = new Tenant();
        var prefix = $"Sla:Policies:{tenant.Id:D}";
        var settings = new Dictionary<string, string?>();
        AddVersion(settings, prefix + ":0", "previous", "2026-12-01T00:00:00Z", "30");
        AddVersion(settings, prefix + ":1", "current", "2026-12-10T00:00:00Z", "45");

        var catalog = new SlaPolicyCatalog(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        var boundary = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);

        Assert.Equal("previous", catalog.At(tenant, boundary.AddTicks(-1))?.Version);
        Assert.Equal(TimeSpan.FromMinutes(45), catalog.At(tenant, boundary)?.Response.Duration);
        Assert.Equal("current", catalog.At(tenant, boundary)?.Version);
        Assert.Null(catalog.At(new Tenant(), boundary));
        Assert.Null(catalog.At(tenant, boundary.AddMonths(-1)));
    }

    private static void AddVersion(Dictionary<string, string?> settings, string key, string version, string date, string response)
    {
        settings.Add(key + ":Version", version);
        settings.Add(key + ":EffectiveFrom", date);
        settings.Add(key + ":ResponseMinutes", response);
        settings.Add(key + ":ResponseWarningMinutes", "10");
        settings.Add(key + ":ResolutionMinutes", "180");
        settings.Add(key + ":ResolutionWarningMinutes", "20");
    }
}
