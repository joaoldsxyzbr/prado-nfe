using System.Xml;
using System.Xml.Linq;

namespace PradoNFe.Core;

/// <summary>Arquivo de conferência: nunca dá a entender que a assinatura ou a autorização foi verificada.</summary>
public sealed class CopiaPortal
{
    public const string Pasta = "conferencia";
    public const string PastaPortal = "Portal";
    public const string Situacao = "Portal · conferência";
    public const int LimiteBytes = 20 * 1024 * 1024;
    readonly byte[] _bytes;
    readonly HashSet<string> _interessados;

    public InfoXml Info { get; }

    CopiaPortal(byte[] bytes, InfoXml info, HashSet<string> interessados)
        => (_bytes, Info, _interessados) = (bytes, info, interessados);

    public static CopiaPortal Ler(byte[] bytes, string? chaveEsperada)
    {
        if (bytes.Length == 0 || bytes.Length > LimiteBytes)
            throw new InvalidDataException("O arquivo do Portal está vazio ou acima do limite.");
        using var entrada = new MemoryStream(bytes);
        using var leitor = XmlReader.Create(entrada, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = LimiteBytes,
        });
        var doc = XDocument.Load(leitor);
        var raiz = doc.Root!;
        XNamespace ns = raiz.Name.Namespace;
        var nfe = ns == "http://www.portalfiscal.inf.br/nfe";
        var cte = ns == "http://www.portalfiscal.inf.br/cte";
        var nome = nfe ? "NFe" : "CTe";
        var corpo = (raiz.Name == ns + nome ? raiz : raiz.Element(ns + nome))?.Element(ns + (nfe ? "infNFe" : "infCte"));
        if ((!nfe && !cte) || corpo is null)
            throw new InvalidDataException("O Portal não entregou um XML completo de NF-e ou CT-e.");
        var info = InfoXml.Ler(doc);
        var id = (string?)corpo.Attribute("Id");
        if (info.Categoria != CategoriaDoc.Completo || !PortalConsulta.ChaveConfere(chaveEsperada, info.Chave)
            || id != nome + info.Chave)
            throw new InvalidDataException("O XML não corresponde à chave consultada.");

        // Nunca usar o emitente ou CNPJs que apenas aparecem em texto livre.
        var papeis = nfe ? new[] { "dest", "autXML" } : new[] { "dest", "rem", "exped", "receb", "autXML" };
        var interessados = corpo.Elements().Where(e => e.Name.Namespace == ns && papeis.Contains(e.Name.LocalName))
            .Select(e => (string?)e.Element(ns + "CNPJ"))
            .Concat(cte ? new[] { (string?)corpo.Element(ns + "ide")?.Element(ns + "toma4")?.Element(ns + "CNPJ") } : Array.Empty<string?>())
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
        return new(bytes.ToArray(), info, interessados);
    }

    public IReadOnlyList<string> Candidatas(IEnumerable<string> cnpjs) =>
        cnpjs.Where(_interessados.Contains).Distinct(StringComparer.Ordinal).ToArray();

    public string Salvar(Armazenamento armazenamento, string cnpjConfirmado)
    {
        if (cnpjConfirmado.Length != 14 || !cnpjConfirmado.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'Z'))
            throw new InvalidDataException("Empresa inválida.");
        var mes = Info.Data?.ToString("yyyy-MM") ?? "sem-data";
        return SalvarEm(Path.Combine(armazenamento.Raiz, cnpjConfirmado, Info.Tipo.ToString(), mes, Pasta));
    }

    public string Baixar(Armazenamento armazenamento) => SalvarEm(Path.Combine(armazenamento.Raiz, PastaPortal));

    string SalvarEm(string pasta)
    {
        Directory.CreateDirectory(pasta);
        var alvo = Path.Combine(pasta, Info.Chave + ".xml");
        if (File.Exists(alvo)) return alvo;
        var temporario = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(temporario, _bytes);
            try { File.Move(temporario, alvo); }
            catch (IOException) when (File.Exists(alvo)) { /* mantém a primeira cópia */ }
        }
        finally { if (File.Exists(temporario)) File.Delete(temporario); }
        return alvo;
    }

    public static bool CaminhoDeConferencia(string caminho)
    {
        var pasta = Path.GetFileName(Path.GetDirectoryName(caminho));
        return string.Equals(pasta, Pasta, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(pasta, PastaPortal, StringComparison.OrdinalIgnoreCase);
    }
}
