using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Soc.Business.Models;
using Soc.Data.Context;
using Soc.Data.Entities;
namespace Soc.Business.Services;

public sealed partial class SocService
{
    // Demo-only, one-time addition for both new and previously initialized databases.
    // Never reset an edited password, role, name or active status on restart.
    async Task InitializeTeamAccountsAsync()
    {
        if (!config.GetValue<bool>("Demo:Enabled"))
        {
            return;
        }
        const string marker = "Projectgroep-demoaccounts ingericht v1";
        // Deactivate the former group member on existing demo databases, without deleting history.
        const string rosterMarker = "Projectgroep-demoaccounts bijgewerkt v2";
        if (!await db.Audit.AnyAsync(entry => entry.Action == rosterMarker))
        {
            await using var rosterTransaction = await db.Database.BeginTransactionAsync();
            var former = await users.FindByNameAsync("riza@soc.demo");
            if (former != null)
            {
                former.IsActive = false;
                db.Assignments.RemoveRange(db.Assignments.Where(assignment => assignment.UserId == former.Id));
                var result = await users.UpdateSecurityStampAsync(former);
                Require(result.Succeeded, string.Join(" ", result.Errors.Select(error => error.Description)), 500);
            }
            db.Audit.Add(new()
            {
                Actor = "Systeem",
                Action = rosterMarker
            });
            await db.SaveChangesAsync();
            await rosterTransaction.CommitAsync();
        }
        if (await db.Audit.AnyAsync(entry => entry.Action == marker))
        {
            return;
        }
        await using var transaction = await db.Database.BeginTransactionAsync();
        var tenants = await db.Tenants
            .OrderBy(organization => organization.Name == "Northstar Finance" ? 0 :
                organization.Name == "Delta Logistics" ? 1 : 2)
            .ThenBy(organization => organization.Name)
            .Select(organization => organization.Id)
            .ToArrayAsync();
        Require(tenants.Length > 0, "Geen demoklanten beschikbaar.", 500);
        var members = new (string Name, string Login, string Role)[]
        {
            ("Teun Hanssen","teun@soc.demo",SocRoles.Beheerder),
            ("Dominique Roosen","dominique@soc.demo",SocRoles.SeniorAnalist),
            ("Sergio Mendez","sergio@soc.demo",SocRoles.Analist),
            ("Hamza Ben Ali","hamza@soc.demo",SocRoles.Analist),
            ("Ruben Abrahamse","ruben@soc.demo",SocRoles.Accountmanager),
            ("Thijs Dronkers","thijs@soc.demo",SocRoles.Klant)
        };
        foreach (var member in members)
        {
            if (await users.FindByNameAsync(member.Login) != null || await users.FindByEmailAsync(member.Login) != null)
            {
                continue;
            }
            var user = new AppUser
            {
                Id = Guid.NewGuid(),
                Name = member.Name,
                Email = member.Login,
                UserName = member.Login,
                EmailConfirmed = true,
                Role = member.Role,
                LockoutEnabled = true
            };
            var result = await users.CreateAsync(user, "Demo2026!");
            Require(result.Succeeded, string.Join(" ", result.Errors.Select(error => error.Description)), 500);
            await SetGrants(user, member.Role, member.Role switch
            {
                SocRoles.Beheerder => [],
                SocRoles.Klant => tenants.Take(1).ToArray(),
                SocRoles.Accountmanager => tenants.Take(2).ToArray(),
                _ => tenants
            }, newAccount: true);
        }
        db.Audit.Add(new()
        {
            Actor = "Systeem",
            Action = marker
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
    // Demo-only work queue records (US-04). Tenants that already hold alerts are left untouched.
    async Task InitializeWorkQueueDemoAsync()
    {
        if (!config.GetValue<bool>("Demo:Enabled"))
        {
            return;
        }
        const string marker = "Werkvoorraad-demogegevens ingericht v1";
        if (await db.Audit.AnyAsync(entry => entry.Action == marker))
        {
            return;
        }
        var owners = new List<Guid?>();
        var ownerNames = new List<string>();
        foreach (var login in new[] { "analist@soc.demo", "sergio@soc.demo", "hamza@soc.demo" })
        {
            var owner = await users.FindByNameAsync(login);
            owners.Add(owner?.Id);
            ownerNames.Add(owner?.Name ?? "SOC-analist");
        }
        // Fixed reference date keeps the demo reproducible; it is not the current date.
        var reference = new DateTimeOffset(2026, 11, 25, 9, 0, 0, TimeSpan.Zero);
        var samples = new (string Title, string Source, AlertStatus Status, PriorityLevel? Priority, int? Owner, int HoursAgo, bool Ticket)[]
        {
            ("Verdachte VPN-aanmelding", "Microsoft Sentinel", AlertStatus.New, PriorityLevel.High, null, 1, false),
            ("Malware gedetecteerd op werkstation", "Microsoft Defender", AlertStatus.UnderReview, PriorityLevel.Immediate, 0, 5, false),
            ("Ongebruikelijk netwerkverkeer", "Suricata", AlertStatus.PendingReview, PriorityLevel.Moderate, 1, 9, false),
            ("Meerdere mislukte aanmeldingen", "Microsoft Entra ID", AlertStatus.New, null, null, 14, false),
            ("Verdachte PowerShell-uitvoering", "Microsoft Defender", AlertStatus.Escalated, PriorityLevel.Urgent, 0, 20, true),
            ("Phishingmail gemeld door gebruiker", "Exchange Online", AlertStatus.UnderReview, PriorityLevel.Low, 2, 27, false),
            ("Onbekend apparaat in netwerk", "Suricata", AlertStatus.New, PriorityLevel.Moderate, null, 33, false),
            ("Gegevensexport buiten kantoortijd", "Microsoft Purview", AlertStatus.PendingReview, PriorityLevel.High, null, 41, true),
            ("Kwetsbaarheidsscan afgerond", "Nessus", AlertStatus.Resolved, PriorityLevel.Low, 1, 50, false),
            ("Fout-positieve inlogwaarschuwing", "Microsoft Sentinel", AlertStatus.Dismissed, null, 2, 60, false)
        };
        foreach (var tenant in await db.Tenants.OrderBy(organization => organization.Name).ToListAsync())
        {
            var scopeId = await db.Scopes
                .Where(scope => scope.TenantId == tenant.Id)
                .OrderBy(scope => scope.Name)
                .Select(scope => scope.Id)
                .FirstOrDefaultAsync();
            await using var tenantDb = factory.Open(tenant);
            if (scopeId == Guid.Empty || await tenantDb.Alerts.AnyAsync())
            {
                continue;
            }
            var prefix = new string(tenant.Name.Where(char.IsLetter).Take(3).ToArray()).ToUpperInvariant();
            // Ticket owned by one analyst, investigated by the demo analyst.
            var ticket = new ResearchCase
            {
                ScopeId = scopeId,
                Number = $"{prefix}-T-1",
                Title = "Onderzoek verdachte activiteit",
                Priority = PriorityLevel.Urgent,
                Status = TicketStatus.UnderInvestigation,
                OwnerId = owners[1],
                CreatedAt = reference.AddHours(-20)
            };
            ticket.Investigation = new Investigation
            {
                ScopeId = scopeId,
                CaseId = ticket.Id,
                OwnerId = owners[0],
                Status = InvestigationStatus.InProgress,
                CreatedAt = reference.AddHours(-19)
            };
            tenantDb.Cases.Add(ticket);
            for (var index = 0; index < samples.Length; index++)
            {
                var sample = samples[index];
                var createdAt = reference.AddHours(-sample.HoursAgo);
                var actor = sample.Owner is { } ownerIndex ? ownerNames[ownerIndex] : "SOC-team";
                var history = new List<AlertEvent>
                {
                    new() { At = createdAt, Actor = "Systeem", Text = "Melding ontvangen via " + sample.Source }
                };
                if (sample.Status != AlertStatus.New)
                {
                    history.Add(new() { At = createdAt.AddMinutes(20), Actor = actor, Text = "Beoordeling gestart" });
                }
                if (sample.Status is AlertStatus.Escalated or AlertStatus.Resolved or AlertStatus.Dismissed)
                {
                    history.Add(new()
                    {
                        At = createdAt.AddHours(2),
                        Actor = actor,
                        Text = sample.Status switch
                        {
                            AlertStatus.Escalated => "Geëscaleerd naar onderzoek",
                            AlertStatus.Resolved => "Afgehandeld",
                            _ => "Afgewezen als fout-positief"
                        }
                    });
                }
                var triage = sample.Status switch
                {
                    AlertStatus.Escalated => TriageOutcomes.Investigate,
                    AlertStatus.Dismissed => TriageOutcomes.FalsePositive,
                    AlertStatus.Resolved => TriageOutcomes.ExpectedActivity,
                    _ => null
                };
                tenantDb.Alerts.Add(new Alert
                {
                    ScopeId = scopeId,
                    Number = $"{prefix}-{1001 + index}",
                    Title = sample.Title,
                    Description = "Demomelding voor de werkvoorraad.",
                    Source = sample.Source,
                    Status = sample.Status,
                    Priority = sample.Priority,
                    OwnerId = sample.Owner is { } owner ? owners[owner] : null,
                    CreatedAt = createdAt,
                    FirstHandledAt = sample.Status == AlertStatus.New ? null : createdAt.AddMinutes(20),
                    Deadline = sample.Priority is null ? null : createdAt.AddMinutes(tenant.ResponseMinutes),
                    CaseId = sample.Ticket ? ticket.Id : null,
                    Triage = triage,
                    // A demo outcome is a complete US-07 classification, so US-06 can assign the ticket.
                    ClassificationCategory = triage is null ? null : "Other",
                    ClassificationSeverity = triage is null ? null : "Medium",
                    ClassificationImpact = triage is null ? null : "Limited",
                    ClassificationFindings = triage is null ? null : "Demobevindingen.",
                    ClassificationReason = triage is null ? null : "Democlassificatie.",
                    ClassifiedAt = triage is null ? null : createdAt.AddMinutes(20),
                    History = history
                });
            }
            await tenantDb.SaveChangesAsync();
        }
        db.Audit.Add(new()
        {
            Actor = "Systeem",
            Action = marker
        });
        await db.SaveChangesAsync();
    }
    // US-05: original payload, OCSF fields and ticket history for the detail page, on new and existing demo databases.
    // Fictitious values only (documentation IP range 203.0.113.0/24, example.test hosts). Some alerts stay without
    // payload so the "not available" states remain visible.
    async Task InitializeAlertDetailDemoAsync()
    {
        if (!config.GetValue<bool>("Demo:Enabled"))
        {
            return;
        }
        const string marker = "Alertdetail-demogegevens ingericht v1";
        if (await db.Audit.AnyAsync(entry => entry.Action == marker))
        {
            return;
        }
        foreach (var tenant in await db.Tenants.ToListAsync())
        {
            await using var tenantDb = factory.Open(tenant);
            var alerts = await tenantDb.Alerts.OrderBy(alert => alert.Number).ToListAsync();
            for (var index = 0; index < alerts.Count; index++)
            {
                var alert = alerts[index];
                // Every third alert keeps no payload; every other one with a payload is not normalized yet.
                if (index % 3 == 2 || !string.IsNullOrEmpty(alert.RawPayload))
                {
                    continue;
                }
                var ip = $"203.0.113.{10 + index}";
                alert.RawPayload = JsonSerializer.Serialize(new
                {
                    alertName = alert.Title,
                    product = alert.Source,
                    sourceAddress = ip,
                    host = $"werkplek-{index + 1}.example.test",
                    detectedAt = alert.CreatedAt
                });
                if (index % 2 == 0)
                {
                    alert.NormalizedPayload = JsonSerializer.Serialize(new Dictionary<string, object>
                    {
                        ["class_name"] = "Detection Finding",
                        ["category_name"] = "Findings",
                        ["severity"] = alert.Priority?.ToString() ?? "Unknown",
                        ["time"] = alert.CreatedAt.ToUnixTimeMilliseconds(),
                        ["src_endpoint"] = new { ip },
                        ["device"] = new { hostname = $"werkplek-{index + 1}.example.test" },
                        ["metadata"] = new { product = new { name = alert.Source } }
                    });
                }
            }
            foreach (var ticket in await tenantDb.Cases.Where(ticket => !ticket.Entries.Any()).ToListAsync())
            {
                tenantDb.CaseEvents.AddRange(
                    new CaseEvent { ScopeId = ticket.ScopeId, CaseId = ticket.Id, At = ticket.CreatedAt, Actor = "SOC-team", Kind = "Status", Text = "Ticket aangemaakt" },
                    new CaseEvent { ScopeId = ticket.ScopeId, CaseId = ticket.Id, At = ticket.CreatedAt.AddHours(1), Actor = "SOC-team", Kind = "Status", Text = "Onderzoek gestart" });
            }
            await tenantDb.SaveChangesAsync();
        }
        db.Audit.Add(new()
        {
            Actor = "Systeem",
            Action = marker
        });
        await db.SaveChangesAsync();
    }
    public async Task InitializeAsync()
    {
        if (await db.Tenants.AnyAsync())
        {
            Require(await db.Audit.AnyAsync(entry => entry.Action == "Demonstratiegegevens aangemaakt"), "Onvolledige demodatabase: reset uitsluitend de demo-volumes en start opnieuw.", 500);
            if (factory.UsesSharedTables)
            {
                await factory.MigrateSharedStorageAsync(db);
            }
            else
            {
                foreach (var tenant in await db.Tenants.ToListAsync())
                {
                    var unresolved = await factory.UpgradeSchemaAsync(tenant);
                    foreach (var caseId in unresolved)
                    {
                        Console.WriteLine($"HeldForReview InvalidLegacyCaseScope {tenant.SchemaName} {caseId}");
                    }
                }
            }

            await InitializeTeamAccountsAsync();
            await InitializeWorkQueueDemoAsync();
            await InitializeAlertDetailDemoAsync();
            return;
        }
        var demoTenants = new List<Tenant>();
        foreach (var name in new[] { "Northstar Finance", "Delta Logistics", "Atlas Health" })
        {
            demoTenants.Add(await CreateTenant(name));
        }
        var organizationIds = demoTenants.Select(organization => organization.Id).ToArray();
        var demoAnalyst = new AppUser
        {
            Id = Guid.NewGuid(),
            Name = "Alex Morgan",
            Email = "analist@soc.demo",
            UserName = "analist@soc.demo",
            EmailConfirmed = true,
            Role = SocRoles.Analist,
            LockoutEnabled = true
        };
        var accounts = new[]
        {
            demoAnalyst,
            new AppUser
            {
                Id = Guid.NewGuid(),
                Name = "Sam de Vries",
                Email = "senior@soc.demo",
                UserName = "senior@soc.demo",
                Role = SocRoles.SeniorAnalist,
                EmailConfirmed = true,
                LockoutEnabled = true
            },
            new AppUser
            {
                Id = Guid.NewGuid(),
                Name = "Robin Peters",
                Email = "beheerder@soc.demo",
                UserName = "beheerder@soc.demo",
                Role = SocRoles.Beheerder,
                EmailConfirmed = true,
                LockoutEnabled = true
            },
            new AppUser
            {
                Id = Guid.NewGuid(),
                Name = "Jamie Bakker",
                Email = "klant@soc.demo",
                UserName = "klant@soc.demo",
                Role = SocRoles.Klant,
                EmailConfirmed = true,
                LockoutEnabled = true
            },
            new AppUser
            {
                Id = Guid.NewGuid(),
                Name = "Kim Jansen",
                Email = "accountmanager@soc.demo",
                UserName = "accountmanager@soc.demo",
                Role = SocRoles.Accountmanager,
                EmailConfirmed = true,
                LockoutEnabled = true
            }
        };
        foreach (var account in accounts)
        {
            var creationResult = await users.CreateAsync(account, "Demo2026!");
            Require(creationResult.Succeeded, string.Join(" ", creationResult.Errors.Select(error => error.Description)), 500);
            await SetGrants(account, account.Role, account.Role switch
            {
                SocRoles.Klant => organizationIds[..1],
                SocRoles.Accountmanager => organizationIds[..2],
                SocRoles.Beheerder => [],
                _ => organizationIds
            }, newAccount: true);
            if (account.UserName == "beheerder@soc.demo")
            {
                account.PlatformRole!.CanReadAudit = true;
                await db.SaveChangesAsync();
            }
        }
        await Log(demoAnalyst, "Demonstratiegegevens aangemaakt");
        await InitializeTeamAccountsAsync();
        await InitializeWorkQueueDemoAsync();
        await InitializeAlertDetailDemoAsync();
    }
}
