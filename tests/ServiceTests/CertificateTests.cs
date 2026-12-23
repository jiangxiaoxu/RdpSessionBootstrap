using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

internal static class CertificateTests
{
    const string Host = "TEST-HOST";
    const string Fqdn = "test-host.example.test";
    static readonly DateTimeOffset Now = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);

    internal static void Run()
    {
        using var old = Create(Host, -20, 1);
        using var renewed = Create(Host, 0, 30);
        using var expired = Create(Host, -30, 0);
        using var future = Create(Host, 1, 31);
        using var domain = Create(Fqdn, -1, 30);
        using var other = Create("other.example.test", -1, 30);
        using var wildcard = Create("*.example.test", -1, 30);
        using var issued = Create(Host, -1, 30, selfSigned: false);
        string saved = Sha256(old);

        Check("安装时只有一张有效证书", [expired, old, future], null, saved);
        Check("安装时存在多张有效证书", [old, renewed], null, null);
        Check("固定指纹仍有效", [old], saved.ToLowerInvariant(), saved);
        Check("证书均不在有效期内", [expired, future], Sha256(expired), null);

        Check("过期后自动续期", [expired, renewed], Sha256(expired), Sha256(renewed), (1, renewed.Thumbprint));
        Check("新证书使用本机域名", [domain], saved, Sha256(domain), (1, domain.Thumbprint.ToLowerInvariant()));
        Check("重叠期仍绑定旧证书", [renewed, old], saved, saved, (3, old.Thumbprint));
        Check("重叠期已绑定新证书", [old, renewed], saved, Sha256(renewed), (1, renewed.Thumbprint));

        Check("绑定已过期", [expired, renewed], saved, null, (1, expired.Thumbprint));
        Check("绑定缺失", [renewed], saved, null, (1, null));
        Check("绑定不唯一", [renewed, renewed], saved, null, (1, renewed.Thumbprint));
        Check("新证书绑定类型错误", [renewed], saved, null, (3, renewed.Thumbprint));
        Check("新证书由其他颁发者签发", [issued], saved, null, (1, issued.Thumbprint));
        Check("新证书主机名不符", [other], saved, null, (1, other.Thumbprint));
        Check("新证书使用通配符", [wildcard], saved, null, (1, wildcard.Thumbprint));
    }

    static string Sha256(X509Certificate2 cert) => cert.GetCertHashString(HashAlgorithmName.SHA256);

    static X509Certificate2 Create(string name, int from, int until, bool selfSigned = true)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256);
        if (selfSigned) return request.CreateSelfSigned(Now.AddDays(from), Now.AddDays(until));
        using var issuer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return request.Create(new X500DistinguishedName("CN=Test Issuer"), X509SignatureGenerator.CreateForECDsa(issuer),
            Now.AddDays(from), Now.AddDays(until), new byte[] { 1 });
    }

    // expected 为 null 时应拒绝选择, binding 为 null 时不应查询 WMI.
    static void Check(string name, X509Certificate2[] certificates, string? saved, string? expected,
        (int Type, string? Sha1)? binding = null)
    {
        int reads = 0;
        (int Type, string? Sha1) ReadBinding()
        {
            reads++;
            return binding ?? throw new Exception($"{name} 不应查询 WMI.");
        }

        try
        {
            string actual = RdpCertificate.Select(certificates, saved, Now.LocalDateTime, Host, Fqdn, ReadBinding);
            if (expected == null || actual != expected) throw new Exception($"{name} 返回了意外的证书指纹.");
        }
        catch (InvalidOperationException) when (expected == null) { }
        if (reads != (binding == null ? 0 : 1)) throw new Exception($"{name} 查询 WMI 的次数不符.");
    }
}
