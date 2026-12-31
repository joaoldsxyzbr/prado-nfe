using System.Security.Cryptography.X509Certificates;

namespace PradoNFe.Services;

public class CertInfo
{
    public string Subject { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Cnpj { get; set; } = "";
    public string Nome { get; set; } = "";
    public DateTime NotBefore { get; set; }
    public DateTime NotAfter { get; set; }
    public bool Valid { get; set; }
    public string SerialNumber { get; set; } = "";
}

public static class CertService
{
    public static CertInfo ReadPfx(string pfxPath, string senha)
    {
        // X509Certificate2 lê .pfx/.p12 nativamente — sem senha na linha de comando
        var cert = new X509Certificate2(
            pfxPath,
            senha,
            X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);

        var info = new CertInfo
        {
            Subject = cert.Subject,
            Issuer = cert.Issuer,
            NotBefore = cert.NotBefore,
            NotAfter = cert.NotAfter,
            Valid = DateTime.Now >= cert.NotBefore && DateTime.Now <= cert.NotAfter,
            SerialNumber = cert.SerialNumber,
        };

        // Extrai CNPJ e nome do subject (formato ICP-Brasil: CN=Nome:CNPJ, O=..., etc.)
        info.Nome = GetNamePart(cert.Subject, "O") ?? GetNamePart(cert.Subject, "CN") ?? "";
        info.Cnpj = ExtractCnpj(cert.Subject);

        return info;
    }

    private static string? GetNamePart(string subject, string key)
    {
        foreach (var part in subject.Split(',', StringSplitOptions.TrimEntries))
        {
            if (part.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
                return part.Substring(key.Length + 1);
        }
        return null;
    }

    private static string ExtractCnpj(string subject)
    {
        // Procura sequência de 14 dígitos no subject (CNPJ)
        var digits = new string(subject.Where(char.IsDigit).ToArray());
        // CNPJ aparece como sequência de 14 dígitos; pecorre o subject por partes
        foreach (var part in subject.Split(new[] { ',', ':', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var d = new string(part.Where(char.IsDigit).ToArray());
            if (d.Length == 14) return d;
        }
        // fallback: procura nos dígitos consolidados
        if (digits.Length >= 14)
        {
            // heurística: pega uma janela de 14 dígitos
            for (int i = 0; i + 14 <= digits.Length; i++)
            {
                var window = digits.Substring(i, 14);
                if (IsValidCnpjFormat(window)) return window;
            }
        }
        return "";
    }

    private static bool IsValidCnpjFormat(string s)
    {
        // rejeita sequências com todos os dígitos iguais (inválidas)
        return s.Length == 14 && s.Distinct().Count() > 1;
    }
}
