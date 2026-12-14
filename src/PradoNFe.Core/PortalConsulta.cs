namespace PradoNFe.Core;

public static class PortalConsulta
{
    public static string? EscolherChave(IEnumerable<string> chaves, IEnumerable<string> selecionadas)
    {
        var candidatas = chaves.Distinct(StringComparer.Ordinal).ToArray();
        if (candidatas.Length == 1) return candidatas[0];
        var escolha = selecionadas.Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return escolha.Length == 1 && candidatas.Contains(escolha[0], StringComparer.Ordinal) ? escolha[0] : null;
    }

    public static bool HostOficial(string? host) => host?.ToLowerInvariant() is
        "nfe.fazenda.gov.br" or "www.nfe.fazenda.gov.br" or "cte.fazenda.gov.br" or "www.cte.fazenda.gov.br";

    public static bool EnderecoOficial(string? endereco) =>
        Uri.TryCreate(endereco, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 && HostOficial(uri.Host);

    public static bool ChaveConfere(string? esperada, string? recebida) =>
        recebida is { Length: 44 } && recebida.All(c => c is >= '0' and <= '9') &&
        (esperada is null || string.Equals(esperada, recebida, StringComparison.Ordinal));
}
