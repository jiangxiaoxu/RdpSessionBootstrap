using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

internal static class RdpCertificate
{
    internal static string Resolve(string? savedSha256)
    {
        using var store = new X509Store("Remote Desktop", StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        var certificates = store.Certificates;
        try
        {
            var local = IPGlobalProperties.GetIPGlobalProperties();
            string host = local.HostName;
            string? fqdn = string.IsNullOrEmpty(local.DomainName) ? null : host + "." + local.DomainName;
            return Select(certificates.Cast<X509Certificate2>(), savedSha256, DateTime.Now, host, fqdn, ReadBinding);
        }
        finally
        {
            foreach (X509Certificate2 certificate in certificates) certificate.Dispose();
        }
    }

    internal static string Select(IEnumerable<X509Certificate2> certificates, string? savedSha256,
        DateTime now, string hostName, string? fqdn, Func<(int Type, string? Sha1)> readBinding)
    {
        var valid = certificates.Where(c => c.NotBefore <= now && now < c.NotAfter).ToArray();
        if (valid.Length == 0) throw new InvalidOperationException(@"LocalMachine\Remote Desktop 中没有有效期内的证书.");
        if (savedSha256 == null && valid.Length != 1)
            throw new InvalidOperationException("无法唯一确定本机 RDP 证书, 安装已停止.");
        if (valid.Length == 1)
        {
            string hash = valid[0].GetCertHashString(HashAlgorithmName.SHA256);
            if (savedSha256 == null || hash.Equals(savedSha256, StringComparison.OrdinalIgnoreCase)) return hash;
        }

        // 换证期间新旧证书可能同时有效. SHA-1 仅用于定位本机监听器绑定的证书.
        var (type, sha1) = readBinding();
        var bound = valid.Where(c => c.Thumbprint.Equals(sha1, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (bound.Length != 1)
            throw new InvalidOperationException(@"无法在 LocalMachine\Remote Desktop 中唯一匹配 RDP-tcp 绑定的有效证书.");

        var certificate = bound[0];
        string sha256 = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        if (sha256.Equals(savedSha256, StringComparison.OrdinalIgnoreCase)) return sha256;
        if (type != 1 || !certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData))
            throw new InvalidOperationException($"RDP-tcp 证书已变更, 仅支持自动更新 Windows 默认自签证书 (HashType={type}).");
        if (!certificate.MatchesHostname(hostName, allowWildcards: false) &&
            (string.IsNullOrEmpty(fqdn) || !certificate.MatchesHostname(fqdn, allowWildcards: false)))
            throw new InvalidOperationException("RDP-tcp 新证书的主机名与本机不符.");
        return sha256;
    }

    static (int Type, string? Sha1) ReadBinding()
    {
        const string path = @"winmgmts:{impersonationLevel=impersonate,authenticationLevel=pktPrivacy}!" +
            @"\\.\root\CIMV2\TerminalServices:Win32_TSGeneralSetting.TerminalName=""RDP-tcp""";
        try
        {
            object listener = Marshal.BindToMoniker(path);
            try
            {
                object? Read(string name) => listener.GetType().InvokeMember(name, BindingFlags.GetProperty, null, listener, null);
                return (Convert.ToInt32(Read("SSLCertificateSHA1HashType")), Read("SSLCertificateSHA1Hash") as string);
            }
            finally { Marshal.ReleaseComObject(listener); }
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"无法通过本机 WMI 读取 RDP-tcp 证书绑定 (0x{e.HResult:X8}). {e.Message}", e);
        }
    }
}
