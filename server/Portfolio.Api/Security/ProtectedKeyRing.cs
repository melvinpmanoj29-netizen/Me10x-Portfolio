using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;

namespace Portfolio.Api.Security;

/// <summary>Configures the same certificate-protected key ring for the API and trusted provisioning tools.</summary>
public static class ProtectedKeyRing
{
    public const string ApplicationName = "ME10X.Administration.v1";

    public static X509Certificate2 LoadCertificate(string? path, string? password)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("A key-encryption certificate path and password are required.");
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password);
        if (!certificate.HasPrivateKey || certificate.NotBefore.ToUniversalTime() > DateTime.UtcNow || certificate.NotAfter.ToUniversalTime() <= DateTime.UtcNow) { certificate.Dispose(); throw new InvalidOperationException("The key-encryption certificate must have a current private key."); }
        return certificate;
    }

    public static IDataProtectionBuilder Configure(IDataProtectionBuilder builder, string? directory, X509Certificate2 certificate)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory) || !Directory.Exists(directory)) throw new InvalidOperationException("An existing absolute key-ring directory is required.");
        return builder.SetApplicationName(ApplicationName).PersistKeysToFileSystem(new DirectoryInfo(directory)).ProtectKeysWithCertificate(certificate);
    }
}
