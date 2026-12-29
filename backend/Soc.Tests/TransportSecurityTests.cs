using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Soc.Api.Security;
using Soc.Data.Context;
using Soc.Data.Entities;

namespace Soc.Tests;

public class TransportSecurityTests : IDisposable
{
    private const string CsrfPath = "/api/v1/auth/csrf";
    private const string CertificatePassword = "synthetic-pfx-password";
    private readonly DirectoryInfo testDirectory = Directory.CreateTempSubdirectory("soc-key-config");

    public void Dispose() => testDirectory.Delete(recursive: true);

    [Theory]
    [InlineData(null)]
    [InlineData("192.0.2.10")]
    public async Task NonDemoRejectsHttpEvenWithForwardedHeadersFromUntrustedPeer(string? proxy)
    {
        await using var application = CreateApplication(proxy: proxy);
        ListenOnLoopback(application);
        using var client = CreateClient(application);
        using var request = new HttpRequestMessage(HttpMethod.Get, CsrfPath);
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "192.0.2.20");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task TrustedProxyMustForwardHttps()
    {
        await using var application = CreateApplication(proxy: "127.0.0.1");
        ListenOnLoopback(application);
        using var client = CreateClient(application);
        using (var response = await client.GetAsync(CsrfPath))
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, CsrfPath);
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "192.0.2.20");
        using var proxiedResponse = await client.SendAsync(request);

        AssertSecureResponse(proxiedResponse);
    }

    [Fact]
    public async Task DirectTls12SetsHeadersAndSecureCookies()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=soc.test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
        await using var application = CreateApplication();
        SslProtocols? allowedProtocols = null;
        ListenOnLoopback(application, certificate, https => allowedProtocols = https.SslProtocols);
        using var client = CreateClient(application, new HttpClientHandler
        {
            SslProtocols = SslProtocols.Tls12,
            ServerCertificateCustomValidationCallback = (_, peer, _, _) =>
                peer?.GetCertHashString() == certificate.GetCertHashString()
        });

        using var response = await client.GetAsync(CsrfPath);
        AssertSecureResponse(response);
        Assert.Equal(SslProtocols.Tls12 | SslProtocols.Tls13, allowedProtocols);

        using var openApi = await client.GetAsync("/openapi/v1.json");
        openApi.EnsureSuccessStatusCode();
        using var specification = await System.Text.Json.JsonDocument.ParseAsync(await openApi.Content.ReadAsStreamAsync());
        Assert.True(specification.RootElement.GetProperty("paths").TryGetProperty(CsrfPath, out _));

        var cookieOptions = application.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>();
        foreach (var scheme in new[] {
            IdentityConstants.ApplicationScheme, IdentityConstants.ExternalScheme,
            IdentityConstants.TwoFactorUserIdScheme, IdentityConstants.TwoFactorRememberMeScheme
        })
        {
            var cookie = cookieOptions.Get(scheme).Cookie;
            Assert.True(cookie.HttpOnly);
            Assert.Equal(CookieSecurePolicy.Always, cookie.SecurePolicy);
            Assert.Equal(SameSiteMode.Lax, cookie.SameSite);
        }
    }

    [Fact]
    public async Task ProductionRefusesDemoConfiguration()
    {
        await using var application = CreateApplication(demo: true);
        var exception = Assert.Throws<InvalidOperationException>(() => _ = application.Services);
        Assert.Contains("Demo:Enabled is alleen toegestaan", exception.Message);
    }

    [Fact]
    public async Task NonDemoRefusesGlobalForwardedHeaderMode()
    {
        await using var application = CreateApplication(automaticForwarding: true);
        var exception = Assert.Throws<InvalidOperationException>(() => _ = application.Services);
        Assert.Contains("ASPNETCORE_FORWARDEDHEADERS_ENABLED", exception.Message);
    }

    [Theory]
    [InlineData("Encrypt=False")]
    [InlineData("Encrypt=Optional")]
    public async Task NonDemoRefusesOptionalSqlEncryption(string encryptionSetting)
    {
        const string passwordMarker = "SyntheticSql41Password";
        await using var application = CreateApplication(connectionString:
            $"Server=127.0.0.1;Database=TransportTest;User Id=fixture;Password={passwordMarker};{encryptionSetting}");

        var exception = Assert.Throws<InvalidOperationException>(() => _ = application.Services);

        Assert.Contains("SQL-versleuteling", exception.Message);
        Assert.DoesNotContain(passwordMarker, exception.ToString());
    }

    [Fact]
    public async Task NonDemoRefusesToBypassSqlCertificateValidation()
    {
        const string passwordMarker = "SyntheticSql41Password";
        await using var application = CreateApplication(connectionString:
            $"Server=127.0.0.1;Database=TransportTest;User Id=fixture;Password={passwordMarker};Encrypt=True;TrustServerCertificate=True");

        var exception = Assert.Throws<InvalidOperationException>(() => _ = application.Services);
        Assert.Contains("TrustServerCertificate=False", exception.Message);
        Assert.DoesNotContain(passwordMarker, exception.ToString());
    }

    [Theory]
    [InlineData("DataProtection:KeyPath")]
    [InlineData("DataProtection:KeyEncryptionCertificatePath")]
    public async Task NonDemoRequiresPersistentProtectedKeyStorage(string requiredSetting)
    {
        await using var application = CreateApplication(extraConfiguration: new Dictionary<string, string?>
        {
            [requiredSetting] = ""
        });

        var exception = Assert.Throws<InvalidOperationException>(() => _ = application.Services);
        Assert.Contains(requiredSetting, exception.Message);
    }

    [Fact]
    public async Task ExistingPlaintextKeysMustBeRewrappedAndRemainUsable()
    {
        var path = testDirectory.CreateSubdirectory("legacy-keys");
        var oldProvider = DataProtectionProvider.Create(path, configuration => configuration.SetApplicationName("SOC3"));
        var protectedValue = oldProvider.CreateProtector("synthetic-existing-2fa").Protect("existing-synthetic-value");
        var keyFile = Assert.Single(path.GetFiles("key-*.xml"));
        var originalId = (string?)XElement.Load(keyFile.FullName).Attribute("id");
        Assert.NotNull(originalId);

        var settings = KeySettings(path.FullName);
        await using (var insecure = CreateApplication(extraConfiguration: settings))
        {
            var exception = Assert.Throws<InvalidOperationException>(() => _ = insecure.Services);
            Assert.Contains("protect-data-protection-keys", exception.Message);
        }

        using var certificate = DataProtectionKeyCertificate.Load(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), required: true)!;
        Assert.Equal(1, DataProtectionKeyRing.ProtectExistingKeys(path, certificate));
        Assert.Equal(0, DataProtectionKeyRing.ProtectExistingKeys(path, certificate));
        var rewrapped = XElement.Load(keyFile.FullName);
        Assert.Equal(originalId, (string?)rewrapped.Attribute("id"));
        Assert.Contains(rewrapped.Descendants(), element => element.Name.LocalName == "EncryptedData");
        Assert.DoesNotContain(rewrapped.Descendants(), element => element.Name.LocalName == "masterKey");

        await using var application = CreateApplication(extraConfiguration: settings);
        var recovered = application.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("synthetic-existing-2fa").Unprotect(protectedValue);
        Assert.Equal("existing-synthetic-value", recovered);
    }

    [SqlServerFact]
    public async Task SqlConnectionRejectsCertificateForAnotherHost()
    {
        var settings = new SqlConnectionStringBuilder(SqlServerTestDatabase.CreateConnectionString())
        {
            InitialCatalog = "master",
            TrustServerCertificate = false
        };

        await using (var verified = new SqlConnection(settings.ConnectionString))
        {
            await verified.OpenAsync();
        }

        settings.HostNameInCertificate = "wrong-host.soc.test";
        await using var wrongHost = new SqlConnection(settings.ConnectionString);
        await Assert.ThrowsAsync<SqlException>(() => wrongHost.OpenAsync());
    }

    [SqlServerFact]
    public async Task ProductionIdentityPersistsAHashAndAProtectedAuthenticatorKey()
    {
        const string testPassword = "Synthetic41!Password";
        await using var application = CreateApplication(connectionString: SqlServerTestDatabase.CreateConnectionString());
        await using var scope = application.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SocDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        try
        {
            await database.Database.MigrateAsync();
            var encryption = await database.Database.SqlQueryRaw<string>(
                "SELECT encrypt_option AS [Value] FROM sys.dm_exec_connections WHERE session_id = @@SPID").SingleAsync();
            Assert.Equal("TRUE", encryption);
            var user = new AppUser { UserName = "us41-synthetic@example.test", Email = "us41-synthetic@example.test" };
            Assert.True((await users.CreateAsync(user, testPassword)).Succeeded);
            Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
            var expectedKey = await users.GetAuthenticatorKeyAsync(user);
            Assert.False(string.IsNullOrEmpty(expectedKey));

            database.ChangeTracker.Clear();
            var persisted = await users.FindByIdAsync(user.Id.ToString());
            Assert.NotNull(persisted);
            Assert.False(string.IsNullOrEmpty(persisted.PasswordHash));
            Assert.DoesNotContain(testPassword, persisted.PasswordHash);
            Assert.True(await users.CheckPasswordAsync(persisted, testPassword));
            Assert.False(await users.CheckPasswordAsync(persisted, "DifferentSynthetic41!Password"));

            var storedToken = await database.Set<IdentityUserToken<Guid>>().AsNoTracking()
                .SingleAsync(token => token.UserId == user.Id);
            Assert.False(string.IsNullOrEmpty(storedToken.Value));
            Assert.DoesNotContain(expectedKey!, storedToken.Value);
            Assert.Equal(expectedKey, await users.GetAuthenticatorKeyAsync(persisted));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task ConfiguredCertificateEncryptsPersistedKeysAndAllowsRestart()
    {
        var directory = Directory.CreateTempSubdirectory("soc-key-encryption");
        try
        {
            const string password = "synthetic-pfx-password";
            var certificatePath = Path.Combine(directory.FullName, "key-encryption.pfx");
            var keyPath = Path.Combine(directory.FullName, "keys");
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=soc-key-test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
            File.WriteAllBytes(certificatePath, cert.Export(X509ContentType.Pfx, password));
            var settings = new Dictionary<string, string?>
            {
                ["DataProtection:KeyPath"] = keyPath,
                ["DataProtection:KeyEncryptionCertificatePath"] = certificatePath,
                ["DataProtection:KeyEncryptionCertificatePassword"] = password
            };

            string protectedValue;
            await using (var first = CreateApplication(extraConfiguration: settings))
            {
                protectedValue = first.Services.GetRequiredService<IDataProtectionProvider>()
                    .CreateProtector("storage-test").Protect("synthetic-value");
            }

            var keyFile = Assert.Single(Directory.GetFiles(keyPath, "*.xml"));
            var document = XDocument.Load(keyFile);
            Assert.Contains(document.Descendants(), element => element.Name.LocalName == "EncryptedData");
            Assert.DoesNotContain(document.Descendants(), element => element.Name.LocalName == "masterKey");

            await using var restarted = CreateApplication(extraConfiguration: settings);
            var recovered = restarted.Services.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("storage-test").Unprotect(protectedValue);
            Assert.Equal("synthetic-value", recovered);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private WebApplicationFactory<Program> CreateApplication(
        string? proxy = null, bool demo = false, bool automaticForwarding = false,
        string? connectionString = null, IReadOnlyDictionary<string, string?>? extraConfiguration = null)
    {
        var configuration = KeySettings(Path.Combine(testDirectory.FullName, "keys"));
        foreach (var (key, value) in extraConfiguration ?? new Dictionary<string, string?>())
        {
            configuration[key] = value;
        }

        return new TransportApplication(proxy, demo, automaticForwarding, connectionString, configuration);
    }

    private Dictionary<string, string?> KeySettings(string keyPath)
    {
        var certificatePath = Path.Combine(testDirectory.FullName, "test-storage.pfx");
        if (!File.Exists(certificatePath))
        {
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=soc-storage-test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
            File.WriteAllBytes(certificatePath, cert.Export(X509ContentType.Pfx, CertificatePassword));
        }

        return new Dictionary<string, string?>
        {
            ["DataProtection:KeyPath"] = keyPath,
            ["DataProtection:KeyEncryptionCertificatePath"] = certificatePath,
            ["DataProtection:KeyEncryptionCertificatePassword"] = CertificatePassword
        };
    }

    // Supply startup settings before Program reads them and before the host is built.
    private sealed class TransportApplication(
        string? proxy, bool demo, bool automaticForwarding, string? connectionString,
        IReadOnlyDictionary<string, string?>? extraConfiguration) : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["environment"] = "Production",
                    ["ConnectionStrings:Soc"] = connectionString ?? "Server=127.0.0.1;Database=TransportTest;Integrated Security=true",
                    ["AllowedHosts"] = "soc.test",
                    ["Demo:Enabled"] = demo.ToString(),
                    ["Security:TrustedProxy"] = proxy ?? "",
                    ["ForwardedHeaders_Enabled"] = automaticForwarding.ToString()
                }));
            if (extraConfiguration is not null)
            {
                builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(extraConfiguration));
            }
            return base.CreateHost(builder);
        }
    }

    private static void ListenOnLoopback(
        WebApplicationFactory<Program> application,
        X509Certificate2? certificate = null,
        Action<HttpsConnectionAdapterOptions>? inspectHttps = null) =>
        application.UseKestrel(options => options.Listen(IPAddress.Loopback, 0, listen =>
        {
            if (certificate is not null)
            {
                listen.UseHttps(https =>
                {
                    https.ServerCertificate = certificate;
                    inspectHttps?.Invoke(https);
                });
            }
        }));

    private static HttpClient CreateClient(WebApplicationFactory<Program> application, HttpClientHandler? handler = null)
    {
        var addresses = application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        var client = new HttpClient(handler ?? new HttpClientHandler())
        {
            BaseAddress = new Uri(addresses.Addresses.Single())
        };
        client.DefaultRequestHeaders.Host = "soc.test";
        return client;
    }

    private static void AssertSecureResponse(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("frame-ancestors 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Contains("camera=()", Assert.Single(response.Headers.GetValues("Permissions-Policy")));
        Assert.StartsWith("max-age=", Assert.Single(response.Headers.GetValues("Strict-Transport-Security")));

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.Contains("; secure", cookie);
        Assert.Contains("; httponly", cookie);
        Assert.Contains("; samesite=lax", cookie);
    }
}
