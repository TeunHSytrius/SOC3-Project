using System.Text.Json;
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

// US-15 on SQL Server with the shared workflow tables (US-46). Each ticket follows the real chain:
// intake state, classification and handover (US-07), assignment to a System Owner (US-06).
public sealed class ExecutionServiceTests
{
    [SqlServerFact]
    public async Task T01_OnlyTheAssignedSystemOwnerRecords()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var delta = await fixture.CreateTenant("Delta");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var otherOwner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var foreign = await fixture.CreateUser(SocRoles.SystemOwner, delta);

            // Before the assignment the System Owner does not see the ticket.
            var waiting = await fixture.Handover(atlas, analyst, coordinator);
            var waitingTicket = await fixture.TicketOf(atlas, waiting.Id);
            await RejectAsync(404, () => fixture.Service.Record(owner, atlas.Tenant.Id, waiting.Id,
                Request(waitingTicket.RowVersion)));

            var alert = await fixture.Assigned(atlas, analyst, coordinator, owner);
            var ticket = await fixture.TicketOf(atlas, alert.Id);
            var request = Request(ticket.RowVersion);
            await RejectAsync(404, () => fixture.Service.Record(otherOwner, atlas.Tenant.Id, alert.Id, request));
            // While the System Owner investigates, the analyst does not lead the ticket and does not see it (US-04).
            await RejectAsync(404, () => fixture.Service.Record(analyst, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(403, () => fixture.Service.Record(coordinator, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(404, () => fixture.Service.Record(foreign, atlas.Tenant.Id, alert.Id, request));
            await RejectAsync(404, () => fixture.Service.Record(foreign, delta.Tenant.Id, alert.Id, request));

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var stored = await db.Cases.AsNoTracking().SingleAsync(item => item.Id == ticket.Id);
                Assert.Equal((TicketStatus.UnderInvestigation, (Guid?)owner.Id), (stored.Status, stored.OwnerId));
                Assert.Equal(ticket.RowVersion, stored.RowVersion);
                Assert.False(await db.CaseEvents.AnyAsync(entry => entry.Kind == ExecutionRules.ExecutionKind));
                Assert.False(await db.Audit.AnyAsync(entry => entry.Action == ExecutionService.RecordAuditAction));
            }

            var readOnly = await fixture.Service.Get(coordinator, atlas.Tenant.Id, alert.Id);
            Assert.False(readOnly.CanRecord);
            Assert.Empty(readOnly.Coordinators);
            var own = await fixture.Service.Get(owner, atlas.Tenant.Id, alert.Id);
            Assert.True(own.CanRecord);
            Assert.Equal(analyst.Name, own.Analyst);
            Assert.Equal(coordinator.Id, Assert.Single(own.Coordinators).Id);

            var result = await fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, request);
            Assert.Single(result.Records);
        });
    }

    [SqlServerFact]
    public async Task T02_EveryFieldIsStoredAndMissingFieldsAreRejected()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var alert = await fixture.Assigned(atlas, analyst, coordinator, owner);
            var ticket = await fixture.TicketOf(atlas, alert.Id);
            var request = Request(ticket.RowVersion);

            foreach (var incomplete in new[]
            {
                request with { Assessment = " " },
                request with { ActionType = null },
                request with { Actions = "" },
                request with { Target = null },
                request with { PerformedAt = null },
                request with { Result = "" },
                request with { EvidenceReference = " " },
                request with { PerformedAt = ticket.CreatedAt.AddMinutes(-1) },
                request with { PerformedAt = DateTimeOffset.UtcNow.AddHours(1) },
                request with { TicketRowVersion = null }
            })
            {
                await RejectAsync(400, () => fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, incomplete));
            }

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var unchanged = await db.Cases.AsNoTracking().SingleAsync(item => item.Id == ticket.Id);
                Assert.Equal(TicketStatus.UnderInvestigation, unchanged.Status);
                Assert.Equal(ticket.RowVersion, unchanged.RowVersion);
                Assert.False(await db.CaseEvents.AnyAsync(entry => entry.Kind == ExecutionRules.ExecutionKind));
            }

            var before = DateTimeOffset.UtcNow.AddSeconds(-1);
            await fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, request);

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var entry = await db.CaseEvents.AsNoTracking()
                    .SingleAsync(item => item.Kind == ExecutionRules.ExecutionKind);
                Assert.Equal((ticket.Id, ticket.ScopeId, owner.Name, false),
                    (entry.CaseId, entry.ScopeId, entry.Actor, entry.Visible));
                Assert.InRange(entry.At, before, DateTimeOffset.UtcNow.AddSeconds(1));

                using var json = JsonDocument.Parse(entry.Text);
                var root = json.RootElement;
                Assert.Equal(1, root.GetProperty("version").GetInt32());
                Assert.Equal(
                    ("Advies is passend voor dit account.", "AccountBlocked", "Account geblokkeerd en sessies beeindigd.",
                        "j.jansen@klant.nl", "Aanmelden is niet meer mogelijk.", "CHG-1234", owner.Id),
                    (root.GetProperty("assessment").GetString(), root.GetProperty("actionType").GetString(),
                        root.GetProperty("actions").GetString(), root.GetProperty("target").GetString(),
                        root.GetProperty("result").GetString(), root.GetProperty("evidenceReference").GetString(),
                        root.GetProperty("performedById").GetGuid()));
            }

            // The analyst who validates reads the same record back.
            var read = Assert.Single((await fixture.Service.Get(analyst, atlas.Tenant.Id, alert.Id)).Records);
            Assert.Equal(
                (request.ActionType, request.Target, request.PerformedAt!.Value, request.EvidenceReference, owner.Id, owner.Name),
                (read.ActionType, read.Target, read.PerformedAt, read.EvidenceReference, read.PerformedById, read.PerformedBy));
            Assert.Equal(TimeSpan.Zero, read.PerformedAt.Offset);
        });
    }

    [SqlServerFact]
    public async Task T03_TicketGoesToTheAnalystAndTheSystemOwnerCannotClose()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var alert = await fixture.Assigned(atlas, analyst, coordinator, owner);
            var ticket = await fixture.TicketOf(atlas, alert.Id);
            var request = Request(ticket.RowVersion);

            // A stale version gives 409 and changes nothing.
            await fixture.Touch(atlas, ticket.Id);
            await RejectAsync(409, () => fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, request));
            ticket = await fixture.TicketOf(atlas, alert.Id);
            Assert.Equal(TicketStatus.UnderInvestigation, ticket.Status);

            var result = await fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, Request(ticket.RowVersion));
            Assert.Equal(("UnderReview", false), (result.TicketStatus, result.CanRecord));

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var stored = await db.Alerts.AsNoTracking().Include(item => item.Case)
                    .SingleAsync(item => item.Id == alert.Id);
                Assert.Equal(TicketStatus.UnderReview, stored.Case!.Status);
                Assert.Equal<Guid?>(analyst.Id, stored.Case.OwnerId);
                Assert.Equal(analyst.UserName, stored.Case.Owner);
                Assert.Null(stored.Case.ClosedAt);
            }

            // The System Owner no longer holds the ticket and may not validate or close it (US-38).
            await RejectAsync(404, () => fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id,
                Request(Convert.FromBase64String(result.TicketRowVersion))));
            var policy = new RolePolicy(fixture.Platform);
            Assert.False(await policy.AllowsAsync(owner, atlas.Tenant.Id, atlas.ScopeId, ScopePermission.ValidateResolution));
            Assert.True(await policy.AllowsAsync(analyst, atlas.Tenant.Id, atlas.ScopeId, ScopePermission.ValidateResolution));

            // Even while still owner, a ticket that is no longer under investigation cannot be recorded again.
            await fixture.SetTicket(atlas, ticket.Id, TicketStatus.UnderReview, owner);
            var current = await fixture.TicketOf(atlas, alert.Id);
            await RejectAsync(409, () => fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, Request(current.RowVersion)));
            await fixture.SetTicket(atlas, ticket.Id, TicketStatus.Closed, owner);
            current = await fixture.TicketOf(atlas, alert.Id);
            await RejectAsync(409, () => fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, Request(current.RowVersion)));

            await using var check = fixture.Factory.Open(atlas.Tenant);
            Assert.Equal(1, await check.CaseEvents.CountAsync(entry => entry.Kind == ExecutionRules.ExecutionKind));
        });
    }

    [SqlServerFact]
    public async Task T03_UnavailableAnalystBlocksTheHandover()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var alert = await fixture.Assigned(atlas, analyst, coordinator, owner);
            var ticket = await fixture.TicketOf(atlas, alert.Id);
            await fixture.Deactivate(analyst);

            await RejectAsync(409, () => fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, Request(ticket.RowVersion)));
            var stored = await fixture.TicketOf(atlas, alert.Id);
            Assert.Equal<Guid?>(owner.Id, stored.OwnerId);
            Assert.Equal(TicketStatus.UnderInvestigation, stored.Status);
        });
    }

    [SqlServerFact]
    public async Task T04_BlockedOrRejectedGoesBackToACoordinatorWithAReason()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var delta = await fixture.CreateTenant("Delta");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var foreign = await fixture.CreateUser(SocRoles.SecurityCoordinator, delta);

            foreach (var reason in ExecutionRules.ReturnReasons)
            {
                var alert = await fixture.Assigned(atlas, analyst, coordinator, owner);
                var ticket = await fixture.TicketOf(atlas, alert.Id);
                var back = new ReturnExecutionRequest(reason, "Geen beheerrechten op het systeem.", coordinator.Id,
                    Convert.ToBase64String(ticket.RowVersion));

                if (reason == ExecutionRules.Blocked)
                {
                    await RejectAsync(400, () => fixture.Service.Return(owner, atlas.Tenant.Id, alert.Id, back with { Reason = null }));
                    await RejectAsync(400, () => fixture.Service.Return(owner, atlas.Tenant.Id, alert.Id, back with { Explanation = " " }));
                    await RejectAsync(400, () => fixture.Service.Return(owner, atlas.Tenant.Id, alert.Id,
                        back with { CoordinatorId = Guid.Empty }));
                    // No free handover: not to the analyst and not to a coordinator outside this customer.
                    await RejectAsync(403, () => fixture.Service.Return(owner, atlas.Tenant.Id, alert.Id,
                        back with { CoordinatorId = analyst.Id }));
                    await RejectAsync(403, () => fixture.Service.Return(owner, atlas.Tenant.Id, alert.Id,
                        back with { CoordinatorId = foreign.Id }));
                    await RejectAsync(403, () => fixture.Service.Return(coordinator, atlas.Tenant.Id, alert.Id, back));

                    var unchanged = await fixture.TicketOf(atlas, alert.Id);
                    Assert.Equal<Guid?>(owner.Id, unchanged.OwnerId);
                }

                await fixture.Service.Return(owner, atlas.Tenant.Id, alert.Id, back);

                await using var db = fixture.Factory.Open(atlas.Tenant);
                var stored = await db.Cases.AsNoTracking().SingleAsync(item => item.Id == ticket.Id);
                Assert.Equal((TicketStatus.UnderInvestigation, (Guid?)coordinator.Id, coordinator.UserName),
                    (stored.Status, stored.OwnerId, stored.Owner));
                var entry = await db.CaseEvents.AsNoTracking()
                    .SingleAsync(item => item.CaseId == ticket.Id && item.Kind == ExecutionRules.ReturnKind);
                Assert.Equal(owner.Name, entry.Actor);
                using var json = JsonDocument.Parse(entry.Text);
                Assert.Equal((reason, "Geen beheerrechten op het systeem.", coordinator.Id),
                    (json.RootElement.GetProperty("reason").GetString(),
                        json.RootElement.GetProperty("explanation").GetString(),
                        json.RootElement.GetProperty("coordinatorId").GetGuid()));
            }

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var audits = await db.Audit.AsNoTracking()
                    .Where(entry => entry.Action == ExecutionService.ReturnAuditAction).ToListAsync();
                Assert.Equal(2, audits.Count);
                Assert.All(audits, entry => Assert.Equal(("User", "Succeeded", "Ticket", owner.Id.ToString(), atlas.ScopeId),
                    (entry.ActorType, entry.Result, entry.ObjectType, entry.Actor, entry.ScopeId)));
            }

            Assert.Equal(2, await fixture.PlatformAudits(ExecutionService.ReturnAuditAction, "Succeeded"));
            Assert.Equal(3, await fixture.PlatformAudits(ExecutionService.ReturnAuditAction, "Rejected"));
            Assert.Equal(3, await fixture.PlatformAudits(ExecutionService.ReturnAuditAction, "Denied"));
            var succeeded = await fixture.Platform.Audit.AsNoTracking()
                .Where(entry => entry.Action == ExecutionService.ReturnAuditAction && entry.Result == "Succeeded")
                .ToListAsync();
            Assert.All(succeeded, entry => Assert.Equal((atlas.Tenant.Id, atlas.ScopeId), (entry.TenantId, entry.ScopeId)));
        });
    }

    [SqlServerFact]
    public async Task T04_RecordingIsAuditedIncludingRefusals()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var analyst = await fixture.CreateUser(SocRoles.Analist, atlas);
            var coordinator = await fixture.CreateUser(SocRoles.SecurityCoordinator, atlas);
            var owner = await fixture.CreateUser(SocRoles.SystemOwner, atlas);
            var alert = await fixture.Assigned(atlas, analyst, coordinator, owner);
            var ticket = await fixture.TicketOf(atlas, alert.Id);
            var request = Request(ticket.RowVersion);

            await RejectAsync(400, () => fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, request with { Result = "" }));
            await RejectAsync(403, () => fixture.Service.Record(coordinator, atlas.Tenant.Id, alert.Id, request));
            await fixture.Service.Record(owner, atlas.Tenant.Id, alert.Id, request);

            await using (var db = fixture.Factory.Open(atlas.Tenant))
            {
                var audit = await db.Audit.AsNoTracking().SingleAsync(entry => entry.Action == ExecutionService.RecordAuditAction);
                Assert.Equal(("User", "Succeeded", "Ticket", ticket.Id, ticket.Id.ToString(), TimeSpan.Zero),
                    (audit.ActorType, audit.Result, audit.ObjectType, audit.ObjectId, audit.Target, audit.CreatedAt.Offset));
            }

            Assert.Equal(1, await fixture.PlatformAudits(ExecutionService.RecordAuditAction, "Succeeded"));
            Assert.Equal(1, await fixture.PlatformAudits(ExecutionService.RecordAuditAction, "Rejected"));
            Assert.Equal(1, await fixture.PlatformAudits(ExecutionService.RecordAuditAction, "Denied"));
        });
    }

    private static RecordExecutionRequest Request(byte[] version) => new(
        "Advies is passend voor dit account.", "AccountBlocked", "Account geblokkeerd en sessies beeindigd.",
        "j.jansen@klant.nl", DateTimeOffset.UtcNow.AddSeconds(-1), "Aanmelden is niet meer mogelijk.", "CHG-1234",
        Convert.ToBase64String(version));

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
        public ExecutionService Service { get; } = services.GetRequiredService<ExecutionService>();
        private ClassificationService Classification { get; } = services.GetRequiredService<ClassificationService>();

        // US-06 with the demo SLA policy, so a ticket always has a deadline to assign against.
        private TicketWorkflow Tickets()
        {
            var policies = new SlaPolicyCatalog(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Demo:Enabled"] = "true" }).Build());
            return new TicketWorkflow(platform, Factory, services.GetRequiredService<SocService>(), policies,
                new TicketAssignmentService(platform, Factory));
        }

        public Task<int> PlatformAudits(string action, string result) =>
            platform.Audit.AsNoTracking().CountAsync(entry => entry.Action == action && entry.Result == result);

        public async Task<ResearchCase> TicketOf(TenantFixture tenant, Guid alertId)
        {
            await using var db = Factory.Open(tenant.Tenant);
            return await db.Alerts.AsNoTracking().Where(item => item.Id == alertId)
                .Select(item => item.Case!).SingleAsync();
        }

        public async Task Touch(TenantFixture tenant, Guid ticketId)
        {
            await using var db = Factory.Open(tenant.Tenant);
            var ticket = await db.Cases.SingleAsync(item => item.Id == ticketId);
            ticket.Title += " (bijgewerkt)";
            await db.SaveChangesAsync();
        }

        public async Task SetTicket(TenantFixture tenant, Guid ticketId, TicketStatus status, AppUser owner)
        {
            await using var db = Factory.Open(tenant.Tenant);
            var ticket = await db.Cases.SingleAsync(item => item.Id == ticketId);
            (ticket.Status, ticket.OwnerId, ticket.Owner) = (status, owner.Id, owner.UserName);
            await db.SaveChangesAsync();
        }

        public async Task Deactivate(AppUser user)
        {
            var stored = await platform.Users.SingleAsync(item => item.Id == user.Id);
            stored.IsActive = false;
            await platform.SaveChangesAsync();
        }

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

        // The state after intake (US-37): an open ticket and the alert in PendingReview, both owned by the analyst.
        // Replace with the real intake once US-37 is merged.
        private async Task<Alert> Intake(TenantFixture tenant, AppUser analyst)
        {
            await using var db = Factory.Open(tenant.Tenant);
            var ticket = new ResearchCase
            {
                ScopeId = tenant.ScopeId,
                Number = $"TKT-{Guid.NewGuid():N}",
                Title = "Verdachte uitvoering",
                Status = TicketStatus.Open,
                OwnerId = analyst.Id,
                Owner = analyst.Name
            };
            var alert = new Alert
            {
                ScopeId = tenant.ScopeId,
                Number = $"ALT-{Guid.NewGuid():N}",
                Title = "Verdachte uitvoering",
                Description = "Onbekend proces gestart.",
                Source = "Defender",
                CaseId = ticket.Id,
                Status = AlertStatus.PendingReview,
                OwnerId = analyst.Id,
                Owner = analyst.Name
            };
            db.Cases.Add(ticket);
            db.Alerts.Add(alert);
            await db.SaveChangesAsync();
            return alert;
        }

        // US-07: the analyst classifies a confirmed incident and hands it over to the coordinator.
        public async Task<Alert> Handover(TenantFixture tenant, AppUser analyst, AppUser coordinator)
        {
            var alert = await Intake(tenant, analyst);
            var classified = await Classification.Classify(analyst, tenant.Tenant.Id, alert.Id, new ClassifyAlertRequest(
                TriageOutcomes.ConfirmedIncident, "UnauthorizedAccess", "High", "Significant",
                "Aanmelding vanaf een onbekend land.", "Bevestigd door de gebruiker.", Convert.ToBase64String(alert.RowVersion)));
            await Classification.Handover(analyst, tenant.Tenant.Id, alert.Id, new HandoverToCoordinatorRequest(
                coordinator.Id, "Blokkeer het account.", classified.AlertRowVersion, classified.TicketRowVersion));
            return alert;
        }

        // US-06: the coordinator assigns the ticket to the System Owner, which puts it under investigation.
        public async Task<Alert> Assigned(TenantFixture tenant, AppUser analyst, AppUser coordinator, AppUser owner)
        {
            var alert = await Handover(tenant, analyst, coordinator);
            var tickets = Tickets();
            var options = await tickets.OptionsAsync(coordinator, tenant.Tenant.Id, alert.Id);
            Assert.NotNull(options);
            var assigned = await tickets.AssignAsync(coordinator, tenant.Tenant.Id, alert.Id,
                new TicketAssignmentRequest(owner.Id, "High", options!.RowVersion, null, null));
            Assert.Equal(TicketStatus.UnderInvestigation, assigned.Status);
            return alert;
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
        registrations.AddScoped<ExecutionService>();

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
