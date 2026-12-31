using Soc.Api.Diagnostics;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using System.Threading.RateLimiting;
using Soc.Api.Security;
using Soc.Api.Controllers;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Soc.Data.Context;
using Soc.Data.Entities;
using Soc.Business.Services;
using Soc.Business.Repositories;
using Soc.Business.Security;

var adoptBaseline = args is ["adopt-baseline"];
var upgradeTenantSchemas = args is ["upgrade-tenant-schemas"];
var migrateSharedStorage = args is ["migrate-shared-tenant-storage"];
var recoverInvestigation = args is ["recover-tenant-investigation", _, _];
var importDomain = args is ["import-domain", _];
var protectExistingKeys = args is ["protect-data-protection-keys"];
var bindingFile = args is ["plan-domain-import" or "import-domain", var path] ? path : null;
var builder = WebApplication.CreateBuilder(adoptBaseline || upgradeTenantSchemas || migrateSharedStorage || recoverInvestigation || protectExistingKeys || bindingFile is not null ? [] : args);

if (protectExistingKeys)
{
    var directory = DataProtectionKeyRing.ReadPath(builder.Configuration, required: true)!;
    using var certificate = DataProtectionKeyCertificate.Load(builder.Configuration, required: true)!;
    var count = DataProtectionKeyRing.ProtectExistingKeys(directory, certificate);
    Console.WriteLine($"Data Protection-sleutels opnieuw versleuteld: {count}.");
    return;
}
var connection = builder.Configuration.GetConnectionString("Soc") ?? throw new InvalidOperationException("ConnectionStrings:Soc ontbreekt.");
var demo = builder.Configuration.GetValue<bool>("Demo:Enabled");
if (!demo || !builder.Environment.IsDevelopment())
{
    TransportSecurity.RequireEncryptedDatabaseConnection(connection);
}
if (adoptBaseline)
{
    var options = new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options;
    await using var database = new SocDbContext(options);
    await PlatformDomainBaseline.AdoptAsync(database);
    Console.WriteLine("SOC-baseline is geregistreerd.");
    return;
}

if (bindingFile is not null)
{
    await using var input = File.OpenRead(bindingFile);
    var bindings = await System.Text.Json.JsonSerializer.DeserializeAsync<DomainCustomerBinding[]>(
        input, System.Text.Json.JsonSerializerOptions.Web)
        ?? throw new InvalidOperationException("Het koppelbestand moet een JSON-array bevatten.");
    var options = new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options;
    await using var database = new SocDbContext(options);
    object report = importDomain
        ? await DomainWorkflowImporter.ImportAsync(database, new TenantDbFactory(connection, useSharedTables: true), bindings)
        : await DomainWorkflowImportPlan.PrepareAsync(database, bindings);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(report,
        new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerOptions.Web) { WriteIndented = true }));
    return;
}

if (migrateSharedStorage)
{
    var options = new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options;
    await using var database = new SocDbContext(options);
    if (!(await database.Database.GetAppliedMigrationsAsync()).Any() ||
        (await database.Database.GetPendingMigrationsAsync()).Any())
    {
        throw new InvalidOperationException("Pas eerst de platform- en domeinmigraties toe volgens docs/INSTALLATIE.md.");
    }

    var tenants = await new TenantDbFactory(connection, useSharedTables: true).MigrateSharedStorageAsync(database);
    Console.WriteLine($"Gedeelde workflowopslag gereed. Aantal overgezette klantschema's {tenants}.");
    return;
}

if (upgradeTenantSchemas || recoverInvestigation)
{
    var options = new DbContextOptionsBuilder<SocDbContext>().UseSqlServer(connection).Options;
    await using var database = new SocDbContext(options);
    if (!(await database.Database.GetAppliedMigrationsAsync()).Any() ||
        (await database.Database.GetPendingMigrationsAsync()).Any())
    {
        throw new InvalidOperationException("Pas eerst de platform- en domeinmigraties toe volgens docs/INSTALLATIE.md.");
    }

    var factory = new TenantDbFactory(connection);
    if (await factory.IsSharedStorageReadyAsync(database))
    {
        throw new InvalidOperationException("Gebruik de oude klantschemacommando's vóór de overgang naar gedeelde opslag.");
    }

    if (recoverInvestigation)
    {
        if (!Guid.TryParse(args[1], out var tenantId) || !Guid.TryParse(args[2], out var caseId) || caseId == Guid.Empty)
        {
            throw new InvalidOperationException("Gebruik recover-tenant-investigation <tenant-guid> <case-guid>.");
        }

        var tenant = await database.Tenants.AsNoTracking().SingleAsync(item => item.Id == tenantId);
        await factory.UpgradeSchemaAsync(tenant, caseId);
        Console.WriteLine($"Onderzoek aanwezig voor case {caseId} in {tenant.SchemaName}.");
        return;
    }

    foreach (var tenant in await database.Tenants.AsNoTracking().OrderBy(item => item.Id).ToListAsync())
    {
        var unresolved = await factory.UpgradeSchemaAsync(tenant);
        Console.WriteLine($"Klantschema {tenant.SchemaName} is bijgewerkt.");
        foreach (var caseId in unresolved)
        {
            Console.WriteLine($"HeldForReview InvalidLegacyCaseScope {tenant.SchemaName} {caseId}");
        }
    }

    return;
}

var forwardedHeaders = TransportSecurity.Configure(builder, demo);
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("SOC3");
var keyDirectory = DataProtectionKeyRing.ReadPath(builder.Configuration, required: !demo);
using var keyEncryptionCertificate = DataProtectionKeyCertificate.Load(builder.Configuration, required: !demo);
if (keyDirectory is not null)
{
    if (!demo)
    {
        DataProtectionKeyRing.RequireEncryptedKeys(keyDirectory);
    }

    dataProtection.PersistKeysToFileSystem(keyDirectory);
}

if (keyEncryptionCertificate is not null)
{
    dataProtection.ProtectKeysWithCertificate(keyEncryptionCertificate);
}
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = demo ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "local",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 12,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});
builder.Services.AddDbContext<SocDbContext>(options => options.UseSqlServer(connection));
builder.Services.AddSingleton(new TenantDbFactory(connection, useSharedTables: true));
builder.Services.AddIdentity<AppUser, IdentityRole<Guid>>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
})
.AddEntityFrameworkStores<SocDbContext>()
.AddDefaultTokenProviders()
.AddTokenProvider<SocTwoFactorTokenProvider>(SocTwoFactorTokenProvider.ProviderName);
builder.Services.AddScoped<IUserStore<AppUser>, ProtectedUserStore>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = demo ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = 401;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = 403;
        return Task.CompletedTask;
    };
});
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddOpenApi();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<ITwoFactorRepository, SqlTwoFactorRepository>();
builder.Services.AddScoped<ISecretProtector, DataProtectionSecretProtector>();
builder.Services.AddScoped<ITwoFactorService, TwoFactorService>();
builder.Services.AddScoped<SocService>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<AdministrationService>();
builder.Services.AddScoped<UserManagementService>();
builder.Services.AddScoped<RolePolicy>();
builder.Services.AddScoped<ScopedRoleService>();
builder.Services.AddScoped<ApiKeyService>();
builder.Services.AddScoped<WorkQueueService>();
builder.Services.AddScoped<SlaPolicyCatalog>();
builder.Services.AddScoped<SlaReportingService>();
builder.Services.AddScoped<TicketAssignmentService>();
builder.Services.AddScoped<TicketWorkflow>();
builder.Services.AddScoped<ClassificationService>();
builder.Services.AddScoped<IApiKeyValidator, ApiKeyValidator>();
builder.Services.AddScoped<AlertIngestService>();
builder.Services.AddSingleton<ApiErrorLog>();
var app = builder.Build();
if (!demo)
{
    TransportSecurity.UseNonDemo(app, forwardedHeaders);
}

app.UseMiddleware<ApiErrorMiddleware>();
app.UseStatusCodePages(async statusContext =>
{
    var context = statusContext.HttpContext;
    if (!context.Request.Path.StartsWithSegments("/api"))
    {
        return;
    }
    await context.Response.WriteAsJsonAsync(new
    {
        message = ApiErrorMiddleware.Reason(context.Response.StatusCode),
        traceId = context.TraceIdentifier
    });
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
// A browser tab that was signed in as a different user must not use a newly shared cookie.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/v1") &&
        context.Request.Headers.TryGetValue("X-SOC-User", out var expectedUserId) &&
        context.User.Identity?.IsAuthenticated == true)
    {
        var actualUserId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!string.Equals(expectedUserId.ToString(), actualUserId, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "De sessie is gewijzigd. Log opnieuw in.",
                traceId = context.TraceIdentifier
            });
            return;
        }
    }
    await next();
});
app.UseRateLimiter();
// Browser mutations require CSRF protection.
// External alert ingestion uses mandatory API-key validation.
app.Use(async (context, next) =>
{
    bool isMutation = HttpMethods.IsPost(context.Request.Method) ||
        HttpMethods.IsPatch(context.Request.Method);
    bool isApi = context.Request.Path.StartsWithSegments("/api/v1");

    var controllerAction = context.GetEndpoint()?
        .Metadata.GetMetadata<ControllerActionDescriptor>();

    bool isAlertIngest =
        HttpMethods.IsPost(context.Request.Method) &&
        controllerAction?.ControllerTypeInfo.AsType() ==
            typeof(AlertIngestController) &&
        controllerAction?.MethodInfo.Name ==
            nameof(AlertIngestController.Receive);

    if (isMutation && isApi && !isAlertIngest)
    {
        try
        {
            await context.RequestServices.GetRequiredService<IAntiforgery>()
                .ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "Ongeldige CSRF-token. Vernieuw de pagina.",
                traceId = context.TraceIdentifier
            });
            return;
        }
    }

    await next();
});
app.UseAuthorization();
app.MapControllers();
app.MapOpenApi();
app.MapGet("/api/v1/health", async (SocDbContext database) =>
{
    if (await database.Database.CanConnectAsync())
    {
        return Results.Ok(new
        {
            status = "ok"
        });
    }

    return Results.Json(
        new
        {
            status = "unavailable",
            message = "SQL Server niet bereikbaar."
        },
        statusCode: 503);
});
app.MapFallback("/api/{**path}", (HttpContext context) =>
{
    context.Response.StatusCode = 404;
    return Task.CompletedTask;
});
app.MapFallbackToFile("index.html");
if (demo)
{
    app.Logger.LogInformation("SOC-demo initialiseren: database, klantschema's en demoaccounts.");
    for (var attempt = 1; ; attempt++)
    {
        using var scope = app.Services.CreateScope();
        try
        {
            await PlatformDomainBaseline.MigrateForStartupAsync(scope.ServiceProvider.GetRequiredService<SocDbContext>());
            await scope.ServiceProvider.GetRequiredService<SocService>().InitializeAsync();
            app.Logger.LogInformation("SOC-demo gereed.");
            break;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (attempt < 30 && ex.Number is -2 or 53 or 64 or 233 or 258 or 10053 or 10054 or 10060 or 10061 or 11001)
        {
            app.Logger.LogWarning("SQL Server niet bereikbaar (poging {Attempt}/30, SQL-code {Code}).", attempt, ex.Number);
            await Task.Delay(3000);
        }
        catch (Exception ex)
        {
            app.Logger.LogError(
                "SOC-demo initialisatie mislukt ({ExceptionType}, SQL-code {SqlCode}). Controleer SQL-configuratie en bestaande schema's. Verwijder geen volumes om de fout te maskeren.",
                ex.GetType().Name, (ex as Microsoft.Data.SqlClient.SqlException)?.Number);
            throw;
        }
    }
}
app.Run();

public partial class Program;
