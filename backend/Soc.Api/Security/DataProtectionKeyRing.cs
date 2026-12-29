using System.Security.Cryptography.X509Certificates;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Logging.Abstractions;

namespace Soc.Api.Security;

internal static class DataProtectionKeyRing
{
    private static readonly XNamespace DataProtection = "http://schemas.asp.net/2015/03/dataProtection";
    private static readonly XName RequiresEncryption = DataProtection + "requiresEncryption";
    private static readonly XName EncryptedSecret = DataProtection + "encryptedSecret";

    public static DirectoryInfo? ReadPath(IConfiguration configuration, bool required)
    {
        var path = configuration["DataProtection:KeyPath"];
        if (!string.IsNullOrWhiteSpace(path))
        {
            return new DirectoryInfo(path);
        }

        return required
            ? throw new InvalidOperationException("DataProtection:KeyPath is verplicht buiten de demo.")
            : null;
    }

    public static void RequireEncryptedKeys(DirectoryInfo directory)
    {
        directory.Create();
        foreach (var file in directory.EnumerateFiles("*.xml"))
        {
            var key = ReadKey(file);
            if (key is not null && (PlaintextSecrets(key).Any() || !key.Descendants(EncryptedSecret).Any()))
            {
                throw new InvalidOperationException(
                    "De Data Protection-sleutelmap bevat onbeschermde sleutels. Voer eerst protect-data-protection-keys uit.");
            }
        }
    }

    // Run offline with all writers stopped. Rewrap key material without changing the key ID, descriptor or dates.
    public static int ProtectExistingKeys(DirectoryInfo directory, X509Certificate2 certificate)
    {
        if (!directory.Exists)
        {
            throw new InvalidOperationException("De bestaande Data Protection-sleutelmap ontbreekt.");
        }

        var encryptor = new CertificateXmlEncryptor(certificate, NullLoggerFactory.Instance);
        var count = 0;
        foreach (var file in directory.EnumerateFiles("*.xml"))
        {
            var key = ReadKey(file);
            if (key is null)
            {
                continue;
            }

            var plaintext = PlaintextSecrets(key).ToArray();
            if (plaintext.Length == 0)
            {
                if (!key.Descendants(EncryptedSecret).Any())
                {
                    throw new InvalidOperationException("Een Data Protection-sleutel heeft een onbekend formaat.");
                }

                continue;
            }

            foreach (var secret in plaintext)
            {
                var protectedSecret = encryptor.Encrypt(secret);
                secret.ReplaceWith(new XElement(EncryptedSecret,
                    new XAttribute("decryptorType", protectedSecret.DecryptorType.AssemblyQualifiedName!),
                    protectedSecret.EncryptedElement));
            }

            ReplaceFile(file, key);
            count++;
        }

        return count;
    }

    private static IEnumerable<XElement> PlaintextSecrets(XElement key) =>
        key.Descendants().Where(element => (string?)element.Attribute(RequiresEncryption) == "true");

    private static XElement? ReadKey(FileInfo file)
    {
        try
        {
            using var stream = file.OpenRead();
            var element = XElement.Load(stream);
            return element.Name == "key" ? element : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
        {
            throw new InvalidOperationException("Een Data Protection-bestand kan niet veilig worden gelezen.");
        }
    }

    private static void ReplaceFile(FileInfo file, XElement key)
    {
        var path = Path.Combine(file.DirectoryName!, $".soc-key-{Guid.NewGuid():N}.tmp");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using (var stream = new FileStream(path, options))
            {
                key.Save(stream);
                stream.Flush(flushToDisk: true);
            }

            File.Move(path, file.FullName, overwrite: true);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
