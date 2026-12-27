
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

public sealed class TicketIntakeTests
{
    private const string OriginalPayload =
        "{\"title\":\"Phishingmelding\",\"severity\":\"Moderate\"}";

    [Fact]
    public void CheckCurrent_AcceptsExpectedStatusAndOwner()
    {
        var ownerId = Guid.NewGuid();

        WorkflowTransitionService.CheckCurrent(
            TicketStatus.Open,
            TicketStatus.Open,
            ownerId,
            ownerId);
    }

    [Fact]
    public void CheckCurrent_RejectsInvalidStatus()
    {
        var exception = Assert.Throws<SocException>(() =>
            WorkflowTransitionService.CheckCurrent(
                TicketStatus.Closed,
                TicketStatus.Open,
                null,
                null));

        Assert.Equal(409, exception.Status);
    }

    [Fact]
    public void CheckCurrent_RejectsInvalidOwner()
    {
        var exception = Assert.Throws<SocException>(() =>
            WorkflowTransitionService.CheckCurrent(
                TicketStatus.Open,
                TicketStatus.Open,
                Guid.NewGuid(),
                Guid.NewGuid()));

        Assert.Equal(409, exception.Status);
    }

    [SqlServerFact]
    public async Task Register_CreatesUniqueTicketsAndPreservesAlert()
    {
        await RunAsync(async fixture =>
        {
            var tenant = await fixture.CreateTenant("Atlas");
            var officer = await fixture.CreateUser(
                SocRoles.TicketIntakeOfficer, tenant);

            var first = await fixture.CreateAlert(tenant);
            var second = await fixture.CreateAlert(tenant);

            var firstRequest = new RegisterTicketRequest(
                first.Title,
                first.Description,
                Convert.ToBase64String(first.RowVersion));

            var firstResult = await fixture.Intake.RegisterAsync(
                officer, tenant.Tenant.Id, first.Id, firstRequest);

            var secondResult = await fixture.Intake.RegisterAsync(
                officer,
                tenant.Tenant.Id,
                second.Id,
                new RegisterTicketRequest(
                    second.Title,
                    second.Description,
                    Convert.ToBase64String(second.RowVersion)));

            Assert.NotEqual(firstResult.TicketId, secondResult.TicketId);
            Assert.NotEqual(
                firstResult.TicketNumber,
                secondResult.TicketNumber);

            Assert.Equal(first.Id, firstResult.AlertId);
            Assert.Equal(first.CreatedAt, firstResult.ReceivedAt);
            Assert.Equal(first.Source, firstResult.Source);
            Assert.Equal(first.Title, firstResult.Title);
            Assert.Equal(first.Description, firstResult.Description);
            Assert.Equal("Open", firstResult.TicketStatus);
            Assert.Equal("New", firstResult.AlertStatus);
            Assert.Equal<Guid?>(officer.Id, firstResult.OwnerId);

            await RejectAsync(409, () =>
                fixture.Intake.RegisterAsync(
                    officer, tenant.Tenant.Id, first.Id, firstRequest));

            await using var db = fixture.Factory.Open(tenant.Tenant);

            var storedAlert = await db.Alerts
                .AsNoTracking()
                .SingleAsync(alert => alert.Id == first.Id);

            var storedTicket = await db.Cases
                .AsNoTracking()
                .SingleAsync(ticket => ticket.Id == firstResult.TicketId);

            Assert.Equal(OriginalPayload, storedAlert.RawPayload);
            Assert.Equal<Guid?>(storedTicket.Id, storedAlert.CaseId);
            Assert.Equal(tenant.ScopeId, storedTicket.ScopeId);
            Assert.Equal(firstResult.RegisteredAt, storedTicket.CreatedAt);

            Assert.Null(storedTicket.Priority);
            Assert.Null(storedTicket.Deadline);
            Assert.Null(storedAlert.OwnerId);

            Assert.Equal(2, await db.Cases.CountAsync());
            Assert.Equal(2, await db.CaseEvents.CountAsync());

            Assert.Equal(2, await db.Audit.CountAsync(entry =>
                entry.Action == TicketIntakeService.RegistrationAuditAction));

            Assert.True(await db.Audit.AnyAsync(entry =>
                entry.Action == TicketIntakeService.RegistrationAuditAction &&
                entry.ScopeId == tenant.ScopeId &&
                entry.Actor == officer.Id.ToString() &&
                entry.Target == storedTicket.Id.ToString()));
        });
    }

    [SqlServerFact]
    public async Task Register_RejectsUnauthorizedUsersAndInvalidVersion()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var delta = await fixture.CreateTenant("Delta");

            var officer = await fixture.CreateUser(
                SocRoles.TicketIntakeOfficer, atlas);

            var analyst = await fixture.CreateUser(
                SocRoles.Analist, atlas);

            var otherOfficer = await fixture.CreateUser(
                SocRoles.TicketIntakeOfficer, delta);

            var alert = await fixture.CreateAlert(atlas);

            var request = new RegisterTicketRequest(
                alert.Title,
                alert.Description,
                Convert.ToBase64String(alert.RowVersion));

            await RejectAsync(403, () =>
                fixture.Intake.RegisterAsync(
                    analyst, atlas.Tenant.Id, alert.Id, request));

            await RejectAsync(403, () =>
                fixture.Intake.RegisterAsync(
                    otherOfficer, atlas.Tenant.Id, alert.Id, request));

            await RejectAsync(409, () =>
                fixture.Intake.RegisterAsync(
                    officer,
                    atlas.Tenant.Id,
                    alert.Id,
                    request with
                    {
                        AlertRowVersion = StaleVersion(alert.RowVersion)
                    }));

            await RejectAsync(400, () =>
                fixture.Intake.RegisterAsync(
                    officer,
                    atlas.Tenant.Id,
                    alert.Id,
                    request with
                    {
                        Title = ""
                    }));

            await using var db = fixture.Factory.Open(atlas.Tenant);

            Assert.Empty(await db.Cases.ToListAsync());
            Assert.Empty(await db.CaseEvents.ToListAsync());
            Assert.Empty(await db.Audit.ToListAsync());

            var storedAlert = await db.Alerts
                .AsNoTracking()
                .SingleAsync(item => item.Id == alert.Id);

            Assert.Null(storedAlert.CaseId);
            Assert.Null(storedAlert.OwnerId);
            Assert.Equal(AlertStatus.New, storedAlert.Status);
        });
    }

    [SqlServerFact]
    public async Task Register_RejectsAlertOutsideAssignedScope()
    {
        await RunAsync(async fixture =>
        {
            var tenant = await fixture.CreateTenant("Atlas");

            var otherScope = new Scope
            {
                TenantId = tenant.Tenant.Id,
                Name = "Andere scope"
            };

            fixture.Platform.Scopes.Add(otherScope);
            await fixture.Platform.SaveChangesAsync();

            var officer = await fixture.CreateUser(
                SocRoles.TicketIntakeOfficer, tenant);

            var alert = await fixture.CreateAlert(
                new TenantFixture(tenant.Tenant, otherScope.Id));

            await RejectAsync(404, () =>
                fixture.Intake.RegisterAsync(
                    officer,
                    tenant.Tenant.Id,
                    alert.Id,
                    new RegisterTicketRequest(
                        alert.Title,
                        alert.Description,
                        Convert.ToBase64String(alert.RowVersion))));

            var intake = await fixture.Intake.ListAsync(
                officer, tenant.Tenant.Id);

            Assert.Empty(intake.Items);

            await using var db = fixture.Factory.Open(tenant.Tenant);

            Assert.Empty(await db.Cases.ToListAsync());

            Assert.Null((await db.Alerts.SingleAsync(
                item => item.Id == alert.Id)).CaseId);
        });
    }

    [SqlServerFact]
    public async Task Handover_AssignsAnalystAndPreservesHistoryAndAudit()
    {
        await RunAsync(async fixture =>
        {
            var tenant = await fixture.CreateTenant("Atlas");

            var officer = await fixture.CreateUser(
                SocRoles.TicketIntakeOfficer, tenant);

            var analyst = await fixture.CreateUser(
                SocRoles.Analist, tenant);

            var colleague = await fixture.CreateUser(
                SocRoles.Analist, tenant);

            var alert = await fixture.CreateAlert(tenant);

            var registered = await fixture.Intake.RegisterAsync(
                officer,
                tenant.Tenant.Id,
                alert.Id,
                new RegisterTicketRequest(
                    alert.Title,
                    alert.Description,
                    Convert.ToBase64String(alert.RowVersion)));

            var analysts = await fixture.Intake.GetAnalystsAsync(
                officer, tenant.Tenant.Id, alert.Id);

            Assert.Contains(analysts, item => item.Id == analyst.Id);
            Assert.DoesNotContain(analysts, item => item.Id == officer.Id);

            const string explanation =
                "Phishingmelding doorgezet voor verdere analyse.";

            var result = await fixture.Intake.HandoverAsync(
                officer,
                tenant.Tenant.Id,
                alert.Id,
                new HandoverTicketRequest(
                    analyst.Id,
                    explanation,
                    registered.AlertRowVersion,
                    registered.TicketRowVersion));

            Assert.Equal("PendingReview", result.AlertStatus);
            Assert.Equal("Open", result.TicketStatus);
            Assert.Equal<Guid?>(analyst.Id, result.OwnerId);
            Assert.Equal(registered.TicketId, result.TicketId);

            var intake = await fixture.Intake.ListAsync(
                officer, tenant.Tenant.Id);

            Assert.Empty(intake.Items);

            var detail = await fixture.WorkQueue.Detail(
                analyst, tenant.Tenant.Id, alert.Id);

            Assert.NotNull(detail.Ticket);
            Assert.Equal(registered.TicketId, detail.Ticket!.Id);
            Assert.Equal<Guid?>(analyst.Id, detail.Ticket.OwnerId);
            Assert.Equal(OriginalPayload, detail.Original);

            Assert.Contains(detail.History, entry =>
                entry.Text.Contains(explanation));

            await RejectAsync(404, () =>
                fixture.WorkQueue.Detail(
                    colleague, tenant.Tenant.Id, alert.Id));

            await using var db = fixture.Factory.Open(tenant.Tenant);

            var storedAlert = await db.Alerts
                .AsNoTracking()
                .SingleAsync(item => item.Id == alert.Id);

            Assert.Equal(AlertStatus.PendingReview, storedAlert.Status);
            Assert.Equal<Guid?>(analyst.Id, storedAlert.OwnerId);

            var history = await db.CaseEvents
                .AsNoTracking()
                .Where(entry => entry.CaseId == result.TicketId)
                .ToListAsync();

            Assert.Equal(2, history.Count);

            Assert.Contains(history, entry =>
                entry.Kind == "Registration");

            Assert.Contains(history, entry =>
                entry.Kind == "Handover" &&
                entry.Actor == officer.Id.ToString() &&
                entry.Text.Contains(explanation));

            var audit = await db.Audit
                .AsNoTracking()
                .Where(entry =>
                    entry.Target == result.TicketId.ToString() &&
                    (entry.Action == TicketIntakeService.RegistrationAuditAction ||
                     entry.Action == TicketIntakeService.HandoverAuditAction))
                .ToListAsync();

            Assert.Equal(2, audit.Count);

            Assert.All(audit, entry =>
            {
                Assert.Equal(tenant.ScopeId, entry.ScopeId);
                Assert.Equal(officer.Id.ToString(), entry.Actor);
            });

            Assert.Contains(audit, entry =>
                entry.Action == TicketIntakeService.HandoverAuditAction);
        });
    }

    [SqlServerFact]
    public async Task Handover_RejectsInvalidRequestsWithoutChangingTicket()
    {
        await RunAsync(async fixture =>
        {
            var atlas = await fixture.CreateTenant("Atlas");
            var delta = await fixture.CreateTenant("Delta");

            var officer = await fixture.CreateUser(
                SocRoles.TicketIntakeOfficer, atlas);

            var otherOfficer = await fixture.CreateUser(
                SocRoles.TicketIntakeOfficer, atlas);

            var analyst = await fixture.CreateUser(
                SocRoles.Analist, atlas);

            var foreignAnalyst = await fixture.CreateUser(
                SocRoles.Analist, delta);

            var alert = await fixture.CreateAlert(atlas);

            var registered = await fixture.Intake.RegisterAsync(
                officer,
                atlas.Tenant.Id,
                alert.Id,
                new RegisterTicketRequest(
                    alert.Title,
                    alert.Description,
                    Convert.ToBase64String(alert.RowVersion)));

            var request = new HandoverTicketRequest(
                analyst.Id,
                "Doorgezet voor analyse.",
                registered.AlertRowVersion,
                registered.TicketRowVersion);

            await RejectAsync(400, () =>
                fixture.Intake.HandoverAsync(
                    officer,
                    atlas.Tenant.Id,
                    alert.Id,
                    request with
                    {
                        Explanation = ""
                    }));

            await RejectAsync(400, () =>
                fixture.Intake.HandoverAsync(
                    officer,
                    atlas.Tenant.Id,
                    alert.Id,
                    request with
                    {
                        AnalystId = officer.Id
                    }));

            await RejectAsync(403, () =>
                fixture.Intake.HandoverAsync(
                    officer,
                    atlas.Tenant.Id,
                    alert.Id,
                    request with
                    {
                        AnalystId = foreignAnalyst.Id
                    }));

            await RejectAsync(403, () =>
                fixture.Intake.HandoverAsync(
                    officer,
                    atlas.Tenant.Id,
                    alert.Id,
                    request with
                    {
                        AnalystId = otherOfficer.Id
                    }));

            await RejectAsync(409, () =>
                fixture.Intake.HandoverAsync(
                    otherOfficer, atlas.Tenant.Id, alert.Id, request));

            await RejectAsync(403, () =>
                fixture.Intake.HandoverAsync(
                    analyst, atlas.Tenant.Id, alert.Id, request));

            await RejectAsync(409, () =>
                fixture.Intake.HandoverAsync(
                    officer,
                    atlas.Tenant.Id,
                    alert.Id,
                    request with
                    {
                        TicketRowVersion = StaleVersion(
                            Convert.FromBase64String(
                                registered.TicketRowVersion))
                    }));

            await using var db = fixture.Factory.Open(atlas.Tenant);

            var storedTicket = await db.Cases
                .AsNoTracking()
                .SingleAsync(ticket => ticket.Id == registered.TicketId);

            var storedAlert = await db.Alerts
                .AsNoTracking()
                .SingleAsync(item => item.Id == alert.Id);

            Assert.Equal<Guid?>(officer.Id, storedTicket.OwnerId);
            Assert.Equal(TicketStatus.Open, storedTicket.Status);
            Assert.Equal(AlertStatus.New, storedAlert.Status);
            Assert.Null(storedAlert.OwnerId);

            Assert.Equal(1, await db.CaseEvents.CountAsync());

            Assert.False(await db.Audit.AnyAsync(entry =>
                entry.Action == TicketIntakeService.HandoverAuditAction));
        });
    }

    private static async Task RejectAsync(
        int expectedStatus,
        Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<SocException>(action);
        Assert.Equal(expectedStatus, exception.Status);
    }

    private static string StaleVersion(byte[] version)
    {
        var stale = version.ToArray();
        stale[0] ^= 1;

        return Convert.ToBase64String(stale);
    }

    private sealed record TenantFixture(
        Tenant Tenant,
        Guid ScopeId);

    private sealed class Fixture(
        IServiceProvider services,
        AppUser administrator)
    {
        public SocDbContext Platform
        {
            get;
        } =
            services.GetRequiredService<SocDbContext>();

        public TenantDbFactory Factory
        {
            get;
        } =
            services.GetRequiredService<TenantDbFactory>();

        public TicketIntakeService Intake
        {
            get;
        } =
            services.GetRequiredService<TicketIntakeService>();

        public WorkQueueService WorkQueue
        {
            get;
        } =
            services.GetRequiredService<WorkQueueService>();

        public async Task<TenantFixture> CreateTenant(string name)
        {
            var tenant = await services
                .GetRequiredService<OrganizationService>()
                .CreateOrganization(
                    administrator,
                    new CreateOrganizationRequest { Name = name });

            var scope = await Platform.Scopes.SingleAsync(
                item => item.TenantId == tenant.Id);

            return new TenantFixture(tenant, scope.Id);
        }

        public async Task<AppUser> CreateUser(
            string role,
            TenantFixture tenant)
        {
            var email = $"{Guid.NewGuid():N}@example.test";

            var user = new AppUser
            {
                Id = Guid.NewGuid(),
                Name = role,
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                Role = role,
                IsActive = true
            };

            var result = await services
                .GetRequiredService<UserManager<AppUser>>()
                .CreateAsync(user);

            Assert.True(
                result.Succeeded,
                string.Join(" ", result.Errors.Select(error =>
                    error.Description)));

            Platform.Assignments.Add(new RoleAssignment
            {
                UserId = user.Id,
                TenantId = tenant.Tenant.Id,
                ScopeId = tenant.ScopeId
            });

            await Platform.SaveChangesAsync();

            return user;
        }

        public async Task<Alert> CreateAlert(TenantFixture tenant)
        {
            await using var db = Factory.Open(tenant.Tenant);

            var alert = new Alert
            {
                ScopeId = tenant.ScopeId,
                Number = $"ALT-{Guid.NewGuid():N}",
                Title = "Phishingmelding",
                Description = "Verdachte e-mail ontvangen.",
                Source = "Defender",
                RawPayload = OriginalPayload,
                Status = AlertStatus.New,
                CreatedAt = DateTimeOffset.UtcNow
            };

            db.Alerts.Add(alert);

            await db.SaveChangesAsync();

            return alert;
        }
    }

    private static async Task RunAsync(Func<Fixture, Task> test)
    {
        var connectionString =
            SqlServerTestDatabase.CreateConnectionString();

        var registrations = new ServiceCollection();

        registrations.AddLogging();

        registrations.AddSingleton<IConfiguration>(
            new ConfigurationBuilder().Build());

        registrations.AddDataProtection()
            .UseEphemeralDataProtectionProvider();

        registrations.AddDbContext<SocDbContext>(
            options => options.UseSqlServer(connectionString));

        registrations.AddSingleton(
            new TenantDbFactory(connectionString));

        registrations.AddSingleton<TimeProvider>(TimeProvider.System);

        registrations.AddIdentityCore<AppUser>(
                options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<SocDbContext>();

        registrations.AddScoped<IUserStore<AppUser>, ProtectedUserStore>();

        registrations.AddScoped<SocService>();
        registrations.AddScoped<OrganizationService>();
        registrations.AddScoped<WorkQueueService>();
        registrations.AddScoped<WorkflowTransitionService>();
        registrations.AddScoped<TicketIntakeService>();

        await using var services = registrations.BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<SocDbContext>();

        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(database);

            var administrator = new AppUser
            {
                Id = Guid.NewGuid(),
                Name = "Intake beheerder",
                UserName = "intake-admin@example.test",
                Email = "intake-admin@example.test",
                EmailConfirmed = true,
                Role = SocRoles.Beheerder,
                IsActive = true
            };

            var result = await scope.ServiceProvider
                .GetRequiredService<UserManager<AppUser>>()
                .CreateAsync(administrator);

            Assert.True(result.Succeeded);

            await test(new Fixture(
                scope.ServiceProvider,
                administrator));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }
}
