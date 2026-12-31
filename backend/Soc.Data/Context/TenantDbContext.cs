using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Soc.Data.Entities;

namespace Soc.Data.Context;

public sealed class TenantDbContext : DbContext
{
    internal const string SharedSchema = "workflow";

    public TenantDbContext(DbContextOptions<TenantDbContext> options, string schema, Guid? sharedTenantId = null)
        : base(options)
    {
        if (!Regex.IsMatch(schema, "^tenant_[a-f0-9]{32}$"))
        {
            throw new ArgumentException("Invalid schema", nameof(schema));
        }

        if (sharedTenantId.HasValue && (sharedTenantId == Guid.Empty || schema != $"tenant_{sharedTenantId:N}"))
        {
            throw new ArgumentException("Invalid tenant identity", nameof(sharedTenantId));
        }

        Schema = schema;
        SharedTenantId = sharedTenantId;
        TenantId = sharedTenantId ?? Guid.ParseExact(schema.AsSpan("tenant_".Length), "N");
    }

    public Guid TenantId { get; }

    internal Guid? SharedTenantId { get; }
    internal string StorageSchema => SharedTenantId.HasValue ? SharedSchema : Schema;

    public string Schema
    {
        get;
    }

    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<ResearchCase> Cases => Set<ResearchCase>();
    public DbSet<Investigation> Investigations => Set<Investigation>();
    public DbSet<CaseEvent> CaseEvents => Set<CaseEvent>();
    public DbSet<Observable> Observables => Set<Observable>();
    public DbSet<TenantAudit> Audit => Set<TenantAudit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(StorageSchema);

        ConfigureApplicationGeneratedIds(modelBuilder);
        if (SharedTenantId.HasValue)
        {
            ConfigureSharedEntities(modelBuilder);
        }
        else
        {
            modelBuilder.Entity<TenantAudit>().Ignore(audit => audit.ActorType)
                .Ignore(audit => audit.Result).Ignore(audit => audit.ObjectType).Ignore(audit => audit.ObjectId);
        }

        ConfigureAlerts(modelBuilder);
        ConfigureCases(modelBuilder);
        ConfigureInvestigations(modelBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateTenantWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidateTenantWrites();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ValidateTenantWrites()
    {
        if (ChangeTracker.Entries<TenantAudit>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit records are append-only.");
        }

        if (SharedTenantId is not Guid tenantId)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var tenant = entry.Property("TenantId");
            if (entry.Entity is Scope || (Guid?)tenant.CurrentValue != tenantId ||
                (entry.State != EntityState.Added && (Guid?)tenant.OriginalValue != tenantId))
            {
                throw new InvalidOperationException("The selected tenant context cannot write this record.");
            }
        }
    }

    private void ConfigureSharedEntities(ModelBuilder modelBuilder)
    {
        var scope = modelBuilder.Entity<Scope>();
        scope.ToTable("Scopes", "platform", table => table.ExcludeFromMigrations());
        scope.HasAlternateKey(item => new { item.TenantId, item.Id });
        scope.HasQueryFilter(item => item.TenantId == SharedTenantId);

        ConfigureSharedTenant<Alert>(modelBuilder);
        ConfigureSharedTenant<AlertEvent>(modelBuilder);
        ConfigureSharedTenant<ResearchCase>(modelBuilder);
        ConfigureSharedTenant<Investigation>(modelBuilder);
        ConfigureSharedTenant<CaseEvent>(modelBuilder);
        ConfigureSharedTenant<Observable>(modelBuilder);
        ConfigureSharedTenant<TenantAudit>(modelBuilder);

        ConfigureSharedScope<Alert>(modelBuilder);
        ConfigureSharedScope<ResearchCase>(modelBuilder);
        ConfigureSharedScope<Investigation>(modelBuilder);
        ConfigureSharedScope<CaseEvent>(modelBuilder);
        ConfigureSharedScope<Observable>(modelBuilder);
        ConfigureSharedScope<TenantAudit>(modelBuilder);
    }

    private void ConfigureSharedTenant<TEntity>(ModelBuilder modelBuilder) where TEntity : class
    {
        var entity = modelBuilder.Entity<TEntity>();
        entity.Property<Guid>("TenantId").ValueGeneratedOnAdd()
            .HasValueGenerator((_, _) => new TenantIdGenerator());
        entity.HasKey("TenantId", "Id");
        entity.HasQueryFilter(row => EF.Property<Guid>(row, "TenantId") == SharedTenantId);
    }

    private static void ConfigureSharedScope<TEntity>(ModelBuilder modelBuilder) where TEntity : class =>
        modelBuilder.Entity<TEntity>().HasOne<Scope>().WithMany()
            .HasForeignKey("TenantId", "ScopeId")
            .HasPrincipalKey(nameof(Scope.TenantId), nameof(Scope.Id))
            .OnDelete(DeleteBehavior.Restrict);

    private sealed class TenantIdGenerator : ValueGenerator<Guid>
    {
        public override bool GeneratesTemporaryValues => false;
        public override bool GeneratesStableValues => true;
        public override Guid Next(EntityEntry entry) => ((TenantDbContext)entry.Context).SharedTenantId!.Value;
    }

    private static void ConfigureApplicationGeneratedIds(ModelBuilder modelBuilder)
    {
        // The application assigns IDs to new records; SQL Server generates RowVersion.
        modelBuilder.Entity<Alert>().Property(alert => alert.Id).ValueGeneratedNever();
        modelBuilder.Entity<AlertEvent>().Property(alertEvent => alertEvent.Id).ValueGeneratedNever();
        modelBuilder.Entity<ResearchCase>().Property(ticket => ticket.Id).ValueGeneratedNever();
        modelBuilder.Entity<Investigation>().Property(investigation => investigation.Id).ValueGeneratedNever();
        modelBuilder.Entity<CaseEvent>().Property(caseEvent => caseEvent.Id).ValueGeneratedNever();
        modelBuilder.Entity<Observable>().Property(observable => observable.Id).ValueGeneratedNever();
        modelBuilder.Entity<TenantAudit>().Property(audit => audit.Id).ValueGeneratedNever();
    }

    private void ConfigureAlerts(ModelBuilder modelBuilder)
    {
        var alerts = modelBuilder.Entity<Alert>();

        alerts.ToTable(table => table.HasCheckConstraint(
            "CK_Alert_Deadline", "[Deadline] >= [CreatedAt]"));

        alerts.Property(alert => alert.RowVersion).IsRowVersion();
        alerts.Property(alert => alert.ExternalEventId).HasMaxLength(200);
        alerts.Property(alert => alert.PayloadHash).HasMaxLength(64);
        alerts.Property(alert => alert.Status).HasConversion<string>();
        alerts.Property(alert => alert.Priority).HasConversion<string>();

        // Keep in sync with TenantDbFactory.Classification.cs, which upgrades existing schemas and shared tables (US-07).
        alerts.Property(alert => alert.ClassificationCategory).HasMaxLength(50);
        alerts.Property(alert => alert.ClassificationSeverity).HasMaxLength(50);
        alerts.Property(alert => alert.ClassificationImpact).HasMaxLength(50);
        alerts.Property(alert => alert.ClassificationFindings).HasMaxLength(4000);
        alerts.Property(alert => alert.ClassificationReason).HasMaxLength(2000);

        if (SharedTenantId.HasValue)
        {
            alerts.HasIndex("TenantId", nameof(Alert.SourceIntegrationId), nameof(Alert.ExternalEventId))
                .IsUnique()
                .HasFilter("[SourceIntegrationId] IS NOT NULL AND [ExternalEventId] IS NOT NULL");
            alerts.HasIndex("TenantId", nameof(Alert.ScopeId), nameof(Alert.CreatedAt));
            alerts.HasOne(alert => alert.Case).WithMany(ticket => ticket.Alerts)
                .HasForeignKey("TenantId", nameof(Alert.ScopeId), nameof(Alert.CaseId))
                .HasPrincipalKey("TenantId", nameof(ResearchCase.ScopeId), nameof(ResearchCase.Id))
                .OnDelete(DeleteBehavior.Restrict);
            alerts.HasMany(alert => alert.History).WithOne()
                .HasForeignKey("TenantId", nameof(AlertEvent.AlertId));
            return;
        }

        alerts.HasIndex(alert => new { alert.SourceIntegrationId, alert.ExternalEventId })
            .IsUnique()
            .HasFilter("[SourceIntegrationId] IS NOT NULL AND [ExternalEventId] IS NOT NULL");

        alerts.HasIndex(alert => new { alert.ScopeId, alert.CreatedAt });

        alerts.HasOne(alert => alert.Case)
            .WithMany(ticket => ticket.Alerts)
            .HasForeignKey(alert => new { alert.ScopeId, alert.CaseId })
            .HasPrincipalKey(ticket => new { ticket.ScopeId, ticket.Id })
            .HasConstraintName("FK_Alerts_Cases_ScopeId_CaseId")
            .OnDelete(DeleteBehavior.Restrict);

        alerts.HasMany(alert => alert.History)
            .WithOne()
            .HasForeignKey(alertEvent => alertEvent.AlertId);
    }

    private void ConfigureInvestigations(ModelBuilder modelBuilder)
    {
        var investigations = modelBuilder.Entity<Investigation>();
        investigations.Property(investigation => investigation.RowVersion).IsRowVersion();
        investigations.Property(investigation => investigation.Status).HasConversion<string>();

        if (SharedTenantId.HasValue)
        {
            investigations.HasOne(investigation => investigation.Ticket)
                .WithOne(ticket => ticket.Investigation)
                .HasForeignKey<Investigation>("TenantId", nameof(Investigation.ScopeId), nameof(Investigation.CaseId))
                .HasPrincipalKey<ResearchCase>("TenantId", nameof(ResearchCase.ScopeId), nameof(ResearchCase.Id))
                .OnDelete(DeleteBehavior.Restrict);
            return;
        }

        investigations.HasOne(investigation => investigation.Ticket)
            .WithOne(ticket => ticket.Investigation)
            .HasForeignKey<Investigation>(investigation => new { investigation.ScopeId, investigation.CaseId })
            .HasPrincipalKey<ResearchCase>(ticket => new { ticket.ScopeId, ticket.Id })
            .HasConstraintName("FK_Investigations_Cases_ScopeId_CaseId")
            .OnDelete(DeleteBehavior.Restrict);
    }

    private void ConfigureCases(ModelBuilder modelBuilder)
    {
        var cases = modelBuilder.Entity<ResearchCase>();

        cases.ToTable(table => table.HasCheckConstraint(
            "CK_Case_Deadline", "[Deadline] >= [CreatedAt]"));

        cases.Property(ticket => ticket.RowVersion).IsRowVersion();
        cases.Property(ticket => ticket.Status).HasConversion<string>();
        cases.Property(ticket => ticket.Priority).HasConversion<string>();

        if (SharedTenantId.HasValue)
        {
            cases.HasIndex("TenantId", nameof(ResearchCase.ScopeId));
            cases.HasAlternateKey("TenantId", nameof(ResearchCase.ScopeId), nameof(ResearchCase.Id));
            cases.HasMany(ticket => ticket.Entries).WithOne()
                .HasForeignKey("TenantId", nameof(CaseEvent.ScopeId), nameof(CaseEvent.CaseId))
                .HasPrincipalKey("TenantId", nameof(ResearchCase.ScopeId), nameof(ResearchCase.Id));
            cases.HasMany(ticket => ticket.Observables).WithOne()
                .HasForeignKey("TenantId", nameof(Observable.ScopeId), nameof(Observable.CaseId))
                .HasPrincipalKey("TenantId", nameof(ResearchCase.ScopeId), nameof(ResearchCase.Id));
            return;
        }

        cases.HasIndex(ticket => ticket.ScopeId);

        cases.HasAlternateKey(ticket => new { ticket.ScopeId, ticket.Id })
            .HasName("AK_Cases_ScopeId_Id");

        cases.HasMany(ticket => ticket.Entries)
            .WithOne()
            .HasForeignKey(caseEvent => new { caseEvent.ScopeId, caseEvent.CaseId })
            .HasPrincipalKey(ticket => new { ticket.ScopeId, ticket.Id })
            .HasConstraintName("FK_CaseEvents_Cases_ScopeId_CaseId");

        cases.HasMany(ticket => ticket.Observables)
            .WithOne()
            .HasForeignKey(observable => new { observable.ScopeId, observable.CaseId })
            .HasPrincipalKey(ticket => new { ticket.ScopeId, ticket.Id })
            .HasConstraintName("FK_Observables_Cases_ScopeId_CaseId");
    }
}
