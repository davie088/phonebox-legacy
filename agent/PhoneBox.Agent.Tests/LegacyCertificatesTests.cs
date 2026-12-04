using System.Security.AccessControl;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LegacyCertificatesTests
{
    [Fact]
    public void PublicCertificateContainsNoPrivateKeyAndProvisioningDoesNotOverwrite()
    {
        var path = Path.Combine(Path.GetTempPath(), "phonebox-legacy-cert-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            LegacyCertificates.Create("127.0.0.1", path);
            using var certificate = X509CertificateLoader.LoadCertificateFromFile(Path.Combine(path, "legacy-ca.cer"));
            Assert.False(certificate.HasPrivateKey);
            Assert.Throws<IOException>(() => LegacyCertificates.Create("127.0.0.1", path));
            if (OperatingSystem.IsWindows())
            {
                var owner = WindowsIdentity.GetCurrent().User;
                var directoryAcl = new DirectoryInfo(path).GetAccessControl();
                Assert.True(directoryAcl.AreAccessRulesProtected);
                foreach (FileSystemAccessRule rule in directoryAcl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                    if (rule.AccessControlType == AccessControlType.Allow) Assert.Equal(owner, rule.IdentityReference);
                foreach (var name in new[] { "legacy-ca.pfx", "legacy-server.pfx" })
                {
                    var file = Path.Combine(path, name);
                    var acl = new FileInfo(file).GetAccessControl();
                    Assert.True(acl.AreAccessRulesProtected);
                    foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                        if (rule.AccessControlType == AccessControlType.Allow) Assert.Equal(owner, rule.IdentityReference);
                    LegacyCertificates.ValidatePrivateServerFile(file);
                }
            }
            else Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(path, "legacy-ca.pfx")));
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }
}
