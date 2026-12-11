using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class GoogleMapsScraperTlsTests
{
    [Fact]
    public void Windows_trusted_roots_are_exported_for_bundled_node()
    {
        if (!OperatingSystem.IsWindows()) return;
        var method = typeof(GoogleMapsScraperImportService).GetMethod("PrepareWindowsCaBundle",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        var path = (string)method.Invoke(null, null)!;
        var pem = File.ReadAllText(path);
        Assert.Contains("-----BEGIN CERTIFICATE-----", pem);
        var certificate = X509Certificate2.CreateFromPem(pem);
        using var roots = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        roots.Open(OpenFlags.ReadOnly);
        using var machineRoots = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
        machineRoots.Open(OpenFlags.ReadOnly);
        Assert.True(roots.Certificates.Find(X509FindType.FindByThumbprint, certificate.Thumbprint, false).Count > 0 ||
            machineRoots.Certificates.Find(X509FindType.FindByThumbprint, certificate.Thumbprint, false).Count > 0);
    }
}
