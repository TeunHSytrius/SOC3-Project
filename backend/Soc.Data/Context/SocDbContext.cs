using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Soc.Data.Entities;
using Soc.Data.Domain.Context;
using DomainEntities = global::Soc.Data.Domain.Entities;

namespace Soc.Data.Context;

public sealed class SocDbContext : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>
{
    internal const string ScopedRoleConstraint =
        "([Role] IS NULL AND [IsPrimary] = 1) OR " +
        "(DATALENGTH([Role]) = DATALENGTH(RTRIM([Role])) AND [Role] COLLATE Latin1_General_100_BIN2 IN " +
        "(N'Analist', N'Senior analist', N'Klant', N'Accountmanager', N'Ticket Intake Officer', " +
        "N'Security Coordinator', N'System Owner', N'SOC-teamleider') AND [Role] IS NOT NULL)";

    public SocDbContext(DbContextOptions<SocDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Scope> Scopes => Set<Scope>();
    public DbSet<RoleAssignment> Assignments => Set<RoleAssignment>();
    public DbSet<PlatformRoleAssignment> PlatformRoleAssignments => Set<PlatformRoleAssignment>();
    public DbSet<ApiSource> Sources => Set<ApiSource>();
    public DbSet<PlatformAudit> Audit => Set<PlatformAudit>();

    public DbSet<DomainEntities.Alert> Alerts => Set<DomainEntities.Alert>();
    public DbSet<DomainEntities.Research> Researches => Set<DomainEntities.Research>();
    public DbSet<DomainEntities.Ticket> Tickets => Set<DomainEntities.Ticket>();
    public DbSet<DomainEntities.Note> Notes => Set<DomainEntities.Note>();
    public DbSet<DomainEntities.Customer> Customers => Set<DomainEntities.Customer>();
    public DbSet<DomainEntities.Organization> Organizations => Set<DomainEntities.Organization>();
    public DbSet<DomainEntities.CustomerOrganization> CustomerOrganizations => Set<DomainEntities.CustomerOrganization>();
    public DbSet<DomainEntities.Contract> Contracts => Set<DomainEntities.Contract>();
    public DbSet<DomainEntities.Employee> Employees => Set<DomainEntities.Employee>();
    public DbSet<DomainEntities.Evidence> Evidences => Set<DomainEntities.Evidence>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateAuditWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidateAuditWrites();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ValidateAuditWrites()
    {
        if (ChangeTracker.Entries<PlatformAudit>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit records are append-only.");
        }
    }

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

        tenants.HasIndex(tenant => tenant.Name)
            .IsUnique();

        tenants.HasIndex(tenant => tenant.SchemaName)
            .IsUnique();
    }

    private static void ConfigureScopes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Scope>().HasAlternateKey(scope => new { scope.TenantId, scope.Id });
        modelBuilder.Entity<Scope>()
            .HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(scope => scope.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureRoleAssignments(ModelBuilder modelBuilder)
    {
        var assignments = modelBuilder.Entity<RoleAssignment>();

        assignments.Property(assignment => assignment.Role).HasMaxLength(30);
        assignments.ToTable(table => table.HasCheckConstraint("CK_Assignments_ScopedRole", ScopedRoleConstraint));
        assignments.HasIndex(assignment => new { assignment.UserId, assignment.ScopeId, assignment.Role })
            .IsUnique();
        assignments.HasIndex(assignment => new { assignment.UserId, assignment.ScopeId })
            .IsUnique().HasFilter("[IsPrimary] = 1");

        assignments.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(assignment => assignment.UserId);

        assignments.HasOne<Scope>()
            .WithMany()
            .HasForeignKey(assignment => new { assignment.TenantId, assignment.ScopeId })
            .HasPrincipalKey(scope => new { scope.TenantId, scope.Id })
            .OnDelete(DeleteBehavior.Restrict);

        var platformRoles = modelBuilder.Entity<PlatformRoleAssignment>();
        platformRoles.HasKey(role => role.UserId);
        modelBuilder.Entity<AppUser>().HasOne(user => user.PlatformRole)
            .WithOne().HasForeignKey<PlatformRoleAssignment>(role => role.UserId);
        modelBuilder.Entity<AppUser>().Navigation(user => user.PlatformRole).AutoInclude();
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
