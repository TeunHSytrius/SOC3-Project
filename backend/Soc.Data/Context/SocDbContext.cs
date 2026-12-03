using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Soc.Data.Entities;
using Soc.Data.Domain.Context;

namespace Soc.Data.Context;

public sealed class SocDbContext : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>
{
    public SocDbContext(DbContextOptions<SocDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Scope> Scopes => Set<Scope>();
    public DbSet<RoleAssignment> Assignments => Set<RoleAssignment>();
    public DbSet<ApiSource> Sources => Set<ApiSource>();
    public DbSet<PlatformAudit> Audit => Set<PlatformAudit>();

    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<ResearchCase> Researches => Set<ResearchCase>();

    //this has to go
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<TenantOrganisation> CustomerOrganizations => Set<TenantOrganisation>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<AppUser> Employees => Set<AppUser>();
    public DbSet<Observable> Observables => Set<Observable>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("platform");

        ConfigureTenants(modelBuilder);
        ConfigureScopes(modelBuilder);
        ConfigureRoleAssignments(modelBuilder);
        ConfigureApiSources(modelBuilder);
        DomainModelConfiguration.Configure(modelBuilder);
    }

    private static void ConfigureTenants(ModelBuilder modelBuilder)
    {
        var tenants = modelBuilder.Entity<Tenant>();

        tenants.HasIndex(tenant => tenant.TenantId)
            .IsUnique();
    }

    private static void ConfigureScopes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Scope>()
            .HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(scope => scope.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureRoleAssignments(ModelBuilder modelBuilder)
    {
        var assignments = modelBuilder.Entity<RoleAssignment>();

        assignments.HasIndex(assignment => new { assignment.UserId, assignment.ScopeId })
            .IsUnique();

        assignments.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(assignment => assignment.UserId);

        assignments.HasOne<Scope>()
            .WithMany()
            .HasForeignKey(assignment => assignment.ScopeId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureApiSources(ModelBuilder modelBuilder)
    {
        var sources = modelBuilder.Entity<ApiSource>();

        sources.HasIndex(source => source.Hash)
            .IsUnique();

        sources.HasOne<Scope>()
            .WithMany()
            .HasForeignKey(source => source.ScopeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
