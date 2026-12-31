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

public sealed class WorkQueueTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(SocRoles.Analist, WorkQueueView.Own)]
    [InlineData(SocRoles.SeniorAnalist, WorkQueueView.Scope)]
    [InlineData(SocRoles.SecurityCoordinator, WorkQueueView.Scope)]
    [InlineData(SocRoles.SocTeamleider, WorkQueueView.Scope)]
    [InlineData(SocRoles.Beheerder, WorkQueueView.None)]
    [InlineData(SocRoles.Klant, WorkQueueView.None)]
    [InlineData(SocRoles.Accountmanager, WorkQueueView.None)]
    [InlineData(SocRoles.TicketIntakeOfficer, WorkQueueView.None)]
    [InlineData(SocRoles.SystemOwner, WorkQueueView.AssignedTickets)]
    [InlineData("Onbekend", WorkQueueView.None)]
    public void ViewFor_MapsEveryRole(string role, WorkQueueView expected)
    {
        Assert.Equal(expected, RolePolicy.WorkQueueViewFor(role));
        Assert.Equal(expected, WorkQueueService.ViewFor(role));
    }

    [Fact]
    public void ViewFor_CoversTheWholeRoleCatalog()
    {
        var scopeOrOwn = SocRoles.All.Where(role => RolePolicy.WorkQueueViewFor(role) != WorkQueueView.None);
        Assert.Equal(
            new[] { SocRoles.Analist, SocRoles.SeniorAnalist, SocRoles.SecurityCoordinator, SocRoles.SocTeamleider, SocRoles.SystemOwner }.Order(),
            scopeOrOwn.Order());
    }

    [SqlServerFact]
    public async Task Query_RolesWithoutWorkQueue_AreForbidden()
    {
        await RunAsync(async fixture =>
        {
            var tenant = await fixture.Tenant("Noord");
            foreach (string role in SocRoles.All.Where(role => role != SocRoles.Beheerder &&
                RolePolicy.WorkQueueViewFor(role) == WorkQueueView.None))
            {
                var user = await fixture.User(role, tenant);
                var exception = await Assert.ThrowsAsync<SocException>(
                    () => fixture.Service.Query(user, new WorkQueueQuery()));
                Assert.Equal(403, exception.Status);
            }
            Assert.Equal(403, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Query(fixture.Admin, new WorkQueueQuery()))).Status);
        });
    }

    [SqlServerFact]
    public async Task QueryAndDetail_KeepOwnAndFullVisibilitySeparateByScope()
    {
        await RunAsync(async fixture =>
        {
            var own = await fixture.Tenant("Noord");
            var full = await fixture.AddScope(own, "Tweede scope");
            var otherCustomer = await fixture.Tenant("Zuid");
            var user = await fixture.User(SocRoles.Analist, own);
            fixture.Platform.Assignments.AddRange(
                new RoleAssignment { UserId = user.Id, TenantId = full.Tenant.Id, ScopeId = full.ScopeId, Role = SocRoles.SeniorAnalist },
                new RoleAssignment { UserId = user.Id, TenantId = otherCustomer.Tenant.Id, ScopeId = otherCustomer.ScopeId, Role = SocRoles.Accountmanager });
            await fixture.Platform.SaveChangesAsync();

            var hidden = NewAlert(own, "HIDDEN", T0);
            var visible = NewAlert(full, "FULL", T0);
            await fixture.Seed(own, database => database.Alerts.AddRange(hidden, visible,
                NewAlert(own, "OWN", T0, owner: user.Id)));
            await fixture.Seed(otherCustomer, database => database.Alerts.Add(NewAlert(otherCustomer, "FOREIGN", T0, owner: user.Id)));

            var page = await fixture.Service.Query(user, new WorkQueueQuery());
            Assert.Equal(["FULL", "OWN"], page.Items.Select(item => item.Number).Order());
            Assert.Equal("FULL", (await fixture.Service.Detail(user, full.Tenant.Id, visible.Id)).Item.Number);
            Assert.Equal(404, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Detail(user, own.Tenant.Id, hidden.Id))).Status);
            Assert.Equal(403, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Query(user, new WorkQueueQuery { OrganizationId = otherCustomer.Tenant.Id }))).Status);
        });
    }

    [Fact]
    public void Validate_UsesOpenNewestFirstPageByDefault()
    {
        var filter = WorkQueueService.Validate(new WorkQueueQuery());

        Assert.Null(filter.Status);
        Assert.Null(filter.Priority);
        Assert.Equal(WorkQueueSort.Oldest, filter.Sort);
        Assert.Equal(1, filter.Page);
        Assert.Equal(WorkQueueLimits.DefaultPageSize, filter.PageSize);
    }

    [Fact]
    public void Validate_ParsesKnownValues()
    {
        var filter = WorkQueueService.Validate(new WorkQueueQuery
        {
            Status = "UnderReview",
            Priority = "High",
            Sort = "priority",
            From = T0,
            To = T0,
            Page = 2,
            PageSize = WorkQueueLimits.MaxPageSize
        });

        Assert.Equal(AlertStatus.UnderReview, filter.Status);
        Assert.Equal(PriorityLevel.High, filter.Priority);
        Assert.Equal(WorkQueueSort.Priority, filter.Sort);
        Assert.Equal(2, filter.Page);
    }

    public static TheoryData<WorkQueueQuery> InvalidQueries => new()
    {
        new WorkQueueQuery { Status = "Open" },
        new WorkQueueQuery { Status = "new" },
        new WorkQueueQuery { Status = "1" },
        new WorkQueueQuery { Priority = "Critical" },
        new WorkQueueQuery { Priority = "3" },
        new WorkQueueQuery { Sort = "severity" },
        new WorkQueueQuery { From = T0.AddDays(1), To = T0 },
        new WorkQueueQuery { Page = 0 },
        new WorkQueueQuery { Page = 401, PageSize = 25 },
        new WorkQueueQuery { Page = 101, PageSize = 100 },
        new WorkQueueQuery { PageSize = 0 },
        new WorkQueueQuery { PageSize = WorkQueueLimits.MaxPageSize + 1 }
    };

    [Theory]
    [MemberData(nameof(InvalidQueries))]
    public void Validate_RejectsInvalidInputWith400(WorkQueueQuery query)
    {
        var exception = Assert.Throws<SocException>(() => WorkQueueService.Validate(query));
        Assert.Equal(400, exception.Status);
    }

    [Theory]
    [InlineData(400, 25)]
    [InlineData(100, 100)]
    [InlineData(10_000, 1)]
    public void Validate_AcceptsPagesUpToTheResultWindow(int page, int pageSize)
    {
        var filter = WorkQueueService.Validate(new WorkQueueQuery { Page = page, PageSize = pageSize });
        Assert.Equal(page, filter.Page);
    }

    [Fact]
    public void Responsible_FollowsTheLeadingEntity()
    {
        Guid alertOwner = Guid.NewGuid(), ticketOwner = Guid.NewGuid(), investigator = Guid.NewGuid(), ticket = Guid.NewGuid();

        Assert.Equal((alertOwner, "Alert"), WorkQueueService.Responsible(alertOwner, null, null, null));
        Assert.Equal(((Guid?)null, "Alert"), WorkQueueService.Responsible(null, null, null, null));
        Assert.Equal((ticketOwner, "Ticket"), WorkQueueService.Responsible(alertOwner, ticket, ticketOwner, null));
        Assert.Equal(((Guid?)null, "Ticket"), WorkQueueService.Responsible(alertOwner, ticket, null, null));
        Assert.Equal((investigator, "Investigation"), WorkQueueService.Responsible(alertOwner, ticket, ticketOwner, investigator));
    }

    [SqlServerFact]
    public async Task Analyst_SeesOnlyOwnAssignedWork()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var analyst = await fixture.User(SocRoles.Analist, north);
            var colleague = await fixture.User(SocRoles.Analist, north);

            await fixture.Seed(north, db =>
            {
                var ownCase = NewCase(north, analyst.Id, null);
                var investigatedCase = NewCase(north, colleague.Id, analyst.Id);
                db.Cases.AddRange(ownCase, investigatedCase);
                db.Investigations.Add(investigatedCase.Investigation!);
                db.Alerts.AddRange(
                    NewAlert(north, "A-OWN", T0, owner: analyst.Id),
                    NewAlert(north, "A-CASE", T0.AddMinutes(1), ticket: ownCase),
                    NewAlert(north, "A-INV", T0.AddMinutes(2), ticket: investigatedCase),
                    NewAlert(north, "A-OTHER", T0.AddMinutes(3), owner: colleague.Id),
                    NewAlert(north, "A-FREE", T0.AddMinutes(4)));
            });

            var result = await fixture.Service.Query(analyst, new WorkQueueQuery());

            Assert.Equal(["A-OWN", "A-CASE", "A-INV"], result.Items.Select(item => item.Number));
            Assert.Equal(3, result.TotalCount);
        });
    }

    [SqlServerFact]
    public async Task SystemOwnerSeesOnlyTheirAssignedTicketsAndNoRawPayload()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");
            var owner = await fixture.User(SocRoles.SystemOwner, north);
            var colleague = await fixture.User(SocRoles.SystemOwner, north);
            var ownTicket = NewCase(north, owner.Id, null);
            var otherTicket = NewCase(north, colleague.Id, null);
            var foreignTicket = NewCase(south, owner.Id, null);
            var own = NewAlert(north, "OWN", T0, ticket: ownTicket);
            own.RawPayload = "private source payload";
            own.History.Add(new AlertEvent { Text = "Private alert history" });
            var unrelated = NewAlert(north, "OTHER", T0.AddMinutes(1), ticket: otherTicket);
            var unlinked = NewAlert(north, "ALERT", T0.AddMinutes(2), owner: owner.Id);
            var foreign = NewAlert(south, "FOREIGN", T0, ticket: foreignTicket);
            await fixture.Seed(north, context =>
            {
                context.Cases.AddRange(ownTicket, otherTicket);
                context.Alerts.AddRange(own, unrelated, unlinked);
                context.CaseEvents.Add(new CaseEvent { CaseId = ownTicket.Id, ScopeId = north.ScopeId, Text = "Private ticket history" });
            });
            await fixture.Seed(south, context =>
            {
                context.Cases.Add(foreignTicket);
                context.Alerts.Add(foreign);
            });

            var queue = await fixture.Service.Query(owner, new WorkQueueQuery());
            Assert.Equal(own.Id, Assert.Single(queue.Items).Id);
            Assert.Null(queue.Items.Single().Title);
            Assert.Null(queue.Items.Single().Source);
            var restricted = await fixture.Service.Detail(owner, north.Tenant.Id, own.Id);
            Assert.True(restricted.Restricted);
            Assert.Empty(restricted.History);
            Assert.Null(restricted.Original);
            Assert.Null(restricted.Description);
            Assert.Null(restricted.Classification);
            Assert.Null(restricted.Ticket!.Title);
            Assert.Equal(404, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Detail(owner, north.Tenant.Id, unrelated.Id))).Status);
            Assert.Equal(404, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Detail(owner, south.Tenant.Id, foreign.Id))).Status);

            // The assignment alone grants nothing once the role is revoked.
            await fixture.Platform.Assignments.Where(grant => grant.UserId == owner.Id).ExecuteDeleteAsync();
            Assert.Equal(403, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Query(owner, new WorkQueueQuery()))).Status);
            Assert.Equal(403, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Detail(owner, north.Tenant.Id, own.Id))).Status);
        });
    }

    [SqlServerFact]
    public async Task AnalystAndOwner_ApplyRestrictionsPerObjectAndScope()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("North");
            var other = await fixture.AddScope(north, "Other");
            var user = await fixture.User(SocRoles.Analist, north, other);
            var colleague = await fixture.User(SocRoles.Analist, north);
            fixture.Platform.Assignments.Add(new RoleAssignment
            {
                UserId = user.Id,
                TenantId = north.Tenant.Id,
                ScopeId = north.ScopeId,
                Role = SocRoles.SystemOwner
            });
            await fixture.Platform.SaveChangesAsync();
            var ticket = NewCase(north, user.Id, colleague.Id);
            var hiddenTicket = NewCase(other, user.Id, colleague.Id);
            var limited = NewAlert(north, "LIMITED", T0, ticket: ticket);
            var full = NewAlert(north, "FULL", T0, owner: user.Id);
            var hidden = NewAlert(other, "HIDDEN", T0, ticket: hiddenTicket);
            await fixture.Seed(north, db =>
            {
                db.Cases.AddRange(ticket, hiddenTicket);
                db.Alerts.AddRange(full, limited, hidden);
            });
            var items = (await fixture.Service.Query(user, new WorkQueueQuery())).Items;
            Assert.Equal(["FULL", "LIMITED"], items.Select(item => item.Number).Order());
            Assert.Null(items.Single(item => item.Id == limited.Id).Source);
            Assert.True((await fixture.Service.Detail(user, north.Tenant.Id, limited.Id)).Restricted);
            Assert.False((await fixture.Service.Detail(user, north.Tenant.Id, full.Id)).Restricted);
            Assert.Equal(404, (await Assert.ThrowsAsync<SocException>(
                () => fixture.Service.Detail(user, north.Tenant.Id, hidden.Id))).Status);
        });
    }

    [SqlServerFact]
    public async Task AssignsWithConfiguredDeadlineAndReportsBothMeasurementsWithinTheAuthorizedTenant()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");
            var coordinator = await fixture.User(SocRoles.SecurityCoordinator, north);
            var teamLead = await fixture.User(SocRoles.SocTeamleider, north);
            var owner = await fixture.User(SocRoles.SystemOwner, north);
            var ticket = NewCase(north, null, null);
            ticket.CreatedAt = T0.AddMinutes(45);
            var northAlert = NewAlert(north, "NORTH", T0, ticket: ticket);
            northAlert.FirstHandledAt = T0.AddMinutes(15);
            northAlert.Triage = "Investigate";
            northAlert.ClassifiedAt = T0.AddMinutes(15);
            northAlert.ClassificationReason = "Verder onderzoek nodig.";
            await fixture.Seed(north, db =>
            {
                db.Cases.Add(ticket);
                db.Alerts.Add(northAlert);
            });
            await fixture.Seed(south, db => db.Alerts.Add(NewAlert(south, "SOUTH", T0)));

            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Demo:Enabled"] = "true"
            }).Build();
            var policies = new SlaPolicyCatalog(config);
            var workflow = new TicketWorkflow(fixture.Platform, fixture.Factory, fixture.Core, policies,
                new TicketAssignmentService(fixture.Platform, fixture.Factory));
            var options = await workflow.OptionsAsync(coordinator, north.Tenant.Id, northAlert.Id);
            Assert.NotNull(options);
            Assert.Equal(ticket.CreatedAt.AddDays(1), options.Deadline);
            Assert.Equal(owner.Id, Assert.Single(options.Owners).Id);
            var overrideDeadline = options.Deadline.AddHours(2);
            var request = new TicketAssignmentRequest(owner.Id, "High", options.RowVersion, overrideDeadline, "Extra onderzoek");
            var result = await workflow.AssignAsync(coordinator, north.Tenant.Id, northAlert.Id, request);
            Assert.Equal(TicketStatus.UnderInvestigation, result.Status);
            Assert.Equal(overrideDeadline, result.Deadline);
            await using (var tenantDb = fixture.Factory.Open(north.Tenant))
            {
                var saved = await tenantDb.Cases.SingleAsync();
                saved.ClosedAt = options.Deadline.AddHours(1);
                saved.Status = TicketStatus.Closed;
                await tenantDb.SaveChangesAsync();
            }

            var queue = new WorkQueueService(fixture.Platform, fixture.Factory, fixture.Core, policies);
            var senior = await fixture.User(SocRoles.SeniorAnalist, north);
            var seniorQueue = await queue.Query(senior, new WorkQueueQuery { Status = "New" });
            var item = Assert.Single(seniorQueue.Items);
            Assert.Equal(northAlert.Id, item.Id);
            Assert.Equal(overrideDeadline, item.Deadline);
            Assert.Equal("Met", item.SlaStatus);

            var detail = await queue.Detail(senior, north.Tenant.Id, northAlert.Id);
            Assert.NotNull(detail.Sla);
            Assert.Equal(northAlert.FirstHandledAt, detail.Sla.Response.CompletedAt);
            Assert.Equal(options.Deadline, detail.Sla.Resolution.PolicyDeadline);
            Assert.Equal(overrideDeadline, detail.Sla.Resolution.Deadline);
            Assert.Equal(SlaMeasurementStatus.Met, detail.Sla.Resolution.Status);

            var reporting = new SlaReportingService(fixture.Core, fixture.Factory, policies);
            var reports = await reporting.QueryAsync(teamLead, null, T0, T0.AddDays(1), default);
            var report = Assert.Single(reports);
            Assert.Equal(north.Tenant.Id, report.Totals.OrganizationId);
            Assert.Equal(1, report.Totals.Response.CompletedOnTime);
            Assert.Equal(1, report.Totals.Resolution.Started);
            Assert.Equal(1, report.Totals.Resolution.CompletedOnTime);
            Assert.Equal(0, report.Totals.Resolution.CompletedLate);
            Assert.Equal(0, report.MissingPolicy);
            Assert.Equal(403, (await Assert.ThrowsAsync<SocException>(() =>
                reporting.QueryAsync(teamLead, south.Tenant.Id, T0, T0.AddDays(1), default))).Status);
        });
    }

    [SqlServerFact]
    public async Task ScopeRoles_SeeOnlyAssignedCustomers_AndForeignCustomerIsForbidden()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");
            var coordinator = await fixture.User(SocRoles.SeniorAnalist, north);

            await fixture.Seed(north, db => db.Alerts.Add(NewAlert(north, "N-1", T0)));
            await fixture.Seed(south, db => db.Alerts.Add(NewAlert(south, "S-1", T0)));

            var all = await fixture.Service.Query(coordinator, new WorkQueueQuery());
            var filtered = await fixture.Service.Query(coordinator, new WorkQueueQuery { OrganizationId = north.Tenant.Id });

            Assert.Equal(["N-1"], all.Items.Select(item => item.Number));
            Assert.Equal("Noord", Assert.Single(filtered.Items).OrganizationName);

            var exception = await Assert.ThrowsAsync<SocException>(() =>
                fixture.Service.Query(coordinator, new WorkQueueQuery { OrganizationId = south.Tenant.Id }));
            Assert.Equal(403, exception.Status);
        });
    }

    [SqlServerFact]
    public async Task Filters_CombineAndCanReturnAnEmptyResult()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var lead = await fixture.User(SocRoles.SeniorAnalist, north);

            await fixture.Seed(north, db => db.Alerts.AddRange(
                NewAlert(north, "NEW-HIGH", T0, AlertStatus.New, PriorityLevel.High),
                NewAlert(north, "NEW-LOW", T0.AddDays(1), AlertStatus.New, PriorityLevel.Low),
                NewAlert(north, "REVIEW-HIGH", T0.AddDays(2), AlertStatus.UnderReview, PriorityLevel.High),
                NewAlert(north, "RESOLVED", T0.AddDays(3), AlertStatus.Resolved, PriorityLevel.High),
                NewAlert(north, "DISMISSED", T0.AddDays(4), AlertStatus.Dismissed)));

            async Task<string[]> Numbers(WorkQueueQuery query) =>
                (await fixture.Service.Query(lead, query)).Items.Select(item => item.Number).ToArray();

            Assert.Equal(["NEW-HIGH", "NEW-LOW", "REVIEW-HIGH"], await Numbers(new WorkQueueQuery()));
            Assert.Equal(["RESOLVED"], await Numbers(new WorkQueueQuery { Status = "Resolved" }));
            Assert.Equal(["NEW-HIGH", "REVIEW-HIGH"], await Numbers(new WorkQueueQuery { Priority = "High" }));
            Assert.Equal(["NEW-HIGH"], await Numbers(new WorkQueueQuery { Status = "New", Priority = "High" }));
            Assert.Equal(["NEW-LOW", "REVIEW-HIGH"],
                await Numbers(new WorkQueueQuery { From = T0.AddDays(1), To = T0.AddDays(2) }));
            Assert.Equal(["NEW-HIGH", "REVIEW-HIGH", "NEW-LOW"],
                await Numbers(new WorkQueueQuery { Sort = "priority" }));
            Assert.Equal(["NEW-LOW"], await Numbers(new WorkQueueQuery
            {
                OrganizationId = north.Tenant.Id,
                Status = "New",
                Priority = "Low",
                From = T0.AddDays(1),
                To = T0.AddDays(1)
            }));

            var empty = await fixture.Service.Query(lead, new WorkQueueQuery { Status = "Escalated" });
            Assert.Empty(empty.Items);
            Assert.Equal(0, empty.TotalCount);
        });
    }

    [SqlServerFact]
    public async Task SortAndPagination_MergeCustomersByReceivedTime()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");
            var senior = await fixture.User(SocRoles.SeniorAnalist, north, south);

            await fixture.Seed(north, db => db.Alerts.AddRange(
                NewAlert(north, "1", T0), NewAlert(north, "3", T0.AddHours(2)), NewAlert(north, "5", T0.AddHours(4))));
            await fixture.Seed(south, db => db.Alerts.AddRange(
                NewAlert(south, "2", T0.AddHours(1)), NewAlert(south, "4", T0.AddHours(3))));

            async Task<string[]> Page(string sort, int page) =>
                (await fixture.Service.Query(senior, new WorkQueueQuery { Sort = sort, Page = page, PageSize = 2 }))
                .Items.Select(item => item.Number).ToArray();

            Assert.Equal(["5", "4"], await Page("newest", 1));
            Assert.Equal(["3", "2"], await Page("newest", 2));
            Assert.Equal(["1"], await Page("newest", 3));
            Assert.Empty(await Page("newest", 4));
            Assert.Equal(["1", "2"], await Page("oldest", 1));
            Assert.Equal(["5"], await Page("oldest", 3));

            var first = await fixture.Service.Query(senior, new WorkQueueQuery { PageSize = 2 });
            Assert.Equal(5, first.TotalCount);
            Assert.Equal(2, first.PageSize);
        });
    }

    [SqlServerFact]
    public async Task MissingValues_AreNotInvented_AndOwnerNameIsResolved()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var senior = await fixture.User(SocRoles.SeniorAnalist, north);
            var analyst = await fixture.User(SocRoles.Analist, north);

            await fixture.Seed(north, db => db.Alerts.AddRange(
                NewAlert(north, "BARE", T0, source: ""),
                NewAlert(north, "OWNED", T0.AddMinutes(1), priority: PriorityLevel.Urgent, owner: analyst.Id)));

            var items = (await fixture.Service.Query(senior, new WorkQueueQuery { Sort = "oldest" })).Items;

            var bare = items[0];
            Assert.Equal("BARE", bare.Number);
            Assert.Null(bare.Priority);
            Assert.Null(bare.Source);
            Assert.Null(bare.OwnerId);
            Assert.Null(bare.OwnerName);
            Assert.Null(bare.Deadline);
            Assert.Null(bare.SlaStatus);
            Assert.Null(bare.TicketId);
            Assert.Equal("New", bare.Status);
            Assert.Equal(T0, bare.ReceivedAt);

            var owned = items[1];
            Assert.Equal("Urgent", owned.Priority);
            Assert.Equal(analyst.Id, owned.OwnerId);
            Assert.Equal(analyst.Name, owned.OwnerName);
        });
    }

    [SqlServerFact]
    public async Task Query_IsAuditedWithoutChangingOwners()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var lead = await fixture.User(SocRoles.SeniorAnalist, north);
            var alert = NewAlert(north, "A-1", T0);

            await fixture.Seed(north, db => db.Alerts.Add(alert));
            await fixture.Service.Query(lead, new WorkQueueQuery { OrganizationId = north.Tenant.Id, Status = "New" });

            var audit = await fixture.Platform.Audit.AsNoTracking()
                .SingleAsync(row => row.Action == "Werkvoorraad geraadpleegd");
            Assert.Equal(lead.Id.ToString(), audit.Actor);
            Assert.Equal(north.Tenant.Id, audit.TenantId);
            Assert.Equal("status=New;priority=*;sort=oldest;page=1;results=1", audit.Target);

            await using var tenantDb = fixture.Factory.Open(north.Tenant);
            var stored = await tenantDb.Alerts.AsNoTracking().SingleAsync();
            Assert.Null(stored.OwnerId);
            Assert.Equal(AlertStatus.New, stored.Status);
        });
    }

    [SqlServerFact]
    public async Task Transfer_FormerResponsiblesLoseAccess_AndResponsibleFollowsLeadingEntity()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var first = await fixture.User(SocRoles.Analist, north);
            var second = await fixture.User(SocRoles.Analist, north);
            var third = await fixture.User(SocRoles.Analist, north);
            var investigator = await fixture.User(SocRoles.Analist, north);
            var alert = NewAlert(north, "A-1", T0, owner: first.Id);
            var ticket = NewCase(north, second.Id, null);

            await fixture.Seed(north, db => db.Alerts.Add(alert));

            async Task<string[]> Sees(AppUser user) =>
                (await fixture.Service.Query(user, new WorkQueueQuery())).Items.Select(item => item.Number).ToArray();

            Assert.Equal(["A-1"], await Sees(first));
            Assert.Empty(await Sees(second));

            // Linking to a ticket hands responsibility to the ticket owner.
            await fixture.Seed(north, db =>
            {
                db.Cases.Add(ticket);
                db.Alerts.Single().CaseId = ticket.Id;
            });
            Assert.Empty(await Sees(first));
            var linked = Assert.Single((await fixture.Service.Query(second, new WorkQueueQuery())).Items);
            Assert.Equal((second.Id, "Ticket", ticket.Number), (linked.OwnerId!.Value, linked.ResponsibleFor, linked.TicketNumber));
            Assert.Equal("Open", linked.TicketStatus);

            // Transferring the ticket removes the former owner's access, also to the detail.
            await fixture.Seed(north, db => db.Cases.Single().OwnerId = third.Id);
            Assert.Empty(await Sees(second));
            Assert.Equal(["A-1"], await Sees(third));
            var denied = await Assert.ThrowsAsync<SocException>(() => fixture.Service.Detail(second, north.Tenant.Id, alert.Id));
            Assert.Equal(404, denied.Status);

            // An investigation owner leads; the ticket owner no longer sees it (one rule for access and display).
            await fixture.Seed(north, db => db.Investigations.Add(new Investigation
            {
                ScopeId = north.ScopeId,
                CaseId = ticket.Id,
                OwnerId = investigator.Id
            }));
            var investigated = Assert.Single((await fixture.Service.Query(investigator, new WorkQueueQuery())).Items);
            Assert.Equal((investigator.Id, "Investigation", "Open"),
                (investigated.OwnerId!.Value, investigated.ResponsibleFor, investigated.InvestigationStatus));
            Assert.Equal(investigator.Name, investigated.OwnerName);
            Assert.Empty(await Sees(third));
            Assert.Empty(await Sees(first));
            var thirdDenied = await Assert.ThrowsAsync<SocException>(() => fixture.Service.Detail(third, north.Tenant.Id, alert.Id));
            Assert.Equal(404, thirdDenied.Status);
        });
    }

    [SqlServerFact]
    public async Task ScopesWithinOneCustomer_AreIsolatedInListAndDetail()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");
            var northOther = await fixture.AddScope(north, "Productie");
            var lead = await fixture.User(SocRoles.SeniorAnalist, north);
            var visible = NewAlert(north, "N-ALG", T0);
            var otherScope = NewAlert(northOther, "N-PROD", T0);
            var otherCustomer = NewAlert(south, "S-1", T0);

            await fixture.Seed(north, db => db.Alerts.AddRange(visible, otherScope));
            await fixture.Seed(south, db => db.Alerts.Add(otherCustomer));

            Assert.Equal(["N-ALG"], (await fixture.Service.Query(lead, new WorkQueueQuery())).Items.Select(item => item.Number));
            Assert.Equal("N-ALG", (await fixture.Service.Detail(lead, north.Tenant.Id, visible.Id)).Item.Number);

            foreach (var (organization, alert) in new[]
            {
                (north.Tenant.Id, otherScope.Id),
                (south.Tenant.Id, otherCustomer.Id),
                (north.Tenant.Id, otherCustomer.Id),
                (north.Tenant.Id, Guid.NewGuid())
            })
            {
                var exception = await Assert.ThrowsAsync<SocException>(() => fixture.Service.Detail(lead, organization, alert));
                Assert.Equal(404, exception.Status);
            }
        });
    }

    [SqlServerFact]
    public async Task TicketsWithoutAlert_StayInIntakeAndAreNotListed()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var analyst = await fixture.User(SocRoles.Analist, north);
            var senior = await fixture.User(SocRoles.SeniorAnalist, north);

            await fixture.Seed(north, db =>
            {
                db.Cases.Add(NewCase(north, analyst.Id, analyst.Id));
                db.Alerts.Add(NewAlert(north, "A-1", T0));
            });

            Assert.Equal(0, (await fixture.Service.Query(analyst, new WorkQueueQuery())).TotalCount);
            var all = await fixture.Service.Query(senior, new WorkQueueQuery());
            Assert.Equal(["A-1"], all.Items.Select(item => item.Number));
        });
    }

    [SqlServerFact]
    public async Task Detail_ReturnsDescriptionClassificationAndHistoryOldestFirst_AndIsAudited()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var analyst = await fixture.User(SocRoles.Analist, north);
            var alert = NewAlert(north, "A-1", T0, AlertStatus.Resolved, PriorityLevel.High, owner: analyst.Id);
            alert.Description = "Verdachte aanmelding vanaf onbekend IP.";
            alert.Triage = "Investigate";
            alert.History =
            [
                new AlertEvent { AlertId = alert.Id, At = T0.AddMinutes(30), Actor = "Analist", Text = "In beoordeling genomen" },
                new AlertEvent { AlertId = alert.Id, At = T0, Actor = "Systeem", Text = "Melding ontvangen" }
            ];
            await fixture.Seed(north, db => db.Alerts.Add(alert));

            // A resolved alert is outside the default list but stays reachable as detail.
            var detail = await fixture.Service.Detail(analyst, north.Tenant.Id, alert.Id);

            Assert.Equal("Verdachte aanmelding vanaf onbekend IP.", detail.Description);
            Assert.Equal("Investigate", detail.Classification);
            Assert.Equal(["Melding ontvangen", "In beoordeling genomen"], detail.History.Select(entry => entry.Text));
            Assert.Equal((analyst.Name, "Alert", "Resolved"), (detail.Item.OwnerName, detail.Item.ResponsibleFor, detail.Item.Status));
            Assert.Null(detail.OccurredAt);
            Assert.Null(detail.Item.SlaStatus);

            var platformAudit = await fixture.Platform.Audit.AsNoTracking()
                .SingleAsync(row => row.Action == "Werkvoorraaditem geraadpleegd");
            Assert.Equal((north.Tenant.Id, alert.Id.ToString()), (platformAudit.TenantId!.Value, platformAudit.Target));
            Assert.Equal(north.ScopeId, platformAudit.ScopeId);

            await using var tenantDb = fixture.Factory.Open(north.Tenant);
            var tenantAudit = await tenantDb.Audit.AsNoTracking()
                .SingleAsync(row => row.Action == "Werkvoorraaditem geraadpleegd");
            Assert.Equal((north.ScopeId, analyst.Id.ToString()), (tenantAudit.ScopeId, tenantAudit.Actor));
        });
    }

    // US-05-T01: only allowlisted, present OCSF fields; nothing invented.
    [Fact]
    public void OcsfFields_ReturnsOnlyPresentAllowlistedFields()
    {
        var fields = OcsfFields.Extract("""
            {
              "class_name": "Authentication",
              "severity": 4,
              "src_endpoint": { "ip": "203.0.113.7", "port": 443 },
              "dst_endpoint": { "ip": "" },
              "actor": { "user": { "name": null } },
              "unmapped": { "secret": "niet tonen" }
            }
            """);

        Assert.NotNull(fields);
        Assert.Equal(
            [("class_name", "Authentication"), ("severity", "4"), ("src_endpoint.ip", "203.0.113.7")],
            fields!.Select(field => (field.Path, field.Value)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("geen json")]
    [InlineData("[1, 2]")]
    [InlineData("\"tekst\"")]
    public void OcsfFields_WithoutUsableNormalizedPayload_IsNotNormalized(string? payload)
    {
        Assert.Null(OcsfFields.Extract(payload));
    }

    [Fact]
    public void OcsfFields_CutsVeryLongValues()
    {
        var fields = OcsfFields.Extract($$"""{ "class_name": "{{new string('x', 2000)}}" }""");
        Assert.Equal(512, Assert.Single(fields!).Value.Length);
    }

    // US-05-T01: original payload and OCSF fields match what is stored; absent values stay absent.
    [SqlServerFact]
    public async Task Detail_ShowsOriginalPayloadAndOcsfFields_OrMarksThemMissing()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var senior = await fixture.User(SocRoles.SeniorAnalist, north);

            var normalized = NewAlert(north, "A-OCSF", T0, source: "Microsoft Sentinel");
            normalized.RawPayload = """{"AlertName":"Impossible travel","Ip":"203.0.113.7"}""";
            normalized.NormalizedPayload = """{"class_name":"Authentication","src_endpoint":{"ip":"203.0.113.7"}}""";
            normalized.OccurredAt = T0.AddMinutes(-5);

            var bare = NewAlert(north, "A-BARE", T0.AddMinutes(1), source: "");
            bare.Description = "";

            var broken = NewAlert(north, "A-BROKEN", T0.AddMinutes(2));
            broken.RawPayload = "<script>alert(1)</script>";
            broken.NormalizedPayload = "{ niet afgesloten";

            var large = NewAlert(north, "A-LARGE", T0.AddMinutes(3));
            large.RawPayload = new string('a', AlertDetailLimits.MaxOriginalLength + 10);

            await fixture.Seed(north, db => db.Alerts.AddRange(normalized, bare, broken, large));

            var withOcsf = await fixture.Service.Detail(senior, north.Tenant.Id, normalized.Id);
            Assert.Equal(normalized.RawPayload, withOcsf.Original);
            Assert.False(withOcsf.OriginalTruncated);
            Assert.Equal(
                [("class_name", "Authentication"), ("src_endpoint.ip", "203.0.113.7")],
                withOcsf.OcsfFields!.Select(field => (field.Path, field.Value)));
            Assert.Equal("203.0.113.7", withOcsf.SourceIp);
            Assert.Equal(("Microsoft Sentinel", "Noord", T0), (withOcsf.Item.Source, withOcsf.Item.OrganizationName, withOcsf.Item.ReceivedAt));
            Assert.Equal(T0.AddMinutes(-5), withOcsf.OccurredAt);

            var withoutAnything = await fixture.Service.Detail(senior, north.Tenant.Id, bare.Id);
            Assert.Null(withoutAnything.Original);
            Assert.Null(withoutAnything.OcsfFields);
            Assert.Null(withoutAnything.SourceIp);
            Assert.Null(withoutAnything.Item.Source);
            Assert.Null(withoutAnything.Description);
            Assert.Null(withoutAnything.Ticket);

            // Stored text is returned as text, never interpreted; broken JSON is "not normalized", not an error.
            var invalid = await fixture.Service.Detail(senior, north.Tenant.Id, broken.Id);
            Assert.Equal("<script>alert(1)</script>", invalid.Original);
            Assert.Null(invalid.OcsfFields);

            var cut = await fixture.Service.Detail(senior, north.Tenant.Id, large.Id);
            Assert.True(cut.OriginalTruncated);
            Assert.Equal(AlertDetailLimits.MaxOriginalLength, cut.Original!.Length);
        });
    }

    // US-05-T02: ticket values and the merged alert and ticket history match storage.
    [SqlServerFact]
    public async Task Detail_ShowsLinkedTicketAndMergedHistoryOldestFirst()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var coordinator = await fixture.User(SocRoles.SeniorAnalist, north);
            var ticketOwner = await fixture.User(SocRoles.Analist, north);

            var ticket = NewCase(north, ticketOwner.Id, null);
            ticket.Title = "Verdachte aanmeldingen";
            ticket.Priority = PriorityLevel.Urgent;
            ticket.Status = TicketStatus.UnderInvestigation;
            ticket.CreatedAt = T0;
            ticket.Deadline = T0.AddHours(4);

            var alert = NewAlert(north, "A-1", T0, AlertStatus.Escalated, PriorityLevel.Low, ticket: ticket);
            alert.Triage = "ConfirmedIncident";
            alert.History =
            [
                new AlertEvent { AlertId = alert.Id, At = T0, Actor = "Systeem", Text = "Melding ontvangen" },
                new AlertEvent { AlertId = alert.Id, At = T0.AddMinutes(20), Actor = "Analist", Text = "Geëscaleerd" }
            ];

            await fixture.Seed(north, db =>
            {
                db.Cases.Add(ticket);
                db.Alerts.Add(alert);
                db.CaseEvents.AddRange(
                    new CaseEvent { ScopeId = north.ScopeId, CaseId = ticket.Id, At = T0.AddMinutes(30), Actor = "Coordinator", Kind = "Status", Text = "Ticket aangemaakt" },
                    new CaseEvent { ScopeId = north.ScopeId, CaseId = ticket.Id, At = T0.AddMinutes(10), Actor = "Coordinator", Kind = "Note", Text = "Voorbereid" });
            });

            var detail = await fixture.Service.Detail(coordinator, north.Tenant.Id, alert.Id);

            Assert.Equal("ConfirmedIncident", detail.Classification);
            Assert.Equal(("Urgent", "Escalated", T0.AddHours(4)), (detail.Item.Priority, detail.Item.Status, detail.Item.Deadline!.Value));
            Assert.Equal((ticketOwner.Name, "Ticket"), (detail.Item.OwnerName, detail.Item.ResponsibleFor));

            var linked = Assert.IsType<WorkQueueTicketDetail>(detail.Ticket);
            Assert.Equal(
                (ticket.Id, ticket.Number, "Verdachte aanmeldingen", "UnderInvestigation", "Urgent", ticketOwner.Name, T0.AddHours(4)),
                (linked.Id, linked.Number, linked.Title, linked.Status, linked.Priority, linked.OwnerName, linked.Deadline!.Value));
            Assert.Null(linked.InvestigationStatus);

            Assert.Equal(
                [("Melding ontvangen", "Alert"), ("Voorbereid", "Ticket"), ("Geëscaleerd", "Alert"), ("Ticket aangemaakt", "Ticket")],
                detail.History.Select(entry => (entry.Text, entry.Origin)));
        });
    }

    // US-05-T03 and T04: wrong role, unassigned user and another customer get nothing and leave no read audit.
    [SqlServerFact]
    public async Task Detail_UnauthorizedOrUnknown_RevealsNothingAndIsNotAudited()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");
            var owner = await fixture.User(SocRoles.Analist, north);
            var otherAnalyst = await fixture.User(SocRoles.Analist, north);
            var southLead = await fixture.User(SocRoles.SeniorAnalist, south);
            var intake = await fixture.User(SocRoles.TicketIntakeOfficer, north);
            var customer = await fixture.User(SocRoles.Klant, north);

            var alert = NewAlert(north, "A-1", T0, owner: owner.Id);
            alert.RawPayload = """{"geheim":"alleen voor bevoegden"}""";
            await fixture.Seed(north, db => db.Alerts.Add(alert));

            async Task<int> Denied(AppUser user, Guid organization, Guid id) =>
                (await Assert.ThrowsAsync<SocException>(() => fixture.Service.Detail(user, organization, id))).Status;

            Assert.Equal(403, await Denied(intake, north.Tenant.Id, alert.Id));
            Assert.Equal(403, await Denied(customer, north.Tenant.Id, alert.Id));
            Assert.Equal(404, await Denied(otherAnalyst, north.Tenant.Id, alert.Id));
            Assert.Equal(404, await Denied(southLead, north.Tenant.Id, alert.Id));
            Assert.Equal(404, await Denied(southLead, south.Tenant.Id, alert.Id));
            Assert.Equal(404, await Denied(owner, north.Tenant.Id, Guid.NewGuid()));

            Assert.False(await fixture.Platform.Audit.AsNoTracking().AnyAsync(row => row.Action == "Werkvoorraaditem geraadpleegd"));
            await using (var northDb = fixture.Factory.Open(north.Tenant))
            {
                Assert.False(await northDb.Audit.AsNoTracking().AnyAsync(row => row.Action == "Werkvoorraaditem geraadpleegd"));
            }

            // The owner does get the detail, and that read is audited exactly once.
            Assert.Equal(alert.RawPayload, (await fixture.Service.Detail(owner, north.Tenant.Id, alert.Id)).Original);
            var audit = await fixture.Platform.Audit.AsNoTracking()
                .SingleAsync(row => row.Action == "Werkvoorraaditem geraadpleegd");
            Assert.Equal((owner.Id.ToString(), alert.Id.ToString()), (audit.Actor, audit.Target));
        });
    }

    // US-04-T03: list and detail follow the implemented role matrix across two tenants.
    [SqlServerFact]
    public async Task RightsMatrix_ListAndDetailMatchDirectQuery_ForEveryRoleOverTwoCustomers()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");

            var analyst = await fixture.User(SocRoles.Analist, north, south);
            var otherAnalyst = await fixture.User(SocRoles.Analist, north, south);
            var senior = await fixture.User(SocRoles.SeniorAnalist, north);
            var coordinator = await fixture.User(SocRoles.SecurityCoordinator, north, south);
            var lead = await fixture.User(SocRoles.SocTeamleider, south);
            var systemOwner = await fixture.User(SocRoles.SystemOwner, north, south);
            var denied = new[]
            {
                await fixture.User(SocRoles.TicketIntakeOfficer, north, south),
                await fixture.User(SocRoles.Klant, north),
                await fixture.User(SocRoles.Accountmanager, north, south),
                fixture.Admin
            };

            // The analyst leads N-OWN and, through the ticket, S-TICKET; the earlier alert owner no longer counts.
            var southTicket = NewCase(south, analyst.Id, null);
            await fixture.Seed(north, db => db.Alerts.AddRange(
                NewAlert(north, "N-OWN", T0, owner: analyst.Id),
                NewAlert(north, "N-OTHER", T0.AddMinutes(1), owner: otherAnalyst.Id),
                NewAlert(north, "N-FREE", T0.AddMinutes(2))));
            await fixture.Seed(south, db =>
            {
                db.Cases.Add(southTicket);
                db.Alerts.AddRange(
                    NewAlert(south, "S-TICKET", T0.AddMinutes(3), owner: otherAnalyst.Id, ticket: southTicket),
                    NewAlert(south, "S-OTHER", T0.AddMinutes(4), owner: otherAnalyst.Id));
            });

            // Direct query, written independently of WorkQueueService: open alerts and their leading owner.
            var stored = new List<(Guid Organization, Guid Id, string Number, Guid? Leading)>();
            foreach (var tenant in new[] { north, south })
            {
                await using var db = fixture.Factory.Open(tenant.Tenant);
                var rows = await db.Alerts.AsNoTracking()
                    .Select(alert => new
                    {
                        alert.Id,
                        alert.Number,
                        Leading = alert.Case == null ? alert.OwnerId
                            : alert.Case.Investigation != null && alert.Case.Investigation.OwnerId != null
                                ? alert.Case.Investigation.OwnerId
                                : alert.Case.OwnerId
                    })
                    .ToListAsync();
                stored.AddRange(rows.Select(row => (tenant.Tenant.Id, row.Id, row.Number, row.Leading)));
            }

            string[] Expected(Func<(Guid Organization, Guid Id, string Number, Guid? Leading), bool> visible) =>
                stored.Where(visible).Select(row => row.Number).Order().ToArray();

            async Task AssertSees(AppUser user, string[] expected)
            {
                var listed = (await fixture.Service.Query(user, new WorkQueueQuery { PageSize = 100 })).Items;
                Assert.Equal(expected, listed.Select(item => item.Number).Order().ToArray());

                foreach (var row in stored)
                {
                    if (expected.Contains(row.Number))
                    {
                        Assert.Equal(row.Number, (await fixture.Service.Detail(user, row.Organization, row.Id)).Item.Number);
                    }
                    else
                    {
                        var exception = await Assert.ThrowsAsync<SocException>(() => fixture.Service.Detail(user, row.Organization, row.Id));
                        Assert.Equal(404, exception.Status);
                    }
                }
            }

            Assert.Equal(["N-OWN", "S-TICKET"], Expected(row => row.Leading == analyst.Id));
            await AssertSees(analyst, Expected(row => row.Leading == analyst.Id));
            await AssertSees(otherAnalyst, Expected(row => row.Leading == otherAnalyst.Id));
            await AssertSees(senior, Expected(row => row.Organization == north.Tenant.Id));

            await AssertSees(coordinator, Expected(_ => true));
            await AssertSees(lead, Expected(row => row.Organization == south.Tenant.Id));
            await AssertSees(systemOwner, []);
            foreach (var user in denied)
            {
                var list = await Assert.ThrowsAsync<SocException>(() => fixture.Service.Query(user, new WorkQueueQuery()));
                Assert.Equal(403, list.Status);
                foreach (var row in stored)
                {
                    var detail = await Assert.ThrowsAsync<SocException>(() => fixture.Service.Detail(user, row.Organization, row.Id));
                    Assert.Equal(403, detail.Status);
                }
            }
        });
    }

    [SqlServerFact]
    public async Task QueryOverAllCustomers_IsAuditedPerCustomerAndScope()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var south = await fixture.Tenant("Zuid");
            var lead = await fixture.User(SocRoles.SeniorAnalist, north, south);

            await fixture.Seed(north, db => db.Alerts.Add(NewAlert(north, "N-1", T0)));
            await fixture.Service.Query(lead, new WorkQueueQuery());

            var rows = await fixture.Platform.Audit.AsNoTracking()
                .Where(row => row.Action == "Werkvoorraad geraadpleegd")
                .ToListAsync();
            Assert.Equal(2, rows.Count);
            Assert.EndsWith("results=1", rows.Single(row => row.TenantId == north.Tenant.Id).Target);
            Assert.EndsWith("results=0", rows.Single(row => row.TenantId == south.Tenant.Id).Target);

            await using var northDb = fixture.Factory.Open(north.Tenant);
            var northAudit = await northDb.Audit.AsNoTracking().SingleAsync();
            Assert.Equal(north.ScopeId, northAudit.ScopeId);
            Assert.EndsWith("results=1", northAudit.Target);

            await using var southDb = fixture.Factory.Open(south.Tenant);
            Assert.EndsWith("results=0", (await southDb.Audit.AsNoTracking().SingleAsync()).Target);
        });
    }

    [SqlServerFact]
    public async Task LinkedTicket_LeadsOpenWorkPriorityAndDeadline()
    {
        await RunAsync(async fixture =>
        {
            var north = await fixture.Tenant("Noord");
            var senior = await fixture.User(SocRoles.SeniorAnalist, north);
            var investigating = NewCase(north, null, null);
            investigating.Status = TicketStatus.UnderInvestigation;
            investigating.Priority = PriorityLevel.Urgent;
            investigating.CreatedAt = T0;
            investigating.Deadline = T0.AddHours(4);
            var closed = NewCase(north, null, null);
            closed.Status = TicketStatus.Closed;
            closed.CreatedAt = T0;

            await fixture.Seed(north, db =>
            {
                db.Cases.AddRange(investigating, closed);
                db.Alerts.AddRange(
                    // Alert itself resolved, but its ticket is still under investigation: open work.
                    NewAlert(north, "LINKED-OPEN", T0, AlertStatus.Resolved, PriorityLevel.Low, ticket: investigating),
                    // Alert still under review, but its ticket is closed: no longer open work.
                    NewAlert(north, "LINKED-CLOSED", T0.AddMinutes(1), AlertStatus.UnderReview, PriorityLevel.High, ticket: closed),
                    NewAlert(north, "FREE-HIGH", T0.AddMinutes(2), AlertStatus.New, PriorityLevel.High));
            });

            async Task<WorkQueueItem[]> Items(WorkQueueQuery query) =>
                (await fixture.Service.Query(senior, query)).Items.ToArray();

            var open = await Items(new WorkQueueQuery());
            Assert.Equal(["LINKED-OPEN", "FREE-HIGH"], open.Select(item => item.Number));
            var linked = open[0];
            Assert.Equal(("Urgent", T0.AddHours(4), "UnderInvestigation", "Resolved"),
                (linked.Priority, linked.Deadline, linked.TicketStatus, linked.Status));

            Assert.Equal(["LINKED-OPEN"], (await Items(new WorkQueueQuery { Priority = "Urgent" })).Select(item => item.Number));
            Assert.Empty(await Items(new WorkQueueQuery { Priority = "Low" }));
            Assert.Equal(["LINKED-OPEN", "FREE-HIGH"],
                (await Items(new WorkQueueQuery { Sort = "priority" })).Select(item => item.Number));
            Assert.Equal(["LINKED-CLOSED"],
                (await Items(new WorkQueueQuery { Status = "UnderReview" })).Select(item => item.Number));
        });
    }

    private static Alert NewAlert(
        TenantFixture tenant,
        string number,
        DateTimeOffset receivedAt,
        AlertStatus status = AlertStatus.New,
        PriorityLevel? priority = null,
        Guid? owner = null,
        ResearchCase? ticket = null,
        string source = "Microsoft Sentinel") => new()
        {
            ScopeId = tenant.ScopeId,
            Number = number,
            Title = $"Melding {number}",
            Description = "Testmelding",
            Source = source,
            Status = status,
            Priority = priority,
            OwnerId = owner,
            CreatedAt = receivedAt,
            CaseId = ticket?.Id
        };

    private static ResearchCase NewCase(TenantFixture tenant, Guid? owner, Guid? investigator)
    {
        var ticket = new ResearchCase
        {
            ScopeId = tenant.ScopeId,
            Number = $"T-{Guid.NewGuid():N}"[..10],
            Title = "Testticket",
            OwnerId = owner
        };

        if (investigator.HasValue)
        {
            ticket.Investigation = new Investigation
            {
                ScopeId = tenant.ScopeId,
                CaseId = ticket.Id,
                OwnerId = investigator
            };
        }

        return ticket;
    }

    private sealed record TenantFixture(Tenant Tenant, Guid ScopeId);

    private sealed class Fixture(IServiceProvider services, AppUser administrator)
    {
        public AppUser Admin => administrator;
        public SocDbContext Platform { get; } = services.GetRequiredService<SocDbContext>();
        public TenantDbFactory Factory { get; } = services.GetRequiredService<TenantDbFactory>();
        public WorkQueueService Service { get; } = services.GetRequiredService<WorkQueueService>();
        public SocService Core { get; } = services.GetRequiredService<SocService>();

        public async Task<TenantFixture> Tenant(string name)
        {
            var tenant = await services.GetRequiredService<OrganizationService>()
                .CreateOrganization(administrator, new CreateOrganizationRequest { Name = name });
            var scope = await Platform.Scopes.SingleAsync(scope => scope.TenantId == tenant.Id);
            return new TenantFixture(tenant, scope.Id);
        }

        public async Task<TenantFixture> AddScope(TenantFixture tenant, string name)
        {
            var scope = new Scope { TenantId = tenant.Tenant.Id, Name = name };
            Platform.Scopes.Add(scope);
            await Platform.SaveChangesAsync();
            return new TenantFixture(tenant.Tenant, scope.Id);
        }

        public async Task<AppUser> User(string role, params TenantFixture[] tenants)
        {
            var user = new AppUser
            {
                Id = Guid.NewGuid(),
                Name = $"{role} {Guid.NewGuid():N}"[..30],
                UserName = $"{Guid.NewGuid():N}@example.test",
                Email = $"{Guid.NewGuid():N}@example.test",
                EmailConfirmed = true,
                Role = role,
                IsActive = true
            };
            var result = await services.GetRequiredService<UserManager<AppUser>>().CreateAsync(user);
            Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(error => error.Description)));

            Platform.Assignments.AddRange(tenants.Select(tenant => new RoleAssignment
            {
                UserId = user.Id,
                TenantId = tenant.Tenant.Id,
                ScopeId = tenant.ScopeId,
                Role = role
            }));
            await Platform.SaveChangesAsync();
            return user;
        }

        public async Task Seed(TenantFixture tenant, Action<TenantDbContext> seed)
        {
            await using var db = Factory.Open(tenant.Tenant);
            seed(db);
            await db.SaveChangesAsync();
        }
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
        registrations.AddIdentityCore<AppUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<SocDbContext>();
        registrations.AddScoped<IUserStore<AppUser>, ProtectedUserStore>();
        registrations.AddScoped<SocService>();
        registrations.AddScoped<OrganizationService>();
        registrations.AddScoped<SlaPolicyCatalog>();
        registrations.AddScoped<WorkQueueService>();

        await using var services = registrations.BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();

        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(database);
            await scope.ServiceProvider.GetRequiredService<TenantDbFactory>()
                .MigrateSharedStorageAsync(database);

            var administrator = new AppUser
            {
                Id = Guid.NewGuid(),
                Name = "Werkvoorraad beheerder",
                UserName = "workqueue-admin@example.test",
                Email = "workqueue-admin@example.test",
                EmailConfirmed = true,
                Role = SocRoles.Beheerder,
                IsActive = true
            };
            administrator.PlatformRole = new PlatformRoleAssignment { UserId = administrator.Id };
            await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().CreateAsync(administrator);

            await test(new Fixture(scope.ServiceProvider, administrator));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }
}
