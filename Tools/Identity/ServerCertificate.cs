// Windows .NET Framework 4.8 helper. The Unity Mono runtime doesn't implement
// CertificateRequest. The host reads stdout through a private anonymous pipe.
// No arguments, key imports, certificate-store changes or network calls.
using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

static class ServerCertificate
{
    static int Main()
    {
        if (!Console.IsOutputRedirected) return 2;
        try
        {
            var settings = new CngKeyCreationParameters {
                ExportPolicy = CngExportPolicies.AllowPlaintextExport | CngExportPolicies.AllowExport
            };
            settings.Parameters.Add(new CngProperty("Length", BitConverter.GetBytes(2048), CngPropertyOptions.None));
            using (var key = CngKey.Create(CngAlgorithm.Rsa, null, settings))
            using (var rsa = new RSACng(key))
            {
                if (rsa.KeySize != 2048) return 3;
                var request = new CertificateRequest("CN=vorne.local", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                var names = new SubjectAlternativeNameBuilder();
                names.AddDnsName("vorne.local");
                request.CertificateExtensions.Add(names.Build());
                request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
                request.CertificateExtensions.Add(new X509KeyUsageExtension(
                    X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
                var serverAuth = new OidCollection();
                serverAuth.Add(new Oid("1.3.6.1.5.5.7.3.1"));
                request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(serverAuth, false));
                DateTimeOffset now = DateTimeOffset.UtcNow;
                using (var cert = request.CreateSelfSigned(now.AddHours(-1), now.AddYears(5)))
                {
                    Console.WriteLine(Convert.ToBase64String(cert.RawData));
                    var bytes = key.Export(CngKeyBlobFormat.Pkcs8PrivateBlob);
                    Console.WriteLine(Convert.ToBase64String(bytes));
                    Array.Clear(bytes, 0, bytes.Length);
                }
            }
            return 0;
        }
        catch (CryptographicException) { return 4; }
    }
}
