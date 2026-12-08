using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

var path = args.Length > 0
   ? args[0]
   : Environment.GetEnvironmentVariable("DVMIG_CERTIFICATE_PATH");

if (string.IsNullOrWhiteSpace(path))
{
    Console.Error.WriteLine(
       "Usage: dotnet run --project scripts/entra/import-certificate -- <pfx-path>"
    );
    Console.Error.WriteLine(
       "Or set DVMIG_CERTIFICATE_PATH (for example via sv run)."
    );

    return 1;
}

if (!File.Exists(path))
{
    Console.Error.WriteLine($"Certificate file not found: {path}");
    return 1;
}

var password = Environment.GetEnvironmentVariable("DVMIG_CERTIFICATE_PASSWORD");

using var cert = string.IsNullOrEmpty(password)
   ? X509CertificateLoader.LoadPkcs12FromFile(
      path,
      ReadOnlySpan<char>.Empty,
      X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet
   )
   : X509CertificateLoader.LoadPkcs12FromFile(
      path,
      password.AsSpan(),
      X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet
   );

using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
store.Open(OpenFlags.ReadWrite);
store.Add(cert);
store.Close();

Console.WriteLine($"Imported thumbprint: {cert.Thumbprint}");

return 0;