using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

public class TenantUpgradeTests
{
    [SqlServerFact]
    public async Task UpgradeRejectsUnexpectedWorkflowColumnAndDeadlineConstraint()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant();
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var factory = new TenantDbFactory(connection);
            await factory.ProvisionAsync(tenant);
            await using var target = factory.Open(tenant);
            var schema = $"[{target.Schema}]";
            var badColumn = $"ALTER TABLE {schema}.[Cases] ALTER COLUMN [Owner] nvarchar(200) NULL;";
            await target.Database.ExecuteSqlRawAsync(badColumn);
            var columnError = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => factory.UpgradeSchemaAsync(tenant));
            Assert.Equal(50004, columnError.Number);

            var badConstraint = $"""
                ALTER TABLE {schema}.[Cases] ALTER COLUMN [Owner] nvarchar(max) NULL;
                ALTER TABLE {schema}.[Alerts] DROP CONSTRAINT [CK_Alert_Deadline];
                ALTER TABLE {schema}.[Alerts] ADD CONSTRAINT [CK_Alert_Deadline] CHECK ([Deadline] <= [CreatedAt]);
                """;
            await target.Database.ExecuteSqlRawAsync(badConstraint);
            var constraintError = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => factory.UpgradeSchemaAsync(tenant));
            Assert.Equal(50005, constraintError.Number);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task InvalidInvestigationSchemaRollsBackEarlierSchemaChanges()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant();
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var factory = new TenantDbFactory(connection);
            await factory.ProvisionAsync(tenant);
            await using var tenantDb = factory.Open(tenant);
            var schema = $"[{tenantDb.Schema}]";
            var ddl = $"""
                ALTER TABLE {schema}.[Investigations] DROP COLUMN [Summary];
                ALTER TABLE {schema}.[Cases] DROP CONSTRAINT [CK_Case_Deadline];
                ALTER TABLE {schema}.[Cases] DROP COLUMN [Deadline];
                """;
            await tenantDb.Database.ExecuteSqlRawAsync(ddl);

            var exception = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(
                () => factory.UpgradeSchemaAsync(tenant));
            Assert.Equal(50002, exception.Number);
            Assert.Empty(await platform.Database.SqlQuery<string>(
                $"SELECT name AS [Value] FROM sys.tables WHERE object_id = OBJECT_ID({schema + ".[__SocTenantMigrations]"})")
                .ToListAsync());
            Assert.Empty(await platform.Database.SqlQuery<string>(
                $"SELECT name AS [Value] FROM sys.columns WHERE object_id = OBJECT_ID({schema + ".[Cases]"}) AND name = N'Deadline'")
                .ToListAsync());
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task UpgradeRetainsExistingRecordsAndEnablesNewWorkflow()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant { Name = "Existing customer" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var scope = new Scope { TenantId = tenant.Id, Name = "Existing scope" };
            var user = new AppUser { Id = Guid.NewGuid(), UserName = "existing-user" };
            var legacyCustomer = new Soc.Data.Domain.Entities.Customer
            {
                FirstName = "Existing",
                LastName = "Contact",
                Email = "contact@example.test"
            };
            platform.AddRange(tenant, scope, user, legacyCustomer);
            await platform.SaveChangesAsync();

            var factory = new TenantDbFactory(connection);
            await factory.ProvisionAsync(tenant);
            var ticket = new ResearchCase
            {
                ScopeId = scope.Id, OwnerId = user.Id, Owner = user.UserName, Priority = PriorityLevel.High,
                Summary = "Saved summary", Conclusion = "Saved conclusion", ClosedAt = DateTimeOffset.UtcNow
            };
            var unresolvedTicket = new ResearchCase
            {
                ScopeId = Guid.NewGuid(), OwnerId = user.Id, Owner = user.UserName, Priority = PriorityLevel.High,
                Summary = "An unresolved legacy scope"
            };
            var deadline = DateTimeOffset.UtcNow.AddDays(1);
            var alert = new Alert { ScopeId = scope.Id, Case = ticket, Priority = PriorityLevel.High, Deadline = deadline };
            var entry = new CaseEvent { ScopeId = scope.Id, CaseId = ticket.Id, Text = "Existing timeline" };
            var audit = new TenantAudit { ScopeId = scope.Id, Actor = "existing-user", Action = "Existing audit" };

            await using (var tenantDb = factory.Open(tenant))
            {
                tenantDb.AddRange(ticket, unresolvedTicket, alert, entry, audit);
                await tenantDb.SaveChangesAsync();

                // Recreate the pre-US-46B columns in this disposable database.
                var schema = $"[{tenantDb.Schema}]";
                await tenantDb.Database.ExecuteSqlRawAsync($"""
                    DROP TABLE {schema}.[Investigations];
                    ALTER TABLE {schema}.[Cases] DROP CONSTRAINT [CK_Case_Deadline];
                    ALTER TABLE {schema}.[Cases] DROP COLUMN [Deadline];
                    ALTER TABLE {schema}.[Cases] ALTER COLUMN [OwnerId] uniqueidentifier NOT NULL;
                    ALTER TABLE {schema}.[Cases] ALTER COLUMN [Owner] nvarchar(max) NOT NULL;
                    ALTER TABLE {schema}.[Cases] ALTER COLUMN [Priority] nvarchar(max) NOT NULL;
                    ALTER TABLE {schema}.[Alerts] ALTER COLUMN [Priority] nvarchar(max) NOT NULL;
                    ALTER TABLE {schema}.[Alerts] DROP CONSTRAINT [CK_Alert_Deadline];
                    ALTER TABLE {schema}.[Alerts] ALTER COLUMN [Deadline] datetimeoffset NOT NULL;
                    ALTER TABLE {schema}.[Alerts] ADD CONSTRAINT [CK_Alert_Deadline] CHECK ([Deadline] >= [CreatedAt]);
                    """);
            }

            Assert.Equal(unresolvedTicket.Id, Assert.Single(await factory.UpgradeSchemaAsync(tenant)));
            Assert.Equal(unresolvedTicket.Id, Assert.Single(await factory.UpgradeSchemaAsync(tenant)));

            platform.ChangeTracker.Clear();
            Assert.Equal(user.Id, (await platform.Users.SingleAsync()).Id);
            Assert.Equal(tenant.Id, (await platform.Scopes.SingleAsync()).TenantId);
            Assert.Equal(legacyCustomer.Email, (await platform.Customers.SingleAsync()).Email);

            await using var upgraded = factory.Open(tenant);
            var loaded = await upgraded.Cases.Include(item => item.Alerts).Include(item => item.Entries)
                .Include(item => item.Investigation).SingleAsync(item => item.Id == ticket.Id);
            Assert.Equal((ticket.Id, ticket.OwnerId, ticket.Priority, ticket.Summary, ticket.Conclusion),
                (loaded.Id, loaded.OwnerId, loaded.Priority, loaded.Summary, loaded.Conclusion));
            var retainedAlert = Assert.Single(loaded.Alerts);
            Assert.Equal((alert.Id, alert.Priority, alert.Deadline),
                (retainedAlert.Id, retainedAlert.Priority, retainedAlert.Deadline));
            Assert.Equal(entry.Text, Assert.Single(loaded.Entries).Text);
            var retainedAudit = await upgraded.Audit.SingleAsync();
            Assert.Equal((audit.Id, audit.ScopeId, audit.Actor, audit.Action, audit.Target, audit.CreatedAt),
                (retainedAudit.Id, retainedAudit.ScopeId, retainedAudit.Actor, retainedAudit.Action,
                    retainedAudit.Target, retainedAudit.CreatedAt));
            var investigation = Assert.IsType<Investigation>(loaded.Investigation);
            Assert.Equal((ticket.Summary, ticket.Conclusion, ticket.ClosedAt),
                (investigation.Summary, investigation.Conclusion, investigation.CompletedAt));
            Assert.Equal(InvestigationStatus.Completed, investigation.Status);
            Assert.Null(investigation.OwnerId);
            Assert.NotEmpty(investigation.RowVersion);

            var intake = new ResearchCase { ScopeId = scope.Id };
            upgraded.Cases.Add(intake);
            upgraded.Alerts.Add(new Alert { ScopeId = scope.Id });
            await upgraded.SaveChangesAsync();
            Assert.NotEmpty((await upgraded.Investigations.SingleAsync()).RowVersion);
            Assert.Null((await upgraded.Cases.AsNoTracking().SingleAsync(item => item.Id == intake.Id)).Deadline);

            var replacement = new AppUser { Id = Guid.NewGuid(), UserName = "new-owner" };
            platform.Add(replacement);
            platform.Assignments.Add(new RoleAssignment
            {
                UserId = replacement.Id,
                TenantId = tenant.Id,
                ScopeId = scope.Id,
                Role = replacement.Role
            });
            await platform.SaveChangesAsync();

            // Exercise a handover through the persisted owner and tenant audit fields.
            loaded.OwnerId = replacement.Id;
            var handover = new TenantAudit
            {
                ScopeId = scope.Id, Actor = user.UserName, Action = "Owner transferred", Target = loaded.Id.ToString()
            };
            upgraded.Audit.Add(handover);
            await upgraded.SaveChangesAsync();
            upgraded.ChangeTracker.Clear();
            Assert.Equal(replacement.Id, (await upgraded.Cases.SingleAsync(item => item.Id == ticket.Id)).OwnerId);
            var retainedHandover = await upgraded.Audit.SingleAsync(item => item.Id == handover.Id);
            Assert.Equal((scope.Id, handover.Actor, handover.Action, handover.Target),
                (retainedHandover.ScopeId, retainedHandover.Actor, retainedHandover.Action, retainedHandover.Target));
            var versionCount = await upgraded.Database.SqlQueryRaw<int>(
                $"SELECT COUNT(*) AS [Value] FROM [{upgraded.Schema}].[__SocTenantMigrations]").SingleAsync();
            // 001 workflow, 002 investigation details, 003 SLA history (US-08) and 004 classification (US-07).
            Assert.Equal(4, versionCount);

            await Assert.ThrowsAsync<InvalidOperationException>(() => factory.UpgradeSchemaAsync(tenant, unresolvedTicket.Id));
            platform.Scopes.Add(new Scope { Id = unresolvedTicket.ScopeId, TenantId = tenant.Id, Name = "Confirmed scope" });
            await platform.SaveChangesAsync();
            Assert.Empty(await factory.UpgradeSchemaAsync(tenant, unresolvedTicket.Id));
            var recovered = await upgraded.Investigations.AsNoTracking().SingleAsync(item => item.CaseId == unresolvedTicket.Id);
            Assert.Equal(unresolvedTicket.Summary, recovered.Summary);
            Assert.Empty(await factory.UpgradeSchemaAsync(tenant, unresolvedTicket.Id));
            Assert.Equal(recovered.Id, (await upgraded.Investigations.AsNoTracking()
                .SingleAsync(item => item.CaseId == unresolvedTicket.Id)).Id);
            Assert.Equal(investigation.Id, (await upgraded.Investigations.AsNoTracking()
                .SingleAsync(item => item.CaseId == ticket.Id)).Id);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }
}
