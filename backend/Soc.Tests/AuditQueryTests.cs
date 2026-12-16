using Microsoft.EntityFrameworkCore;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class AuditQueryTests
{
    [Theory]
    [InlineData(0, 15)]
    [InlineData(-1, 15)]
    [InlineData(1, 101)]
    [InlineData(1, 0)]
    public async Task AuditRejectsInvalidPagination(int page, int pageSize)
    {
        await using var database = CreateDatabase();
        var service = new AdministrationService(database);
        var administrator = Administrator();

        await Assert.ThrowsAsync<SocException>(() =>
            service.Audit(administrator, null, null, null, null, null,
                null, null, "newest", page, pageSize));
    }

    [Fact]
    public async Task AuditRejectsInvalidDateRange()
    {
        await using var database = CreateDatabase();
        var service = new AdministrationService(database);

        await Assert.ThrowsAsync<SocException>(() =>
            service.Audit(Administrator(), null, null, null, null, null,
                "2026-02-02", "2026-02-01", "newest", 1, 15));
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("02-01-2026")]
    [InlineData("not-a-date")]
    public async Task AuditRejectsInvalidDateFormat(string date)
    {
        await using var database = CreateDatabase();
        var service = new AdministrationService(database);

        await Assert.ThrowsAsync<SocException>(() =>
            service.Audit(Administrator(), null, null, null, null, null,
                date, null, "newest", 1, 15));
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("successfully")]
    public async Task AuditRejectsInvalidResult(string result)
    {
        await using var database = CreateDatabase();
        var service = new AdministrationService(database);

        await Assert.ThrowsAsync<SocException>(() =>
            service.Audit(Administrator(), null, null, null, null, result,
                null, null, "newest", 1, 15));
    }

    [Fact]
    public async Task AuditRejectsUnrecognizedSortValue()
    {
        await using var database = CreateDatabase();
        var service = new AdministrationService(database);

        await Assert.ThrowsAsync<SocException>(() =>
            service.Audit(Administrator(), null, null, null, null, null,
                null, null, "random", 1, 15));
    }

    private static SocDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<SocDbContext>()
            .UseSqlServer("Server=(local);Database=Soc3AuditQueryTests;TrustServerCertificate=True")
            .Options;
        return new SocDbContext(options);
    }

    private static AppUser Administrator()
    {
        return new AppUser
        {
            Id = Guid.NewGuid(),
            Name = "Audit administrator",
            Email = "audit-admin@example.test",
            Role = "Beheerder",
            IsActive = true
        };
    }
}
