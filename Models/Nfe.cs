using System.Xml.Linq;

namespace PradoNFe.Models;

public class NfeEmitente
{
    public string Cnpj { get; set; } = "";
    public string Nome { get; set; } = "";
}

public class NfeDestinatario
{
    public string Cnpj { get; set; } = "";
    public string Nome { get; set; } = "";
}

public class NfeTotais
{
    public string ValorNf { get; set; } = "";
    public string ValorProdutos { get; set; } = "";
    public string ValorIcms { get; set; } = "";
}

public class NfeItem
{
    public string NumeroItem { get; set; } = "";
    public string Codigo { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string Ncm { get; set; } = "";
    public string Cfop { get; set; } = "";
    public string Unidade { get; set; } = "";
    public string Quantidade { get; set; } = "";
    public string ValorUnitario { get; set; } = "";
    public string ValorTotal { get; set; } = "";
}

public class Nfe
{
    public string Numero { get; set; } = "";
    public string Serie { get; set; } = "";
    public string DataEmissao { get; set; } = "";
    public string ChaveAcesso { get; set; } = "";
    public NfeEmitente Emitente { get; set; } = new();
    public NfeDestinatario Destinatario { get; set; } = new();
    public NfeTotais Totais { get; set; } = new();
    public List<NfeItem> Itens { get; set; } = new();
}

public static class NfeParser
{
    private static string T(XElement? el) => el?.Value.Trim() ?? "";

    private static XElement? Child(XElement? parent, string localName)
    {
        if (parent == null) return null;
        return parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName);
    }

    public static Nfe Parse(string xmlContent)
    {
        var doc = XDocument.Parse(xmlContent);
        var nfe = new Nfe();

        // infNFe (pode ter namespace)
        var infNFe = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "infNFe");
        if (infNFe == null) return nfe;

        // Chave de acesso do atributo Id
        var idAttr = infNFe.Attribute("Id")?.Value ?? "";
        nfe.ChaveAcesso = idAttr.Replace("NFe", "").Trim();

        var ide = Child(infNFe, "ide");
        nfe.Numero = T(Child(ide, "nNF"));
        nfe.Serie = T(Child(ide, "serie"));
        nfe.DataEmissao = T(Child(ide, "dhEmi"));

        var emit = Child(infNFe, "emit");
        nfe.Emitente.Cnpj = T(Child(emit, "CNPJ"));
        nfe.Emitente.Nome = T(Child(emit, "xNome"));

        var dest = Child(infNFe, "dest");
        nfe.Destinatario.Cnpj = T(Child(dest, "CNPJ"));
        nfe.Destinatario.Nome = T(Child(dest, "xNome"));

        var total = Child(infNFe, "total");
        var icmsTot = Child(total, "ICMSTot");
        nfe.Totais.ValorNf = T(Child(icmsTot, "vNF"));
        nfe.Totais.ValorProdutos = T(Child(icmsTot, "vProd"));
        nfe.Totais.ValorIcms = T(Child(icmsTot, "vICMS"));

        // Itens (det)
        foreach (var det in infNFe.Elements().Where(e => e.Name.LocalName == "det"))
        {
            var prod = Child(det, "prod");
            var item = new NfeItem
            {
                NumeroItem = det.Attribute("nItem")?.Value ?? "",
                Codigo = T(Child(prod, "cProd")),
                Descricao = T(Child(prod, "xProd")),
                Ncm = T(Child(prod, "NCM")),
                Cfop = T(Child(prod, "CFOP")),
                Unidade = T(Child(prod, "uCom")),
                Quantidade = T(Child(prod, "qCom")),
                ValorUnitario = T(Child(prod, "vUnCom")),
                ValorTotal = T(Child(prod, "vProd")),
            };
            nfe.Itens.Add(item);
        }

        return nfe;
    }
}
