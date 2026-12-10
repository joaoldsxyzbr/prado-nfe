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
                    var (tipo, exportavel) = TipoChave(c);
                    lista.Add(new InfoCertificado(c.Thumbprint, NomeCurto(c), CnpjDo(c), c.NotAfter, tipo, exportavel, nome));
                }
            }
            catch { /* repositório inacessível sem admin: ignora */ }
        }
        return lista
            .GroupBy(i => i.Thumbprint).Select(g => g.First())
            .OrderBy(i => i.Cnpj is null).ThenBy(i => i.Vencido).ThenBy(i => i.Nome)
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

    /// <summary>A1 = chave em software (no Windows). A3 = chave em token/cartão.</summary>
    static (string Tipo, bool Exportavel) TipoChave(X509Certificate2 c)
    {
        try
        {
            using var rsa = c.GetRSAPrivateKey();
            switch (rsa)
            {
                case RSACng cng:
                {
                    var prov = cng.Key.Provider?.Provider ?? "";
                    var exp = cng.Key.ExportPolicy.HasFlag(CngExportPolicies.AllowExport)
                           || cng.Key.ExportPolicy.HasFlag(CngExportPolicies.AllowPlaintextExport);
                    var software = prov.Contains("Software", StringComparison.OrdinalIgnoreCase)
                                || prov.Contains("Platform", StringComparison.OrdinalIgnoreCase);
                    return (software ? "A1" : $"A3 ({prov})", exp);
                }
                case RSACryptoServiceProvider csp:
                {
                    var info = csp.CspKeyContainerInfo;
                    var hw = info.HardwareDevice || info.Removable;
                    return (hw ? $"A3 ({info.ProviderName})" : "A1", info.Exportable);
                }
                default:
                    return ("A1?", false);
            }
        }
        catch (Exception)
        {
            // Token desconectado ou provedor que exige PIN só para ler metadados.
            return ("A3? (não foi possível ler a chave)", false);
        }
    }
}
