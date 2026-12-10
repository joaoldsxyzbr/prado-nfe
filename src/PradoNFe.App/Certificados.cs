using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace PradoNFe.App;

public sealed record InfoCertificado(
    string Thumbprint,
    string Nome,
    string? Cnpj,
    DateTime Validade,
    string Tipo,
    bool Exportavel,
    string Local)
{
    public bool Vencido => Validade < DateTime.Now;
    public override string ToString() =>
        $"{Nome} | CNPJ {Cnpj ?? "?"} | {Tipo} | vence {Validade:dd/MM/yyyy}{(Vencido ? " (VENCIDO)" : "")}";
}

/// <summary>
/// Lê certificados do repositório do Windows. Nunca exporta a chave: só consulta metadados
/// (nome, validade, onde a chave mora) e entrega o objeto para o Windows usar na conexão.
/// </summary>
public static class Certificados
{
    static readonly (StoreLocation Local, string Nome)[] Repositorios =
    {
        (StoreLocation.CurrentUser, "Usuário"),
        (StoreLocation.LocalMachine, "Máquina"),
    };

    public static List<InfoCertificado> Listar()
    {
        var lista = new List<InfoCertificado>();
        foreach (var (local, nome) in Repositorios)
        {
            try
            {
                using var store = new X509Store(StoreName.My, local);
                store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                foreach (var c in store.Certificates)
                {
                    if (!c.HasPrivateKey) continue;
                    var cnpj = CnpjDo(c);
                    if (cnpj is null) continue; // só e-CNPJ ICP-Brasil (ignora localhost, certificados de VPN etc.)
                    var (tipo, exportavel) = TipoChave(c);
                    lista.Add(new InfoCertificado(c.Thumbprint, NomeCurto(c), cnpj, c.NotAfter, tipo, exportavel, nome));
                }
            }
            catch { /* repositório inacessível sem admin: ignora */ }
        }
        return lista
            .GroupBy(i => i.Thumbprint).Select(g => g.First())
            .OrderBy(i => i.Vencido).ThenBy(i => i.Nome)
            .ToList();
    }

    public static X509Certificate2? Abrir(string thumbprint)
    {
        foreach (var (local, _) in Repositorios)
        {
            using var store = new X509Store(StoreName.My, local);
            try { store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly); } catch { continue; }
            var achados = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
            if (achados.Count > 0) return achados[0];
        }
        return null;
    }

    /// <summary>e-CNPJ ICP-Brasil: o CN costuma ser "RAZAO SOCIAL:12345678000199".</summary>
    public static string? CnpjDo(X509Certificate2 c)
    {
        var cn = c.GetNameInfo(X509NameType.SimpleName, false) ?? "";
        var m = Regex.Match(cn, @":(\d{14})\b");
        if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(c.Subject, @"\b(\d{14})\b");
        return m.Success ? m.Groups[1].Value : null;
    }

    static string NomeCurto(X509Certificate2 c)
    {
        var cn = c.GetNameInfo(X509NameType.SimpleName, false) ?? c.Subject;
        var i = cn.IndexOf(':');
        return i > 0 ? cn[..i] : cn;
    }

    /// <summary>Provedores de chave que guardam a chave no próprio Windows (software) = certificado A1.</summary>
    static readonly string[] ProvedoresSoftware =
    {
        "Microsoft Software Key Storage Provider",
        "Microsoft Enhanced Cryptographic Provider",
        "Microsoft Enhanced RSA and AES Cryptographic Provider",
        "Microsoft Strong Cryptographic Provider",
        "Microsoft Base Cryptographic Provider",
        "Microsoft RSA SChannel Cryptographic Provider",
        "Microsoft Platform Crypto Provider", // TPM do próprio PC: sem token, roda sem PIN
    };

    public static bool ProvedorEhSoftware(string? provedor) =>
        !string.IsNullOrWhiteSpace(provedor) &&
        ProvedoresSoftware.Any(p => provedor.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>A1 = chave em software (no Windows). A3 = chave em token/cartão.</summary>
    static (string Tipo, bool Exportavel) TipoChave(X509Certificate2 c)
    {
        try
        {
            // No .NET moderno, mesmo chaves CAPI (CSP) chegam como RSACng; o nome do provedor é o que decide.
            using var rsa = c.GetRSAPrivateKey();
            string? prov = null;
            bool exp = false, hardware = false;
            switch (rsa)
            {
                case RSACng cng:
                    prov = cng.Key.Provider?.Provider;
                    exp = cng.Key.ExportPolicy.HasFlag(CngExportPolicies.AllowExport)
                       || cng.Key.ExportPolicy.HasFlag(CngExportPolicies.AllowPlaintextExport);
                    break;
                case RSACryptoServiceProvider csp:
                    prov = csp.CspKeyContainerInfo.ProviderName;
                    exp = csp.CspKeyContainerInfo.Exportable;
                    hardware = csp.CspKeyContainerInfo.HardwareDevice;
                    break;
            }
            if (!hardware && ProvedorEhSoftware(prov)) return ("A1", exp);
            return (prov is null ? "A3?" : $"A3 ({prov})", exp);
        }
        catch (Exception)
        {
            // Token desconectado ou provedor que exige PIN só para ler metadados.
            return ("A3? (não foi possível ler a chave)", false);
        }
    }
}
