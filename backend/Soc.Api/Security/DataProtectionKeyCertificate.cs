using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Soc.Api.Security;

internal static class DataProtectionKeyCertificate
{
    internal static X509Certificate2? Load(IConfiguration configuration, bool required = false)
    {
        var path = configuration["DataProtection:KeyEncryptionCertificatePath"];
        if (string.IsNullOrWhiteSpace(path))
        {
            return required
                ? throw new InvalidOperationException("DataProtection:KeyEncryptionCertificatePath is verplicht buiten de demo.")
                : null;
        }

        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadPkcs12FromFile(
                path, configuration["DataProtection:KeyEncryptionCertificatePassword"],
                X509KeyStorageFlags.EphemeralKeySet);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException("Het Data Protection-certificaat kan niet worden geopend.");
        }

        using var key = certificate.GetRSAPrivateKey();
        if (key is not null)
        {
            return certificate;
        }

        certificate.Dispose();
        throw new InvalidOperationException("Het Data Protection-certificaat vereist een RSA-privésleutel.");
    }
}
