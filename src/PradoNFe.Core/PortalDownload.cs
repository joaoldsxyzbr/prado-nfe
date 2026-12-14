using System.Text.RegularExpressions;
namespace PradoNFe.Core;

public sealed class PortalDownload
{
    public const string Aviso = "Para fazer o download é necessário possuir um certificado digital. Clique em Ok para iniciar o download.";
    static string Normalizar(string t) => Regex.Replace(t, @"\s+", " ").Trim().Normalize();
    public static bool Origem(string? uri) => Uri.TryCreate(uri, UriKind.Absolute, out var u)
        && u.Scheme == "https" && u.IsDefaultPort && u.UserInfo.Length == 0
        && u.Host == "www.nfe.fazenda.gov.br" && u.AbsolutePath.StartsWith("/portal/", StringComparison.OrdinalIgnoreCase);
    public static bool Confirma(bool tentativa, bool certificado, bool confirm, string pagina, string solicitante, string mensagem) =>
        tentativa && certificado && confirm && Origem(pagina) && Origem(solicitante)
        && string.Equals(pagina, solicitante, StringComparison.Ordinal)
        && string.Equals(Normalizar(mensagem), Aviso, StringComparison.Ordinal);
}
