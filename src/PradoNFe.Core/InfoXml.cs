using System.Globalization;
using System.Xml.Linq;

namespace PradoNFe.Core;

/// <summary>Dados mínimos extraídos de um XML de NF-e/CT-e, resumo ou evento.</summary>
public sealed record InfoXml(
    string Raiz,
    CategoriaDoc Categoria,
    TipoDoc Tipo,
    string? Chave,
    DateTimeOffset? Data,
    string? TpEvento,
    string? NSeqEvento,
    string? CSitNFe,
    string? Emitente,
    string? CnpjEmitente,
    decimal? Valor,
    string? Numero)
{
    public static InfoXml Ler(string xml) => Ler(XDocument.Parse(xml));

    public static InfoXml Ler(XDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var raiz = doc.Root?.Name.LocalName ?? throw new InvalidDataException("XML sem elemento raiz.");

        string? V(string nome) => doc.Descendants().FirstOrDefault(e => e.Name.LocalName == nome)?.Value;
        string? VDentro(string pai, string nome) =>
            doc.Descendants().FirstOrDefault(e => e.Name.LocalName == pai)?
               .Elements().FirstOrDefault(e => e.Name.LocalName == nome)?.Value;

        DateTimeOffset? Data(params string[] nomes)
        {
            foreach (var n in nomes)
                if (V(n) is { } s && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                    return d;
            return null;
        }

        decimal? Dec(string? s) =>
            decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

        switch (raiz)
        {
            case "nfeProc":
            case "NFe":
                return new InfoXml(raiz, CategoriaDoc.Completo, TipoDoc.NFe,
                    Chave: ChaveDoId(doc, "infNFe", "NFe") ?? V("chNFe"),
                    Data: Data("dhEmi", "dEmi"),
                    null, null, null,
                    Emitente: VDentro("emit", "xNome"),
                    CnpjEmitente: VDentro("emit", "CNPJ") ?? VDentro("emit", "CPF"),
                    Valor: Dec(VDentro("ICMSTot", "vNF")),
                    Numero: VDentro("ide", "nNF"));

            case "resNFe":
                return new InfoXml(raiz, CategoriaDoc.Resumo, TipoDoc.NFe,
                    Chave: V("chNFe"),
                    Data: Data("dhEmi"),
                    null, null,
                    CSitNFe: V("cSitNFe"),
                    Emitente: V("xNome"),
                    CnpjEmitente: V("CNPJ") ?? V("CPF"),
                    Valor: Dec(V("vNF")),
                    Numero: null);

            case "procEventoNFe":
            case "resEvento":
                return new InfoXml(raiz, CategoriaDoc.Evento, TipoDoc.NFe,
                    Chave: V("chNFe"),
                    Data: Data("dhEvento", "dhRecbto"),
                    TpEvento: V("tpEvento"),
                    NSeqEvento: V("nSeqEvento"),
                    null, null, null, null, null);

            case "cteProc":
            case "cteOSProc":
            case "CTe":
                return new InfoXml(raiz, CategoriaDoc.Completo, TipoDoc.CTe,
                    Chave: ChaveDoId(doc, "infCte", "CTe") ?? V("chCTe"),
                    Data: Data("dhEmi", "dEmi"),
                    null, null, null,
                    Emitente: VDentro("emit", "xNome"),
                    CnpjEmitente: VDentro("emit", "CNPJ") ?? VDentro("emit", "CPF"),
                    Valor: Dec(VDentro("vPrest", "vTPrest")),
                    Numero: VDentro("ide", "nCT"));

            case "resCTe":
                return new InfoXml(raiz, CategoriaDoc.Resumo, TipoDoc.CTe,
                    Chave: V("chCTe"), Data: Data("dhEmi", "dEmi"), null, null, null,
                    Emitente: V("xNome"), CnpjEmitente: V("CNPJ"), Valor: Dec(V("vTPrest")), Numero: null);

            case "procEventoCTe":
                return new InfoXml(raiz, CategoriaDoc.Evento, TipoDoc.CTe,
                    Chave: V("chCTe"),
                    Data: Data("dhEvento", "dhRegEvento"),
                    TpEvento: V("tpEvento"),
                    NSeqEvento: V("nSeqEvento"),
                    null, null, null, null, null);

            default:
                return new InfoXml(raiz, CategoriaDoc.Outro, raiz.Contains("CTe", StringComparison.OrdinalIgnoreCase) ? TipoDoc.CTe : TipoDoc.NFe,
                    V("chNFe") ?? V("chCTe"), null, null, null, null, null, null, null, null);
        }
    }

    static string? ChaveDoId(XDocument doc, string elemento, string prefixo)
    {
        var id = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == elemento)?.Attribute("Id")?.Value;
        return id is not null && id.StartsWith(prefixo) ? id[prefixo.Length..] : null;
    }
}
