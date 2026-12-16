using Microsoft.EntityFrameworkCore;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class AuditSqlServerTests
{
    [SqlServerFact]
    public async Task AuditFilters_CombineActorOrganizationActionAndUtcBoundaries()
    {
        await WithDatabaseAsync(async database =>
        {
            var organization = Guid.NewGuid();
            var otherOrganization = Guid.NewGuid();
            var start = DateTimeOffset.Parse("2026-04-10T00:00:00+00:00");
            var endDayLastTick = DateTimeOffset.Parse("2026-04-11T23:59:59.9999999+00:00");
            var exclusiveEnd = DateTimeOffset.Parse("2026-04-12T00:00:00+00:00");
            var beforeStart = start.AddTicks(-1);
            var expected = Entry(10, start, "user-a", "Login", organization, "alpha");

            database.Audit.AddRange(
                Entry(1, beforeStart, "user-a", "Login", organization, "before"),
                expected,
                Entry(11, start.AddHours(1), "user-b", "Login", organization, "other-actor"),
                Entry(12, start.AddHours(2), "user-a", "Update", organization, "other-action"),
                Entry(13, endDayLastTick, "user-a", "Login", organization, "last-tick"),
                Entry(14, exclusiveEnd, "user-a", "Login", organization, "exclusive"),
                Entry(15, start.AddHours(3), "user-a", "Login", otherOrganization, "other-org"),
                Entry(16, start.AddHours(4), "SYSTEM", "Login", null, "system"),
                Entry(17, beforeStart, "boundary", "Login", organization, "before-boundary"),
                Entry(18, start, "boundary", "Login", organization, "start-boundary"),
                Entry(19, endDayLastTick, "boundary", "Login", organization, "last-boundary"),
                Entry(20, exclusiveEnd, "boundary", "Login", organization, "exclusive-boundary"));
            await database.SaveChangesAsync();

            var service = new AdministrationService(database);
            var user = Administrator();

            var actorFilter = await service.Audit(user, null, "user-a", null, null,
                null, null, null, "oldest", 1, 100);
            Assert.Equal(new[]
            {
                Guid.Parse("00000000-0000-0000-0000-000000000001"),
                Guid.Parse("00000000-0000-0000-0000-000000000010"),
                Guid.Parse("00000000-0000-0000-0000-000000000012"),
                Guid.Parse("00000000-0000-0000-0000-000000000015"),
                Guid.Parse("00000000-0000-0000-0000-000000000013"),
                Guid.Parse("00000000-0000-0000-0000-000000000014")
            }, actorFilter.Items.Select(row => row.Id));

            var organizationFilter = await service.Audit(user, null, null,
                organization.ToString(), null, null, null, null, "oldest", 1, 100);
            Assert.Equal(10, organizationFilter.Total);
            Assert.All(organizationFilter.Items, row => Assert.Equal(organization, row.OrganizationId));
            var actionFilter = await service.Audit(user, null, null, null, "Update",
                null, null, null, "oldest", 1, 100);
            AssertIds(Guid.Parse("00000000-0000-0000-0000-000000000012"), actionFilter.Items);

            var dateFilter = await service.Audit(user, null, "boundary", null, null,
                null, "2026-04-10", "2026-04-11", "oldest", 1, 100);
            Assert.Equal(2, dateFilter.Total);
            Assert.Equal(new[]
            {
                Guid.Parse("00000000-0000-0000-0000-000000000018"),
                Guid.Parse("00000000-0000-0000-0000-000000000019")
            }, dateFilter.Items.Select(row => row.Id));

            var startOnly = await service.Audit(user, null, "boundary", null, null,
                null, "2026-04-10", null, "oldest", 1, 100);
            Assert.Equal(new[]
            {
                Guid.Parse("00000000-0000-0000-0000-000000000018"),
                Guid.Parse("00000000-0000-0000-0000-000000000019"),
                Guid.Parse("00000000-0000-0000-0000-000000000020")
            }, startOnly.Items.Select(row => row.Id));

            var endOnly = await service.Audit(user, null, "boundary", null, null,
                null, null, "2026-04-11", "oldest", 1, 100);
            Assert.Equal(new[]
            {
                Guid.Parse("00000000-0000-0000-0000-000000000017"),
                Guid.Parse("00000000-0000-0000-0000-000000000018"),
                Guid.Parse("00000000-0000-0000-0000-000000000019")
            }, endOnly.Items.Select(row => row.Id));

            var combined = await service.Audit(user, "alpha", "user-a",
                organization.ToString(), "Login", "unknown", "2026-04-10", "2026-04-11",
                "newest", 1, 100);
            Assert.Equal(1, combined.Total);
            AssertIds(expected.Id, combined.Items);

            var unknownResult = await service.Audit(user, null, null, null, null,
                "unknown", null, null, "newest", 1, 100);
            Assert.Equal(12, unknownResult.Total);
            Assert.Equal(12, unknownResult.Items.Count);
            var successResult = await service.Audit(user, null, null, null, null,
                "success", null, null, "newest", 1, 100);
            Assert.Equal(0, successResult.Total);
            Assert.Empty(successResult.Items);
            var deniedResult = await service.Audit(user, null, null, null, null,
                "denied", null, null, "newest", 1, 100);
            Assert.Equal(0, deniedResult.Total);
            Assert.Empty(deniedResult.Items);

            var system = await service.Audit(user, null, "SYSTEM", null, null, null,
                null, null, "oldest", 1, 100);
            AssertIds(Guid.Parse("00000000-0000-0000-0000-000000000016"), system.Items);

            var noOrganization = await service.Audit(user, null, null, "no-customer",
                null, null, null, null, "oldest", 1, 100);
            AssertIds(Guid.Parse("00000000-0000-0000-0000-000000000016"), noOrganization.Items);

            var noMatches = await service.Audit(user, "not-present", null, null, null,
                null, null, null, "newest", 1, 100);
            Assert.Empty(noMatches.Items);
            Assert.Equal(0, noMatches.Total);
        });
    }

    [SqlServerFact]
    public async Task AuditSortAndPagination_AreStableAndReturnExactFilteredTotals()
    {
        await WithDatabaseAsync(async database =>
        {
            var tiedAt = DateTimeOffset.Parse("2026-05-01T10:00:00+00:00");
            var later = Entry(200, tiedAt.AddMinutes(1), "actor", "Page", null, "later");
            var ties = Enumerable.Range(1, 104)
                .Select(number => Entry(number, tiedAt, "actor", "Page", null, $"item-{number}"))
                .ToArray();
            database.Audit.AddRange(ties.Append(later));
            await database.SaveChangesAsync();

            var service = new AdministrationService(database);
            var user = Administrator();

            var newest = await service.Audit(user, null, null, null, "Page", null,
                null, null, "newest", 1, 100);
            Assert.Equal(105, newest.Total);
            Assert.Equal(100, newest.Items.Count);
            Assert.Equal(later.Id, newest.Items[0].Id);
            Assert.Equal(Guid.Parse("00000000-0000-0000-0000-000000000104"),
                newest.Items[1].Id);
            Assert.Equal(2, newest.PageCount);

            var lastPage = await service.Audit(user, null, null, null, "Page", null,
                null, null, "newest", 2, 100);
            Assert.Equal(5, lastPage.Items.Count);
            Assert.Equal(105, lastPage.Total);
            Assert.Equal(new[]
            {
                Guid.Parse("00000000-0000-0000-0000-000000000005"),
                Guid.Parse("00000000-0000-0000-0000-000000000004"),
                Guid.Parse("00000000-0000-0000-0000-000000000003"),
                Guid.Parse("00000000-0000-0000-0000-000000000002"),
                Guid.Parse("00000000-0000-0000-0000-000000000001")
            }, lastPage.Items.Select(row => row.Id));

            var oldest = await service.Audit(user, null, null, null, "Page", null,
                null, null, "oldest", 1, 100);
            Assert.Equal(ties[0].Id, oldest.Items[0].Id);
            Assert.Equal(ties[1].Id, oldest.Items[1].Id);

            var beyondLastPage = await service.Audit(user, null, null, null, "Page", null,
                null, null, "newest", 3, 100);
            Assert.Empty(beyondLastPage.Items);
            Assert.Equal(105, beyondLastPage.Total);
            Assert.Equal(2, beyondLastPage.PageCount);

            var maxPageSize = await service.Audit(user, null, null, null, "Page", null,
                null, null, "newest", 1, 100);
            Assert.Equal(100, maxPageSize.Items.Count);
        });
    }

    [SqlServerFact]
    public async Task AuditUnknownActorAndOrganizationReturnNoRows_AndInvalidFiltersAreRejected()
    {
        await WithDatabaseAsync(async database =>
        {
            database.Audit.Add(Entry(1, DateTimeOffset.UtcNow, "known", "Read", null, "object"));
            await database.SaveChangesAsync();

            var service = new AdministrationService(database);
            var user = Administrator();

            var unknownActor = await service.Audit(user, null, "missing-actor", null, null,
                null, null, null, "newest", 1, 15);
            Assert.Empty(unknownActor.Items);
            Assert.Equal(0, unknownActor.Total);

            var unknownOrganization = await service.Audit(user, null, null,
                Guid.NewGuid().ToString(), null, null, null, null, "newest", 1, 15);
            Assert.Empty(unknownOrganization.Items);
            Assert.Equal(0, unknownOrganization.Total);

            var invalidOrganization = await Assert.ThrowsAsync<SocException>(() =>
                service.Audit(user, null, null, "not-a-guid", null, null,
                    null, null, "newest", 1, 15));
            Assert.Equal(400, invalidOrganization.Status);

            var invalidResult = await Assert.ThrowsAsync<SocException>(() =>
                service.Audit(user, null, null, null, null, "failed",
                    null, null, "newest", 1, 15));
            Assert.Equal(400, invalidResult.Status);
        });
    }

    private static async Task WithDatabaseAsync(Func<SocDbContext, Task> test)
    {
        var connectionString = SqlServerTestDatabase.CreateConnectionString();
        var options = new DbContextOptionsBuilder<SocDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var database = new SocDbContext(options);
        try
        {
            await database.Database.EnsureCreatedAsync();
            await test(database);
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    private static PlatformAudit Entry(
        int id,
        DateTimeOffset createdAt,
        string actor,
        string action,
        Guid? organizationId,
        string? target) =>
        new()
        {
            Id = Guid.Parse($"00000000-0000-0000-0000-{id:000000000000}"),
            CreatedAt = createdAt,
            Actor = actor,
            Action = action,
            TenantId = organizationId,
            Target = target
        };

    private static AppUser Administrator() =>
        new() { Id = Guid.NewGuid(), Role = "Beheerder", IsActive = true };

    private static void AssertIds(Guid expected, IEnumerable<AdministrationService.AuditRow> rows) =>
        Assert.Equal(new[] { expected }, rows.Select(row => row.Id));
}
