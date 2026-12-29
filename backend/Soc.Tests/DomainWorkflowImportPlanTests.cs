using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;
using Domain = Soc.Data.Domain.Entities;

namespace Soc.Tests;

public class DomainWorkflowImportPlanTests
{
    [SqlServerFact]
    public Task ImportsOnlyConfirmedRecordsAndKeepsSourceAndOwnerReferences() =>
        VerifyImportAsync(useSharedTables: false);

    [SqlServerFact]
    public Task ReusesImportReceiptsInSharedStorageWithoutLegacySchemas() =>
        VerifyImportAsync(useSharedTables: true);

    private static async Task VerifyImportAsync(bool useSharedTables)
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var database = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await database.Database.MigrateAsync();
            var first = new Tenant { Name = "First client" };
            first.SchemaName = $"tenant_{first.Id:N}";
            var second = new Tenant { Name = "Second client" };
            second.SchemaName = $"tenant_{second.Id:N}";
            var scope = new Scope { TenantId = first.Id };
            var otherScope = new Scope { TenantId = second.Id };
            var confirmed = NewAlert("confirmed");
            var missing = NewAlert("missing");
            var ambiguous = NewAlert("ambiguous");
            var crossTenant = NewAlert("cross-tenant");
            var multiOrganization = NewAlert("multi-org");
            database.CustomerOrganizations.AddRange(
                new Domain.CustomerOrganization { Customer = multiOrganization.Customer, Organization = new Domain.Organization { Name = "Org A" } },
                new Domain.CustomerOrganization { Customer = multiOrganization.Customer, Organization = new Domain.Organization { Name = "Org B" } });
            var confidential = NewAlert("confidential");
            confidential.ConfidentialityLevel = Domain.Enums.ConfidentialityLevel.Confidential;
            var employee = new Domain.Employee { Name = "Legacy employee", Email = "employee@example.test", Adress = "Test" };
            confirmed.Employee = employee;
            var deadline = DateTimeOffset.UtcNow.AddDays(1);
            var ticket = new Domain.Ticket { Alert = confirmed, Description = "Source ticket", Deadline = deadline };
            var research = new Domain.Research
            {
                Alert = confirmed, Ticket = ticket, Employee = employee, ResearchDescription = "Saved research"
            };
            var factory = new TenantDbFactory(connection, useSharedTables);
            if (useSharedTables)
            {
                await factory.ProvisionAsync(first);
            }

            database.AddRange(first, second, scope, otherScope, missing, ambiguous, crossTenant, confidential, multiOrganization, research);
            await database.SaveChangesAsync();

            DomainCustomerBinding[] bindings =
            [
                new(confirmed.CustomerId, first.Id, scope.Id),
                new(ambiguous.CustomerId, first.Id, scope.Id),
                new(ambiguous.CustomerId, second.Id, otherScope.Id),
                new(crossTenant.CustomerId, first.Id, otherScope.Id),
                new(confidential.CustomerId, first.Id, scope.Id),
                new(multiOrganization.CustomerId, first.Id, scope.Id)
            ];
            var plan = (await DomainWorkflowImportPlan.PrepareAsync(database, bindings)).ToDictionary(item => item.AlertId);

            var ready = plan[confirmed.AlertId];
            Assert.True(ready.CanImport);
            Assert.Equal((first.Id, scope.Id), (ready.TenantId, ready.ScopeId));
            Assert.Equal("MissingCustomerScope", Assert.Single(plan[missing.AlertId].Findings));
            Assert.Equal("AmbiguousCustomerScope", Assert.Single(plan[ambiguous.AlertId].Findings));
            Assert.Equal("InvalidTenantScope", Assert.Single(plan[crossTenant.AlertId].Findings));
            Assert.Equal("MultiOrganizationCustomerRequiresRecordReview", Assert.Single(plan[multiOrganization.AlertId].Findings));
            Assert.Equal("ConfidentialityRequiresReview", Assert.Single(plan[confidential.AlertId].Findings));
            Assert.Equal(6, await database.Alerts.CountAsync());

            Assert.Empty(await database.Database.SqlQueryRaw<string>(
                "SELECT name AS [Value] FROM sys.schemas WHERE name = {0}", first.SchemaName).ToListAsync());

            if (!useSharedTables)
            {
                await factory.ProvisionAsync(first);
            }

            var imported = await DomainWorkflowImporter.ImportAsync(database, factory, bindings);
            var migrated = Assert.Single(imported, item => item.Outcome == "ImportedWithFindings");
            Assert.Equal(confirmed.AlertId, migrated.AlertId);
            Assert.Equal(employee.EmployeeId, migrated.AlertEmployeeId);
            Assert.Equal(employee.EmployeeId, migrated.InvestigationEmployeeId);
            Assert.Contains("TicketDetailsAndNotesRetainedInSource", migrated.Findings);
            Assert.Contains("InvestigationPriorityAndEvidenceRetainedInSource", migrated.Findings);
            Assert.Equal(5, imported.Count(item => item.Outcome == "HeldForReview"));

            var secondRun = await DomainWorkflowImporter.ImportAsync(database, factory, bindings);
            var repeated = Assert.Single(secondRun, item => item.Outcome == "AlreadyImportedWithFindings");
            Assert.Equal((migrated.NewAlertId, migrated.NewTicketId, migrated.NewInvestigationId),
                (repeated.NewAlertId, repeated.NewTicketId, repeated.NewInvestigationId));
            Assert.Equal(6, await database.Alerts.CountAsync());
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS [Value] FROM [platform].[__SocDomainWorkflowImports]").SingleAsync());

            await using var target = factory.Open(first);
            Assert.Equal(1, await target.Cases.CountAsync());
            Assert.Equal(1, await target.Investigations.CountAsync());
            var importedAlert = await target.Alerts.Include(item => item.Case).ThenInclude(item => item!.Investigation).SingleAsync();
            Assert.Equal(scope.Id, importedAlert.ScopeId);
            Assert.Null(importedAlert.OwnerId);
            Assert.Null(importedAlert.Priority);
            Assert.Null(importedAlert.Deadline);
            Assert.Equal(deadline, importedAlert.Case!.Deadline);
            Assert.Equal(research.ResearchDescription, importedAlert.Case.Investigation!.Summary);
            Assert.Null(importedAlert.Case.Investigation.OwnerId);

            target.Investigations.Remove(importedAlert.Case.Investigation);
            await target.SaveChangesAsync();

            var mismatch = Assert.Single(await DomainWorkflowImporter.ImportAsync(database, factory, bindings),
                item => item.AlertId == confirmed.AlertId);
            Assert.Equal("ImportRegistrationMismatch", mismatch.Outcome);
            Assert.Contains("RegisteredInvestigationMissingOrChanged", mismatch.Findings);
            Assert.Empty(await target.Investigations.ToListAsync());
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task FailureOnSecondRecordRollsBackTargetsAndReceipts()
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var database = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await database.Database.MigrateAsync();
            var tenant = new Tenant { Name = "Rollback tenant" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var scope = new Scope { TenantId = tenant.Id };
            var first = NewAlert("first");
            var second = NewAlert("blocked");
            database.AddRange(tenant, scope, first);
            await database.SaveChangesAsync();
            database.Alerts.Add(second);
            await database.SaveChangesAsync();

            var factory = new TenantDbFactory(connection);
            await factory.ProvisionAsync(tenant);
            await DomainWorkflowImporter.ImportAsync(database, factory, []);
            await using var target = factory.Open(tenant);
            var ddl = $"ALTER TABLE [{target.Schema}].[Alerts] ADD CONSTRAINT [CK_TestImport] CHECK ([Title] <> N'blocked');";
            await target.Database.ExecuteSqlRawAsync(ddl);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
                DomainWorkflowImporter.ImportAsync(database, factory,
                [
                    new(first.CustomerId, tenant.Id, scope.Id),
                    new(second.CustomerId, tenant.Id, scope.Id)
                ]));
            Assert.Equal(547, Assert.IsType<Microsoft.Data.SqlClient.SqlException>(exception.InnerException).Number);
            Assert.Empty(await target.Alerts.ToListAsync());
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS [Value] FROM [platform].[__SocDomainWorkflowImports]").SingleAsync());
            Assert.Equal(2, await database.Alerts.CountAsync());
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    private static Domain.Alert NewAlert(string label) => new()
    {
        AlertName = label,
        AlertDescription = "Legacy fixture",
        AlertType = "Legacy fixture",
        Customer = new Domain.Customer { FirstName = "Test", LastName = label, Email = $"{label}@example.test" }
    };
}
