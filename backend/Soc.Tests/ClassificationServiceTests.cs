using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Soc.Api.Security;
using Soc.Business.DTOs;
using Soc.Business.Models;
using Soc.Business.Services;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Data.Entities.Enums;

namespace Soc.Tests;

// US-07 on SQL Server with the shared workflow tables (US-46). Intake (US-37) is not on develop yet;
// the fixture stores the state its handover leaves behind.
public sealed class ClassificationServiceTests
{
    [SqlServerFact]
    public async Task T01_OnlyTheAssignedAnalystClassifiesAfterIntake()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var delta = await fixture.CreateTenant("Delta");
            var officer = await fixture.CreateUser(SocRoles.TicketIntakeOfficer, atlas);
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var colleague = await fixture.CreateUser(SocRoles.Analist, atlas);
            var senior = await fixture.CreateUser(SocRoles.SeniorAnalist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var foreign = await fixture.CreateUser(SocRoles.SeniorAnalist, delta);

            var untouched = await fixture.CreateAlert(atlas);
            await RejectAsync(409, () => fixture.Service.Classify(
                senior, atlas.Tenant.Id, untouched.Id, Request(untouched.RowVersion)));

            var alert = await fixture.Intake(atlas, analyst);
            var request = Request(alert.RowVersion);
            await RejectAsync(404, () => fixture.Service.Classify(colleague, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(403, () => fixture.Service.Classify(senior, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(403, () => fixture.Service.Classify(coordinator, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(403, () => fixture.Service.Classify(officer, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(404, () => fixture.Service.Classify(foreign, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(404, () => fixture.Service.Classify(foreign, atlas.Tenant.Id, Guid.NewGuid(), request));
            var denied = await fixture.Platform.Audit.AsNoTracking().Where(entry =>
                entry.Actor == foreign.Id.ToString() && entry.Action == ClassificationService.ClassifyAuditAction).ToListAsync();
            Assert.Equal(2, denied.Count);
            Assert.All(denied, entry =>
            {
                Assert.Equal(("User", "Denied", "Alert"), (entry.ActorType, entry.Result, entry.ObjectType));
                Assert.Null(entry.TenantId);
                Assert.Null(entry.ScopeId);
                Assert.Null(entry.ObjectId);
                Assert.Null(entry.Target);
            });

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var stored = await db.Alerts.AsNoTracking().SingleAsync(item => item.Id == alert.Id);
                Assert.Null(stored.Triage);
                Assert.Null(stored.ClassifiedAt);
                Assert.Equal(AlertStatus.PendingReview, stored.Status);
                Assert.False(await db.Audit.AnyAsync(entry => entry.Action == ClassificationService.ClassifyAuditAction));
            }

            var result = await fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id, request);
            Assert.Equal(TriageOutcomes.ConfirmedIncident, result.Outcome);
        });
    }

    [SqlServerFact]
    public async Task T02_T05_ClassificationHistoryAndAuditAreStored()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var alert = await fixture.Intake(atlas, analyst);
            var request = Request(alert.RowVersion);

            await RejectAsync(400, () => fixture.Service.Classify(
                analyst, atlas.Tenant.Id, alert.Id, request with
                {
                    Reason = " "
                }));
            await RejectAsync(400, () => fixture.Service.Classify(
                analyst, atlas.Tenant.Id, alert.Id, request with
                {
                    AlertRowVersion = null
                }));

            var before = DateTimeOffset.UtcNow.AddSeconds(-1);
            var result = await fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id, request);
            // The version from before the first classification is stale.
            await RejectAsync(409, () => fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id, request));

            await using var db = fixture.Factory.Open(atlas.Tenant);
            var stored = await db.Alerts.AsNoTracking().SingleAsync(item => item.Id == alert.Id);
            Assert.Equal(
                (request.Outcome, request.Category, request.Severity, request.Impact, request.Findings, request.Reason),
                (stored.Triage, stored.ClassificationCategory, stored.ClassificationSeverity,
                    stored.ClassificationImpact, stored.ClassificationFindings, stored.ClassificationReason));
            Assert.Equal<Guid?>(analyst.Id, stored.ClassifiedById);
            Assert.InRange(stored.ClassifiedAt!.Value, before, DateTimeOffset.UtcNow.AddSeconds(1));
            Assert.Equal(AlertStatus.UnderReview, stored.Status);
            Assert.Equal(result.AlertRowVersion, Convert.ToBase64String(stored.RowVersion));
            Assert.Equal(analyst.Name, result.ClassifiedBy);

            var history = await db.CaseEvents.AsNoTracking().SingleAsync(entry => entry.Kind == "Classification");
            Assert.Equal((stored.CaseId, analyst.Name), (history.CaseId, history.Actor));
            Assert.Equal("Melding geclassificeerd als bevestigd incident: " + request.Reason, history.Text);

            var audit = await db.Audit.AsNoTracking()
                .SingleAsync(entry => entry.Action == ClassificationService.ClassifyAuditAction);
            Assert.Equal(("User", "Succeeded", "Alert", alert.Id, TimeSpan.Zero),
                (audit.ActorType, audit.Result, audit.ObjectType, audit.ObjectId, audit.CreatedAt.Offset));
            Assert.Equal((atlas.ScopeId, analyst.Id.ToString(), alert.Id.ToString()),
                (audit.ScopeId, audit.Actor, audit.Target));

            var platformAudit = await fixture.Platform.Audit.AsNoTracking()
                .SingleAsync(entry => entry.Action == ClassificationService.ClassifyAuditAction &&
                    entry.Result == "Succeeded");
            Assert.Equal((atlas.Tenant.Id, alert.Id.ToString()), (platformAudit.TenantId, platformAudit.Target));
            Assert.Equal(1, await fixture.Platform.Audit.AsNoTracking().CountAsync(entry =>
                entry.Action == ClassificationService.ClassifyAuditAction && entry.Result == "Succeeded"));
            Assert.Equal(3, await fixture.Platform.Audit.AsNoTracking().CountAsync(entry =>
                entry.Action == ClassificationService.ClassifyAuditAction && entry.Result == "Rejected"));
            Assert.All(await fixture.Platform.Audit.AsNoTracking().Where(entry =>
                entry.Action == ClassificationService.ClassifyAuditAction && entry.Result == "Rejected").ToListAsync(),
                entry => Assert.Null(entry.ScopeId));
            Assert.Equal(atlas.ScopeId, platformAudit.ScopeId);
        });
    }

    [SqlServerFact]
    public async Task T03_IncidentGoesToTheCoordinatorAndInvestigationNeedIsKept()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var delta = await fixture.CreateTenant("Delta");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var senior = await fixture.CreateUser(SocRoles.SeniorAnalist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var foreign = await fixture.CreateUser(SocRoles.SecurityCoordinator, delta);

            var alert = await fixture.Intake(atlas, analyst);
            var investigate = await fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id,
                Request(alert.RowVersion) with
                {
                    Outcome = TriageOutcomes.Investigate
                });
            Assert.False(investigate.CanHandover);
            Assert.Equal("Bevestigd op het werkstation.", investigate.Reason);
            await RejectAsync(409, () => fixture.Service.Handover(analyst, atlas.Tenant.Id, alert.Id,
                Handover(investigate, coordinator)));

            var incident = await fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id,
                Request(Convert.FromBase64String(investigate.AlertRowVersion)));
            Assert.True(incident.CanHandover);
            Assert.Equal(coordinator.Id, Assert.Single(incident.Coordinators).Id);

            var handover = Handover(incident, coordinator);
            await RejectAsync(400, () => fixture.Service.Handover(
                analyst, atlas.Tenant.Id, alert.Id, handover with
                {
                    Explanation = ""
                }));
            await RejectAsync(403, () => fixture.Service.Handover(
                analyst, atlas.Tenant.Id, alert.Id, handover with
                {
                    CoordinatorId = foreign.Id
                }));
            await RejectAsync(403, () => fixture.Service.Handover(
                analyst, atlas.Tenant.Id, alert.Id, handover with
                {
                    CoordinatorId = senior.Id
                }));
            await RejectAsync(403, () => fixture.Service.Handover(senior, atlas.Tenant.Id, alert.Id, handover));

            await fixture.Service.Handover(analyst, atlas.Tenant.Id, alert.Id, handover);

            await using var db = fixture.Factory.Open(atlas.Tenant);
            var stored = await db.Alerts.AsNoTracking().Include(item => item.Case).SingleAsync(item => item.Id == alert.Id);
            Assert.Equal(AlertStatus.Escalated, stored.Status);
            Assert.Equal(TicketStatus.Open, stored.Case!.Status);
            Assert.Equal<Guid?>(coordinator.Id, stored.Case.OwnerId);
            Assert.Equal<Guid?>(analyst.Id, stored.OwnerId);
            Assert.True(await db.CaseEvents.AnyAsync(entry => entry.Kind == "Handover" &&
                entry.Actor == analyst.Name && entry.Text.Contains("Graag prioriteren.")));
            Assert.Equal(1, await db.Audit.CountAsync(entry => entry.Action == ClassificationService.HandoverAuditAction));

            var platformAudit = await fixture.Platform.Audit.AsNoTracking()
                .SingleAsync(entry => entry.Action == ClassificationService.HandoverAuditAction &&
                    entry.Result == "Succeeded");
            Assert.Equal((atlas.Tenant.Id, stored.CaseId!.Value.ToString()),
                (platformAudit.TenantId, platformAudit.Target));
            Assert.Equal(1, await fixture.Platform.Audit.AsNoTracking().CountAsync(entry =>
                entry.Action == ClassificationService.HandoverAuditAction && entry.Result == "Succeeded"));
            Assert.Equal(2, await fixture.Platform.Audit.AsNoTracking().CountAsync(entry =>
                entry.Action == ClassificationService.HandoverAuditAction && entry.Result == "Rejected"));
            Assert.Equal(3, await fixture.Platform.Audit.AsNoTracking().CountAsync(entry =>
                entry.Action == ClassificationService.HandoverAuditAction && entry.Result == "Denied"));
            Assert.All(await fixture.Platform.Audit.AsNoTracking().Where(entry =>
                entry.Action == ClassificationService.HandoverAuditAction && (entry.Result == "Rejected" || entry.Result == "Denied"))
                .ToListAsync(), entry => Assert.Null(entry.ScopeId));
            Assert.Equal(atlas.ScopeId, platformAudit.ScopeId);

            var readOnly = await fixture.Service.Get(coordinator, atlas.Tenant.Id, alert.Id);
            Assert.False(readOnly.CanClassify);
            Assert.False(readOnly.CanHandover);
            await RejectAsync(403, () => fixture.Service.Classify(coordinator, atlas.Tenant.Id, alert.Id, Request(alert.RowVersion)));
            var seen = await fixture.Service.Get(senior, atlas.Tenant.Id, alert.Id);
            Assert.Equal((TriageOutcomes.ConfirmedIncident, false, false), (seen.Outcome, seen.CanClassify, seen.CanHandover));
            var readAudits = await fixture.Platform.Audit.AsNoTracking()
                .Where(entry => entry.Action == ClassificationService.ReadAuditAction && entry.Result == "Succeeded")
                .ToListAsync();
            Assert.Equal(2, readAudits.Count);
            Assert.All(readAudits, entry => Assert.Equal(atlas.ScopeId, entry.ScopeId));
            await RejectAsync(404, () => fixture.Service.Get(analyst, atlas.Tenant.Id, alert.Id));
        });
    }

    [SqlServerFact]
    public async Task T04_NoiseIsKeptAndNotClosed()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);

            foreach (var outcome in new[] { TriageOutcomes.FalsePositive, TriageOutcomes.ExpectedActivity })
            {
                var alert = await fixture.Intake(atlas, analyst);
                var result = await fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id,
                    Request(alert.RowVersion) with
                    {
                        Outcome = outcome
                    });
                await RejectAsync(409, () => fixture.Service.Handover(
                    analyst, atlas.Tenant.Id, alert.Id, Handover(result, coordinator)));

                await using var db = fixture.Factory.Open(atlas.Tenant);
                var stored = await db.Alerts.AsNoTracking().Include(item => item.Case)
                    .SingleAsync(item => item.Id == alert.Id);
                Assert.Equal((AlertStatus.UnderReview, TicketStatus.Open), (stored.Status, stored.Case!.Status));
                Assert.Null(stored.Case.ClosedAt);
            }
        });
    }

    // Review PR #94: the chain from US-07 into US-06. The analyst classifies and hands over, then the
    // coordinator prioritises and assigns the ticket. An outcome without a complete classification is refused.
    [SqlServerFact]
    public async Task ClassifiedIncidentCanBeAssignedByTheCoordinator()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var tickets = fixture.TicketWorkflow();

            // Before classification the coordinator cannot assign.
            var alert = await fixture.Intake(atlas, analyst);
            Assert.Null(await tickets.OptionsAsync(coordinator, atlas.Tenant.Id, alert.Id));

            var classified = await fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id, Request(alert.RowVersion));
            await fixture.Service.Handover(analyst, atlas.Tenant.Id, alert.Id, Handover(classified, coordinator));

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var stored = await db.Alerts.AsNoTracking().SingleAsync(item => item.Id == alert.Id);
                Assert.Equal(classified.ClassifiedAt, stored.ClassifiedAt);
                Assert.Equal(stored.ClassifiedAt, stored.FirstHandledAt);
                Assert.Equal(analyst.Id, stored.ClassifiedById);
            }

            var options = await tickets.OptionsAsync(coordinator, atlas.Tenant.Id, alert.Id);
            Assert.NotNull(options);
            Assert.Contains(options!.Owners, option => option.Id == owner.Id);
            var assigned = await tickets.AssignAsync(coordinator, atlas.Tenant.Id, alert.Id,
                new TicketAssignmentRequest(owner.Id, "High", options.RowVersion, null, null));
            Assert.Equal((owner.Id, PriorityLevel.High, TicketStatus.UnderInvestigation),
                (assigned.OwnerId, assigned.Priority, assigned.Status));

            // A stored outcome without ClassifiedAt and reason (incomplete classification) is refused.
            var incomplete = await fixture.Intake(atlas, analyst);
            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var stored = await db.Alerts.SingleAsync(item => item.Id == incomplete.Id);
                stored.Triage = TriageOutcomes.ConfirmedIncident;
                stored.FirstHandledAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync();
            }

            Assert.Null(await tickets.OptionsAsync(coordinator, atlas.Tenant.Id, incomplete.Id));
            var ticket = await fixture.TicketOf(atlas, incomplete.Id);
            await RejectAsync(409, () => tickets.AssignAsync(coordinator, atlas.Tenant.Id, incomplete.Id,
                new TicketAssignmentRequest(owner.Id, "High", Convert.ToBase64String(ticket.RowVersion), null, null)));
        });
    }

    // Review PR #94: the System Owner who owns the ticket after assignment (US-06) gets no classification data.
    [SqlServerFact]
    public async Task SystemOwnerCannotReadTheClassificationOfAnOwnTicket()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var alert = await fixture.Intake(atlas, analyst);
            var classified = await fixture.Service.Classify(analyst, atlas.Tenant.Id, alert.Id, Request(alert.RowVersion));

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var ticket = await db.Cases.SingleAsync(item => item.Id == classified.TicketId);
                ticket.OwnerId = owner.Id;
                await db.SaveChangesAsync();
            }

            await RejectAsync(403, () => fixture.Service.Get(owner, atlas.Tenant.Id, alert.Id));
            await RejectAsync(403, () => fixture.Service.Classify(owner, atlas.Tenant.Id, alert.Id,
                Request(Convert.FromBase64String(classified.AlertRowVersion))));

            await using var check = fixture.Factory.Open(atlas.Tenant);
            Assert.False(await check.Audit.AnyAsync(entry =>
                entry.Actor == owner.Id.ToString() && entry.Action == ClassificationService.ReadAuditAction));
            var stored = await check.Alerts.AsNoTracking().SingleAsync(item => item.Id == alert.Id);
            Assert.Equal(classified.Reason, stored.ClassificationReason);
        });
    }

    [SqlServerFact]
    public async Task NewSharedStorageHasEveryMigration()
    {
        await RunSharedUpgradeAsync(async (platform, factory, _) =>
        {
            Assert.Equal(7, await ClassificationColumnCount(platform));
            Assert.Equal(1, await SlaColumnCount(platform));
            Assert.Equal(["001_SharedTenantWorkflow", "002_InvestigationSlaHistory", "003_AlertClassification", "004_OperationalAudit"],
                await SharedMigrations(platform));
            Assert.Equal(0, await factory.MigrateSharedStorageAsync(platform));
            Assert.Equal(4, (await SharedMigrations(platform)).Count);
        });
    }

    // Review PR #94: a database that already has the SLA migration of PR #91 still gets the classification fields.
    [SqlServerFact]
    public async Task SharedStorageWithSlaHistoryGetsClassification()
    {
        await RunSharedUpgradeAsync(async (platform, factory, alertId) =>
        {
            await DropClassificationAsync(platform);
            Assert.Equal(["001_SharedTenantWorkflow", "002_InvestigationSlaHistory", "004_OperationalAudit"], await SharedMigrations(platform));

            Assert.Equal(0, await factory.MigrateSharedStorageAsync(platform));
            Assert.Equal(0, await factory.MigrateSharedStorageAsync(platform));
            Assert.Equal(7, await ClassificationColumnCount(platform));
            Assert.Equal(1, await SlaColumnCount(platform));
            Assert.Equal(["001_SharedTenantWorkflow", "002_InvestigationSlaHistory", "003_AlertClassification", "004_OperationalAudit"],
                await SharedMigrations(platform));
            await AssertAlertKeptAsync(platform, factory, alertId);
        });
    }

    // Shared storage as US-46 created it: neither the SLA history nor the classification fields exist yet.
    [SqlServerFact]
    public async Task SharedStorageWithoutLaterMigrationsGetsBoth()
    {
        await RunSharedUpgradeAsync(async (platform, factory, alertId) =>
        {
            await DropClassificationAsync(platform);
            await platform.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE [workflow].[Investigations] DROP COLUMN [HistoricalSlaResultJson];
                DELETE FROM [workflow].[__SocWorkflowMigrations] WHERE [MigrationId] = N'002_InvestigationSlaHistory';
                """);
            Assert.Equal(["001_SharedTenantWorkflow", "004_OperationalAudit"], await SharedMigrations(platform));

            Assert.Equal(0, await factory.MigrateSharedStorageAsync(platform));
            Assert.Equal(0, await factory.MigrateSharedStorageAsync(platform));
            Assert.Equal(7, await ClassificationColumnCount(platform));
            Assert.Equal(1, await SlaColumnCount(platform));
            Assert.Equal(["001_SharedTenantWorkflow", "002_InvestigationSlaHistory", "003_AlertClassification", "004_OperationalAudit"],
                await SharedMigrations(platform));
            await AssertAlertKeptAsync(platform, factory, alertId);
        });
    }

    private static async Task RunSharedUpgradeAsync(Func<SocDbContext, TenantDbFactory, Guid, Task> test)
    {
        var connection = SqlServerTestDatabase.CreateConnectionString();
        await using var platform = new SocDbContext(
            new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options);
        try
        {
            await platform.Database.MigrateAsync();
            var tenant = new Tenant { Name = "Upgrade" };
            tenant.SchemaName = $"tenant_{tenant.Id:N}";
            var factory = new TenantDbFactory(connection, useSharedTables: true);
            await factory.ProvisionAsync(tenant);

            platform.Tenants.Add(tenant);
            var scope = new Scope { TenantId = tenant.Id };
            platform.Scopes.Add(scope);
            await platform.SaveChangesAsync();
            await using var db = factory.Open(tenant);
            var alert = new Alert { ScopeId = scope.Id, Number = "ALT-KEEP", Title = "Bestaande melding" };
            db.Alerts.Add(alert);
            await db.SaveChangesAsync();

            await test(platform, factory, alert.Id);
        }
        finally
        {
            await platform.Database.EnsureDeletedAsync();
        }
    }

    private static Task DropClassificationAsync(SocDbContext platform) => platform.Database.ExecuteSqlRawAsync(
        """
        ALTER TABLE [workflow].[Alerts] DROP COLUMN [ClassificationCategory], [ClassificationSeverity],
            [ClassificationImpact], [ClassificationFindings], [ClassificationReason], [ClassifiedAt], [ClassifiedById];
        DELETE FROM [workflow].[__SocWorkflowMigrations] WHERE [MigrationId] = N'003_AlertClassification';
        """);

    // Existing records survive the upgrade and the new columns can be written.
    private static async Task AssertAlertKeptAsync(SocDbContext platform, TenantDbFactory factory, Guid alertId)
    {
        var tenant = await platform.Tenants.AsNoTracking().SingleAsync();
        await using var db = factory.Open(tenant);
        var alert = await db.Alerts.SingleAsync(item => item.Id == alertId);
        Assert.Equal(("ALT-KEEP", "Bestaande melding", null), (alert.Number, alert.Title, alert.ClassificationReason));
        alert.ClassificationReason = "Bewaard";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal("Bewaard", (await db.Alerts.AsNoTracking().SingleAsync()).ClassificationReason);
    }

    private static async Task<List<string>> SharedMigrations(SocDbContext platform) =>
        await platform.Database.SqlQuery<string>(
            $"SELECT [MigrationId] AS [Value] FROM [workflow].[__SocWorkflowMigrations] ORDER BY [MigrationId]").ToListAsync();

    private static Task<int> SlaColumnCount(SocDbContext platform) => platform.Database.SqlQuery<int>(
        $"SELECT COUNT(*) AS [Value] FROM sys.columns WHERE object_id = OBJECT_ID(N'workflow.Investigations') AND name = N'HistoricalSlaResultJson'")
        .SingleAsync();

    private static Task<int> ClassificationColumnCount(SocDbContext platform) => platform.Database.SqlQuery<int>(
        $"""
        SELECT COUNT(*) AS [Value] FROM sys.columns
        WHERE object_id = OBJECT_ID(N'workflow.Alerts')
          AND name IN (N'ClassificationCategory', N'ClassificationSeverity', N'ClassificationImpact',
                       N'ClassificationFindings', N'ClassificationReason', N'ClassifiedAt', N'ClassifiedById')
        """).SingleAsync();

    private static ClassifyAlertRequest Request(byte[] version) => new(
        TriageOutcomes.ConfirmedIncident, "Malware", "High", "Significant",
        "Onbekend proces maakt verbinding met een extern adres.", "Bevestigd op het werkstation.",
        Convert.ToBase64String(version));

    private static HandoverToCoordinatorRequest Handover(AlertClassification current, AppUser coordinator) =>
        new(coordinator.Id, "Graag prioriteren.", current.AlertRowVersion, current.TicketRowVersion);

    private static async Task RejectAsync(int expectedStatus, Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<SocException>(action);
        Assert.Equal(expectedStatus, exception.Status);
    }

    private sealed record TenantFixture(Tenant Tenant, Guid ScopeId);

    private sealed class Fixture(IServiceProvider services, AppUser administrator)
    {
        private readonly SocDbContext platform = services.GetRequiredService<SocDbContext>();

        public SocDbContext Platform => platform;
        public TenantDbFactory Factory { get; } = services.GetRequiredService<TenantDbFactory>();

        // US-06 with the demo SLA policy, so a ticket always has a deadline to assign against.
        public TicketWorkflow TicketWorkflow()
        {
            var policies = new SlaPolicyCatalog(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Demo:Enabled"] = "true" }).Build());
            return new TicketWorkflow(platform, Factory, services.GetRequiredService<SocService>(), policies,
                new TicketAssignmentService(platform, Factory));
        }

        public async Task<ResearchCase> TicketOf(TenantFixture tenant, Guid alertId)
        {
            await using var db = Factory.Open(tenant.Tenant);
            return await db.Alerts.AsNoTracking().Where(item => item.Id == alertId)
                .Select(item => item.Case!).SingleAsync();
        }
        public ClassificationService Service { get; } = services.GetRequiredService<ClassificationService>();

        public async Task<TenantFixture> CreateTenant(string name)
        {
            var tenant = await services.GetRequiredService<OrganizationService>()
                .CreateOrganization(administrator, new CreateOrganizationRequest { Name = name });
            var scope = await platform.Scopes.SingleAsync(item => item.TenantId == tenant.Id);
            return new TenantFixture(tenant, scope.Id);
        }

        public async Task<AppUser> CreateUser(string role, TenantFixture tenant)
        {
            var user = NewUser(role);
            var result = await services.GetRequiredService<UserManager<AppUser>>().CreateAsync(user);
            Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(error => error.Description)));

            platform.Assignments.Add(new RoleAssignment
            {
                UserId = user.Id,
                Role = role,
                TenantId = tenant.Tenant.Id,
                ScopeId = tenant.ScopeId
            });
            await platform.SaveChangesAsync();
            return user;
        }

        public async Task<Alert> CreateAlert(TenantFixture tenant)
        {
            await using var db = Factory.Open(tenant.Tenant);
            var alert = new Alert
            {
                ScopeId = tenant.ScopeId,
                Number = $"ALT-{Guid.NewGuid():N}",
                Title = "Verdachte uitvoering",
                Description = "Onbekend proces gestart.",
                Source = "Defender"
            };
            db.Alerts.Add(alert);
            await db.SaveChangesAsync();
            return alert;
        }

        // The state after intake and handover to an analyst (US-37): an open ticket, and the alert
        // in PendingReview with the analyst as owner of both. Replace with the real intake once US-37 is merged.
        public async Task<Alert> Intake(TenantFixture tenant, AppUser analyst)
        {
            var alert = await CreateAlert(tenant);
            await using var db = Factory.Open(tenant.Tenant);
            var ticket = new ResearchCase
            {
                ScopeId = tenant.ScopeId,
                Number = $"TKT-{Guid.NewGuid():N}",
                Title = alert.Title,
                Status = TicketStatus.Open,
                OwnerId = analyst.Id,
                Owner = analyst.Name
            };
            db.Cases.Add(ticket);
            var stored = await db.Alerts.SingleAsync(item => item.Id == alert.Id);
            stored.CaseId = ticket.Id;
            stored.Status = AlertStatus.PendingReview;
            stored.OwnerId = analyst.Id;
            stored.Owner = analyst.Name;
            await db.SaveChangesAsync();
            return stored;
        }
    }

    private static AppUser NewUser(string role)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        return new AppUser
        {
            Id = Guid.NewGuid(),
            Name = role,
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Role = role,
            IsActive = true
        };
    }

    private static async Task RunAsync(Func<Fixture, Task> test)
    {
        var connectionString = SqlServerTestDatabase.CreateConnectionString();
        var registrations = new ServiceCollection();
        registrations.AddLogging();
        registrations.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        registrations.AddDataProtection().UseEphemeralDataProtectionProvider();
        registrations.AddDbContext<SocDbContext>(options => options.UseSqlServer(connectionString));
        registrations.AddSingleton(new TenantDbFactory(connectionString, useSharedTables: true));
        registrations.AddSingleton<TimeProvider>(TimeProvider.System);
        registrations.AddIdentityCore<AppUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<SocDbContext>();
        registrations.AddScoped<IUserStore<AppUser>, ProtectedUserStore>();
        registrations.AddScoped<SocService>();
        registrations.AddScoped<OrganizationService>();
        registrations.AddScoped<ClassificationService>();

        await using var services = registrations.BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(database);
            await scope.ServiceProvider.GetRequiredService<TenantDbFactory>().MigrateSharedStorageAsync(database);
            var administrator = NewUser(SocRoles.Beheerder);
            administrator.PlatformRole = new PlatformRoleAssignment { UserId = administrator.Id };
            var result = await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>()
                .CreateAsync(administrator);
            Assert.True(result.Succeeded);
            await test(new Fixture(scope.ServiceProvider, administrator));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }
}
