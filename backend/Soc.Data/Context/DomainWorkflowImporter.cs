using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Soc.Data.Entities;

namespace Soc.Data.Context;

public sealed record DomainWorkflowImportResult(
    int AlertId, string Outcome, Guid? NewAlertId, Guid? NewTicketId, Guid? NewInvestigationId,
    int? AlertEmployeeId, int? ResolvedByEmployeeId, int? InvestigationEmployeeId, string[] Findings);

public static class DomainWorkflowImporter
{
    public static async Task<IReadOnlyList<DomainWorkflowImportResult>> ImportAsync(
        SocDbContext database, TenantDbFactory factory, IEnumerable<DomainCustomerBinding> bindings)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await database.Database.ExecuteSqlRawAsync(
            """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = N'Soc.DomainWorkflowImport',
                @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Could not lock legacy workflow import.', 1;

            IF OBJECT_ID(N'platform.__SocDomainWorkflowImports', N'U') IS NULL
                CREATE TABLE [platform].[__SocDomainWorkflowImports] (
                    [AlertId] int NOT NULL PRIMARY KEY,
                    [TicketId] int NULL,
                    [ResearchId] int NULL,
                    [TenantId] uniqueidentifier NOT NULL,
                    [ScopeId] uniqueidentifier NOT NULL,
                    [NewAlertId] uniqueidentifier NOT NULL,
                    [NewTicketId] uniqueidentifier NULL,
                    [NewInvestigationId] uniqueidentifier NULL,
                    [AlertEmployeeId] int NULL,
                    [ResolvedByEmployeeId] int NULL,
                    [InvestigationEmployeeId] int NULL
                );
            """);

        var plan = await DomainWorkflowImportPlan.PrepareAsync(database, bindings);
        var results = new List<DomainWorkflowImportResult>(plan.Count);
        foreach (var item in plan)
        {
            var recorded = await database.Database.SqlQuery<Receipt>(
                $"""
                SELECT [TicketId], [ResearchId], [TenantId], [ScopeId], [NewAlertId], [NewTicketId], [NewInvestigationId],
                    [AlertEmployeeId], [ResolvedByEmployeeId], [InvestigationEmployeeId]
                FROM [platform].[__SocDomainWorkflowImports] WHERE [AlertId] = {item.AlertId}
                """).SingleOrDefaultAsync();
            if (recorded is not null)
            {
                var sameTarget = item.CanImport && item.TenantId == recorded.TenantId && item.ScopeId == recorded.ScopeId;
                var findings = await VerifyReceiptAsync(database, factory, transaction, recorded);
                if (!sameTarget)
                {
                    findings.Add("PreviouslyImportedToAnotherOrUnconfirmedTarget");
                }

                results.Add(recorded.Result(item.AlertId, findings.Count == 0 ? "AlreadyImported" : "ImportRegistrationMismatch",
                    findings.ToArray()));
                continue;
            }

            if (!item.CanImport)
            {
                results.Add(new(item.AlertId, "HeldForReview", null, null, null, null, null, null, item.Findings));
                continue;
            }

            var tenant = await database.Tenants.AsNoTracking().SingleAsync(value => value.Id == item.TenantId);
            await using var target = factory.Open(tenant);
            target.Database.SetDbConnection(database.Database.GetDbConnection());
            await target.Database.UseTransactionAsync(transaction.GetDbTransaction());

            var alert = await database.Alerts.AsNoTracking().SingleAsync(value => value.AlertId == item.AlertId);
            var ticket = await database.Tickets.AsNoTracking().SingleOrDefaultAsync(value => value.TicketId == item.TicketId);
            var research = await database.Researches.AsNoTracking().SingleOrDefaultAsync(value => value.ResearchId == item.ResearchId);
            var scopeId = item.ScopeId!.Value;

            var newAlert = new Alert
            {
                ScopeId = scopeId, Number = $"LEGACY-A-{alert.AlertId}", Title = alert.AlertName,
                Description = alert.AlertDescription, Source = alert.AlertType, CreatedAt = alert.AlertCreatedAt
            };
            ResearchCase? newTicket = null;
            Investigation? newInvestigation = null;

            if (ticket is not null)
            {
                newTicket = new ResearchCase
                {
                    ScopeId = scopeId, Number = $"LEGACY-T-{ticket.TicketId}", Title = alert.AlertName,
                    CreatedAt = ticket.CreatedAt, Deadline = ticket.Deadline
                };
                if (ticket.ResolvedAt.HasValue)
                {
                    newTicket.Status = TicketStatus.Resolved;
                }
                newAlert.Case = newTicket;
            }

            if (research is not null && newTicket is not null)
            {
                newInvestigation = new Investigation
                {
                    ScopeId = scopeId, Ticket = newTicket, CreatedAt = research.CreatedAt,
                    Summary = research.ResearchDescription
                };
                target.Investigations.Add(newInvestigation);
            }

            target.Alerts.Add(newAlert);
            await target.SaveChangesAsync();

            var receipt = new Receipt(item.TicketId, item.ResearchId, tenant.Id, scopeId, newAlert.Id, newTicket?.Id, newInvestigation?.Id,
                alert.EmployeeId, ticket?.ResolvedById, research?.EmployeeId);
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO [platform].[__SocDomainWorkflowImports]
                    ([AlertId], [TicketId], [ResearchId], [TenantId], [ScopeId], [NewAlertId], [NewTicketId],
                     [NewInvestigationId], [AlertEmployeeId], [ResolvedByEmployeeId], [InvestigationEmployeeId])
                VALUES ({item.AlertId}, {item.TicketId}, {item.ResearchId}, {receipt.TenantId}, {receipt.ScopeId},
                    {receipt.NewAlertId}, {receipt.NewTicketId}, {receipt.NewInvestigationId}, {receipt.AlertEmployeeId},
                    {receipt.ResolvedByEmployeeId}, {receipt.InvestigationEmployeeId});
                """);

            results.Add(receipt.Result(item.AlertId, "Imported", []));
        }

        await transaction.CommitAsync();
        return results;
    }

    private static async Task<List<string>> VerifyReceiptAsync(
        SocDbContext database, TenantDbFactory factory, IDbContextTransaction transaction, Receipt receipt)
    {
        var tenant = await database.Tenants.AsNoTracking().SingleOrDefaultAsync(item => item.Id == receipt.TenantId);
        if (tenant is null || tenant.SchemaName != $"tenant_{tenant.Id:N}" ||
            !await database.Scopes.AnyAsync(scope => scope.Id == receipt.ScopeId && scope.TenantId == receipt.TenantId))
        {
            return ["RegisteredTenantScopeMissing"];
        }

        await using var target = factory.Open(tenant);
        var tables = await database.Database.SqlQuery<string>(
            $"SELECT t.name AS [Value] FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id WHERE s.name = {target.StorageSchema}")
            .ToListAsync();
        if (!tables.Contains("Alerts") || (receipt.NewTicketId.HasValue && !tables.Contains("Cases")) ||
            (receipt.NewInvestigationId.HasValue && !tables.Contains("Investigations")))
        {
            return ["RegisteredTargetTablesMissing"];
        }

        target.Database.SetDbConnection(database.Database.GetDbConnection());
        await target.Database.UseTransactionAsync(transaction.GetDbTransaction());

        var findings = new List<string>();
        if (!await target.Alerts.AnyAsync(alert => alert.Id == receipt.NewAlertId &&
            alert.ScopeId == receipt.ScopeId && alert.CaseId == receipt.NewTicketId))
        {
            findings.Add("RegisteredAlertMissingOrChanged");
        }
        if (receipt.NewTicketId is Guid ticketId && !await target.Cases.AnyAsync(ticket =>
            ticket.Id == ticketId && ticket.ScopeId == receipt.ScopeId))
        {
            findings.Add("RegisteredTicketMissingOrChanged");
        }
        if (receipt.NewInvestigationId is Guid investigationId && !await target.Investigations.AnyAsync(investigation =>
            investigation.Id == investigationId && investigation.ScopeId == receipt.ScopeId &&
            investigation.CaseId == receipt.NewTicketId))
        {
            findings.Add("RegisteredInvestigationMissingOrChanged");
        }

        return findings;
    }

    private sealed record Receipt(int? TicketId, int? ResearchId, Guid TenantId, Guid ScopeId, Guid NewAlertId,
        Guid? NewTicketId, Guid? NewInvestigationId, int? AlertEmployeeId, int? ResolvedByEmployeeId,
        int? InvestigationEmployeeId)
    {
        public DomainWorkflowImportResult Result(int alertId, string outcome, string[] findings)
        {
            var retained = new List<string>(findings);
            if (TicketId.HasValue)
            {
                retained.Add("TicketDetailsAndNotesRetainedInSource");
            }
            if (ResearchId.HasValue)
            {
                retained.Add("InvestigationPriorityAndEvidenceRetainedInSource");
            }
            if (AlertEmployeeId.HasValue || ResolvedByEmployeeId.HasValue || InvestigationEmployeeId.HasValue)
            {
                retained.Add("LegacyEmployeeReferencesRetained");
            }

            return new(alertId, retained.Count == 0 || outcome == "ImportRegistrationMismatch" ? outcome : $"{outcome}WithFindings",
                NewAlertId, NewTicketId, NewInvestigationId,
                AlertEmployeeId, ResolvedByEmployeeId, InvestigationEmployeeId, retained.ToArray());
        }
    }
}
