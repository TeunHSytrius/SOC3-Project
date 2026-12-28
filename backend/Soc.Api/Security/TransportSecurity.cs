using Microsoft.Data.SqlClient;
using System.Net;
using System.Security.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Net.Http.Headers;

namespace Soc.Api.Security;

internal static class TransportSecurity
{
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";

    public static void RequireEncryptedDatabaseConnection(string connectionString)
    {
        SqlConnectionStringBuilder settings;
        try
        {
            settings = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("ConnectionStrings:Soc is ongeldig.");
        }

        if (settings.Encrypt == SqlConnectionEncryptOption.Optional)
        {
            throw new InvalidOperationException("ConnectionStrings:Soc moet buiten de demo SQL-versleuteling vereisen (Encrypt=True of Strict).");
        }
        if (settings.TrustServerCertificate)
        {
            throw new InvalidOperationException("ConnectionStrings:Soc moet buiten de demo het SQL Server-certificaat valideren. Gebruik TrustServerCertificate=False.");
        }
    }

    public static ForwardedHeadersOptions? Configure(WebApplicationBuilder builder, bool demo)
    {
        if (demo && !builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException("Demo:Enabled is alleen toegestaan in de Development-omgeving.");
        }

        if (demo)
        {
            return null;
        }

        // ASP.NET Core's automatic mode accepts forwarded headers without a proxy allowlist.
        if (builder.Configuration.GetValue<bool>("ForwardedHeaders_Enabled"))
        {
            throw new InvalidOperationException(
                "Schakel ASPNETCORE_FORWARDEDHEADERS_ENABLED uit en configureer Security:TrustedProxy.");
        }

        builder.Services.Configure<KestrelServerOptions>(options => options.AddServerHeader = false);
        builder.WebHost.ConfigureKestrel(options => options.ConfigureHttpsDefaults(https =>
            https.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13));

        foreach (var scheme in new[] {
            IdentityConstants.ExternalScheme, IdentityConstants.TwoFactorUserIdScheme,
            IdentityConstants.TwoFactorRememberMeScheme
        })
        {
            builder.Services.PostConfigure<CookieAuthenticationOptions>(scheme, options =>
            {
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Lax;
            });
        }

        var proxyAddress = builder.Configuration["Security:TrustedProxy"];
        if (string.IsNullOrWhiteSpace(proxyAddress))
        {
            return null;
        }

        if (!IPAddress.TryParse(proxyAddress, out var proxy))
        {
            throw new InvalidOperationException("Security:TrustedProxy moet één geldig proxy-IP-adres bevatten.");
        }

        var forwarded = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1,
            RequireHeaderSymmetry = true
        };
        forwarded.KnownIPNetworks.Clear();
        forwarded.KnownProxies.Clear();
        forwarded.KnownProxies.Add(proxy);
        return forwarded;
    }

    public static void UseNonDemo(WebApplication app, ForwardedHeadersOptions? forwarded)
    {
        if (forwarded is not null)
        {
            app.UseForwardedHeaders(forwarded);
        }

        app.Use(async (context, next) =>
        {
            var tls = context.Features.Get<Microsoft.AspNetCore.Connections.Features.ITlsHandshakeFeature>();
            if (!context.Request.IsHttps ||
                (tls is not null && tls.Protocol is not (SslProtocols.Tls12 or SslProtocols.Tls13)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.Headers.CacheControl = "no-store";
                await context.Response.WriteAsJsonAsync(new { message = "HTTPS met TLS 1.2 of hoger is vereist." });
                return;
            }

            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers[HeaderNames.ContentSecurityPolicy] = ContentSecurityPolicy;
                headers[HeaderNames.XContentTypeOptions] = "nosniff";
                headers[HeaderNames.XFrameOptions] = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                return Task.CompletedTask;
            });
            await next();
        });

        app.UseHsts();
    }
}
