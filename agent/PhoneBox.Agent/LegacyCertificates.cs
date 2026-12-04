using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.AccessControl;
using System.Security.Principal;

namespace PhoneBox.Agent;

internal static class LegacyCertificates
{
    // Provision once in a private directory; refuse to overwrite any existing material.
    internal static void Create(string host, string dir)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Contains('/') || host.Contains(':') && !IPAddress.TryParse(host, out _))
            throw new ArgumentException("Expected a DNS hostname or IP address.");
        dir = Path.GetFullPath(dir);
        if (Directory.Exists(dir) || File.Exists(dir)) throw new IOException("Choose a new certificate directory.");
        var synced = new[] { Environment.GetEnvironmentVariable("OneDrive"), Environment.GetEnvironmentVariable("OneDriveConsumer"), Environment.GetEnvironmentVariable("OneDriveCommercial") };
        foreach (var root in synced.Where(x => !string.IsNullOrWhiteSpace(x)))
            if (dir.StartsWith(Path.GetFullPath(root!).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Certificate directory must not be inside OneDrive.");
        for (var parent = Directory.GetParent(dir); parent is not null; parent = parent.Parent)
        {
            if (Directory.Exists(Path.Combine(parent.FullName, ".git")) || File.Exists(Path.Combine(parent.FullName, ".git")))
                throw new IOException("Certificate directory must not be inside a Git worktree.");
            if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Certificate directory must not be beneath a symbolic link or reparse point.");
        }
        if (OperatingSystem.IsWindows())
        {
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            var owner = WindowsIdentity.GetCurrent().User ?? throw new IOException("Cannot identify the current user.");
            security.SetOwner(owner);
            security.AddAccessRule(new FileSystemAccessRule(owner, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(dir).Create(security);
            if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Certificate directory is a reparse point.");
            var actual = new DirectoryInfo(dir).GetAccessControl();
            if (!actual.AreAccessRulesProtected || !owner.Equals(actual.GetOwner(typeof(SecurityIdentifier))))
                throw new IOException("Certificate directory has an unsafe owner or inherited permissions.");
            foreach (FileSystemAccessRule rule in actual.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                if (rule.AccessControlType == AccessControlType.Allow && !owner.Equals(rule.IdentityReference))
                    throw new IOException("Certificate directory grants access to another principal.");
        }
        else
        {
            Directory.CreateDirectory(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            if (File.GetUnixFileMode(dir) != (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute))
                throw new IOException("Certificate directory permissions are not 0700.");
        }
        var caPath = Path.Combine(dir, "legacy-ca.pfx");
        var publicPath = Path.Combine(dir, "legacy-ca.cer");
        var serverPath = Path.Combine(dir, "legacy-server.pfx");
        if (File.Exists(caPath) || File.Exists(publicPath) || File.Exists(serverPath))
            throw new IOException("Certificate material already exists; select a new private directory.");
        using var caKey = RSA.Create(3072);
        var caReq = new CertificateRequest("CN=PhoneBox Legacy Local CA", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        caReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        caReq.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        caReq.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(caReq.PublicKey, false));
        using var ca = caReq.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddYears(10));
        using var key = RSA.Create(2048);
        var req = new CertificateRequest("CN=PhoneBox Legacy", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        req.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(ca, true, false));
        var san = new SubjectAlternativeNameBuilder();
        if (IPAddress.TryParse(host, out var ip)) san.AddIpAddress(ip); else san.AddDnsName(host);
        req.CertificateExtensions.Add(san.Build());
        using var unsigned = req.Create(ca, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(365), RandomNumberGenerator.GetBytes(16));
        using var server = unsigned.CopyWithPrivateKey(key);
        using (var output = CreatePrivateNew(caPath)) output.Write(ca.Export(X509ContentType.Pfx));
        using (var output = CreatePrivateNew(serverPath)) output.Write(server.Export(X509ContentType.Pfx));
        using (var output = new FileStream(publicPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) output.Write(ca.Export(X509ContentType.Cert));
    }

    internal static void ValidatePrivateServerFile(string path)
    {
        path = Path.GetFullPath(path);
        foreach (var root in new[] { Environment.GetEnvironmentVariable("OneDrive"), Environment.GetEnvironmentVariable("OneDriveConsumer"), Environment.GetEnvironmentVariable("OneDriveCommercial") }.Where(x => !string.IsNullOrWhiteSpace(x)))
            if (path.StartsWith(Path.GetFullPath(root!).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Private certificate must not be inside OneDrive.");
        for (var parent = Directory.GetParent(path); parent is not null; parent = parent.Parent)
        {
            if (Directory.Exists(Path.Combine(parent.FullName, ".git")) || File.Exists(Path.Combine(parent.FullName, ".git"))) throw new IOException("Private certificate must not be inside a Git worktree.");
            if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Private certificate must not be beneath a reparse point.");
        }
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Certificate file is a link.");
        if (OperatingSystem.IsWindows())
        {
            var acl = new FileInfo(path).GetAccessControl();
            var owner = WindowsIdentity.GetCurrent().User ?? throw new IOException("Cannot identify the current user.");
            if (!acl.AreAccessRulesProtected || !owner.Equals(acl.GetOwner(typeof(SecurityIdentifier))))
                throw new IOException("Private certificate ACL is not owner-only.");
            foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                if (rule.AccessControlType == AccessControlType.Allow && !owner.Equals(rule.IdentityReference))
                    throw new IOException("Private certificate ACL grants access to another principal.");
        }
        else if ((File.GetUnixFileMode(path) & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) != 0)
            throw new IOException("Private certificate file is accessible to other users.");
    }

    private static FileStream CreatePrivateNew(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            var security = new FileSecurity();
            security.SetAccessRuleProtection(true, false);
            var owner = WindowsIdentity.GetCurrent().User ?? throw new IOException("Cannot identify the current user.");
            security.SetOwner(owner);
            security.AddAccessRule(new FileSystemAccessRule(owner, FileSystemRights.FullControl, AccessControlType.Allow));
            return new FileInfo(path).Create(FileMode.CreateNew, FileSystemRights.FullControl, FileShare.None, 4096, FileOptions.None, security);
        }
        return new FileStream(path, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
    }
}
