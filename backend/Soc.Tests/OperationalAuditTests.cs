using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Soc.Business.Security;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public sealed class OperationalAuditTests
{
    [SqlServerFact]
    public async Task IngestStoresVerifiedContextAndRollsBackWhenSuccessAuditFails()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = Open(connection);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant { Name = "Synthetic tenant" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var factory = new TenantDbFactory(connection, useSharedTables: true);
            await factory.ProvisionAsync(tenant);
            var scope = new Scope { TenantId = tenant.Id, Name = "Synthetic scope" };
            platform.AddRange(tenant, scope);
            await platform.SaveChangesAsync();
            await factory.MigrateSharedStorageAsync(platform);
            var key = ApiKeys.Generate();
            var source = new ApiSource
            {
                TenantId = tenant.Id,
                ScopeId = scope.Id,
                Name = "Synthetic source",
                Hash = ApiKeys.Hash(key),
                Prefix = key[..12]
            };
            platform.Sources.Add(source);
            await platform.SaveChangesAsync();
            var service = new AlertIngestAudit(new ApiKeyValidator(platform),
                new SocService(platform, factory, null!, new ConfigurationBuilder().Build()), factory);
            var input = new IngestAlert("SYN-1", "Synthetic", "Synthetic", "synthetic-payload-secret", "external-1");

            var start = DateTimeOffset.UtcNow;
            Assert.Null(await service.StoreAsync(ApiKeys.Generate(), input));
            Assert.Null(await service.StoreAsync(key, null));
            var id = await service.StoreAsync(key, input);
            Assert.NotNull(id);

            await using var target = factory.Open(tenant);
            Assert.Equal(id.Value, (await target.Alerts.SingleAsync()).Id);
            var unknown = await platform.Audit.AsNoTracking().SingleAsync();
            Assert.Equal(("Denied", "Alert", ""), (unknown.Result, unknown.ObjectType, unknown.Actor));
            Assert.Null(unknown.ActorType);
            Assert.Null(unknown.TenantId);
            Assert.Null(unknown.ScopeId);
            Assert.Null(unknown.Target);
            var audit = await target.Audit.AsNoTracking().OrderBy(row => row.CreatedAt).ToArrayAsync();
            Assert.Equal(new[] { "Denied", "Succeeded" }, audit.Select(row => row.Result));
            Assert.All(audit, row =>
            {
                Assert.Equal(("Source", source.Id.ToString(), scope.Id, AlertIngestAudit.Action, "Alert"),
                    (row.ActorType, row.Actor, row.ScopeId, row.Action, row.ObjectType));
                Assert.Equal(TimeSpan.Zero, row.CreatedAt.Offset);
                Assert.InRange(row.CreatedAt, start, DateTimeOffset.UtcNow);
                Assert.Null(row.Target);
            });
            Assert.Equal(id, audit[1].ObjectId);
            Assert.Null(audit[0].ObjectId);

            await platform.Database.ExecuteSqlRawAsync(
                "ALTER TABLE workflow.Audit WITH NOCHECK ADD CONSTRAINT CK_TestAuditFailure CHECK (Result <> N'Succeeded')");
            await Assert.ThrowsAsync<DbUpdateException>(() =>
                service.StoreAsync(key, input with
                {
                    ExternalEventId = "external-2"
                }));
            Assert.Equal(1, await target.Alerts.CountAsync());
            Assert.Equal(1, await target.Audit.CountAsync(row => row.Result == "Failed"));
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task SharedAuditUpgradeRetainsHistoricalRows()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = Open(connection);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant { Name = "Synthetic tenant" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var factory = new TenantDbFactory(connection, useSharedTables: true);
            await factory.ProvisionAsync(tenant);
            var scope = new Scope { TenantId = tenant.Id, Name = "Synthetic scope" };
            platform.AddRange(tenant, scope);
            await platform.SaveChangesAsync();
            await factory.MigrateSharedStorageAsync(platform);
            await platform.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE workflow.Audit DROP COLUMN ActorType, Result, ObjectType, ObjectId;
                DELETE workflow.__SocWorkflowMigrations WHERE MigrationId = N'004_OperationalAudit';
                """);
            var id = Guid.NewGuid();
            await platform.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT workflow.Audit (Id, TenantId, ScopeId, CreatedAt, Actor, Action) VALUES ({id}, {tenant.Id}, {scope.Id}, SYSDATETIMEOFFSET(), N'legacy', N'historical')");
            await factory.MigrateSharedStorageAsync(platform);
            await factory.MigrateSharedStorageAsync(platform);
            await using var target = factory.Open(tenant);
            var record = await target.Audit.SingleAsync();
            Assert.Equal((id, scope.Id, "legacy", "historical"), (record.Id, record.ScopeId, record.Actor, record.Action));
            Assert.Null(record.Result);
            Assert.Null(record.ActorType);
            Assert.Null(record.ObjectId);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task UpgradeRetainsHistoricalAuditWithoutInventingMetadata()
    {
        await using var platform = Open(SqlServerTestDatabase.CreateConnectionString());
        try
        {
            await platform.GetService<IMigrator>().MigrateAsync("20261211112215_ExplicitRoleAssignments");
            var id = Guid.NewGuid();
            await platform.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT platform.Audit (Id, CreatedAt, Actor, Action) VALUES ({id}, SYSDATETIMEOFFSET(), N'legacy', N'historical')");
            await platform.Database.MigrateAsync();
            var record = await platform.Audit.SingleAsync();
            Assert.Equal((id, "legacy", "historical"), (record.Id, record.Actor, record.Action));
            Assert.Null(record.Result);
            Assert.Null(record.ActorType);
            Assert.Null(record.ObjectId);
            record.Action = "modified";
            await Assert.ThrowsAsync<InvalidOperationException>(() => platform.SaveChangesAsync());
            platform.ChangeTracker.Clear();
            var unchanged = await platform.Audit.SingleAsync();
            Assert.Equal("historical", unchanged.Action);
            platform.Audit.Remove(unchanged);
            await Assert.ThrowsAsync<InvalidOperationException>(() => platform.SaveChangesAsync());
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    private static SocDbContext Open(string connection) =>
        new(new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);

}
