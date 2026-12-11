using System.Globalization;
using System.Xml.Linq;

namespace PradoNFe.Core;

public sealed record ItemConferencia(
    string Codigo, string Descricao, string Unidade, decimal? Quantidade,
    decimal? ValorUnitario, decimal? ValorTotal, string? CodigoInterno = null);

/// <summary>Projeção somente para conferência. Não edita o XML nem alimenta o DANFE fiscal.</summary>
public sealed record ConferenciaInterna(InfoXml Nota, string? Destinatario, IReadOnlyList<ItemConferencia> Itens)
{
    public static ConferenciaInterna Ler(XDocument xml, Verduras? verduras = null)
    {
        var nota = InfoXml.Ler(xml);
        if (nota.Tipo != TipoDoc.NFe || nota.Categoria != CategoriaDoc.Completo)
            throw new InvalidDataException("A conferência interna precisa do XML completo da NF-e.");

        var raiz = xml.Root!;
        var nfe = raiz.Name.LocalName == "NFe" ? raiz : Filho(raiz, "NFe");
        var inf = Filho(nfe, "infNFe");
        var itens = inf?.Elements().Where(x => x.Name.LocalName == "det")
            .Select(x => Filho(x, "prod")).OfType<XElement>()
            .Select(p => new ItemConferencia(
                Valor(p, "cProd") ?? "", Valor(p, "xProd") ?? "", Valor(p, "uCom") ?? "",
                Numero(p, "qCom"), Numero(p, "vUnCom"), Numero(p, "vProd")))
            .ToArray();
        if (itens is null || itens.Length == 0)
            throw new InvalidDataException("Não encontrei itens no XML da NF-e.");

        var mapeamento = verduras?.Mapear(nota.Emitente, nota.CnpjEmitente, itens.Select(x => (x.Codigo, x.Descricao)));
        if (mapeamento is not null)
            for (int i = 0; i < itens.Length; i++)
                itens[i] = itens[i] with { CodigoInterno = mapeamento.Itens[i].CodigoInterno };
        return new ConferenciaInterna(nota, Valor(Filho(inf, "dest"), "xNome"), Array.AsReadOnly(itens));
    }

    static XElement? Filho(XElement? x, string nome) =>
        x?.Elements().FirstOrDefault(e => e.Name.LocalName == nome);
    static string? Valor(XElement? x, string nome) => Filho(x, nome)?.Value;
    static decimal? Numero(XElement x, string nome) =>
        decimal.TryParse(Valor(x, nome), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
}
