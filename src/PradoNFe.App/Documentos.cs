using System.Diagnostics;
using System.Xml.Linq;
using CTe.Dacte.Base;
using CTe.Dacte.OpenFast;
using DFe.Utils;
using NFe.Danfe.Base.NFe;
using NFe.Danfe.OpenFast.NFe;
using PradoNFe.Core;

namespace PradoNFe.App;

public sealed record LinhaDoc(
    string Tipo, DateTime? Data, string? Numero, string? Emitente, string? CnpjEmitente,
    decimal? Valor, string Situacao, string? Chave, string Caminho, string? Obs = null, string? Empresa = null);

/// <summary>Lista os XMLs já baixados (com cache por data de modificação) e gera DANFE/DACTE.</summary>
public sealed class Documentos
{
    readonly Dictionary<string, (DateTime Mtime, LinhaDoc Linha)> _cache = new();
    Verduras? _verduras;

    /// <summary>Catálogo de verduras em uso; trocar limpa o cache para recalcular a coluna Obs.</summary>
    public Verduras? Verduras
    {
        get => _verduras;
        set { _verduras = value; _cache.Clear(); }
    }

    HashSet<string> _portal = new();

    /// <summary>Chaves salvas pelo portal sem assinatura (lista em _prado/portal.txt).</summary>
    public static string ArquivoPortal(string raiz) => Path.Combine(raiz, "_prado", "portal.txt");

    public List<LinhaDoc> Listar(string raiz, string cnpj)
    {
        var portal = File.Exists(ArquivoPortal(raiz)) ? File.ReadAllLines(ArquivoPortal(raiz)).Select(l => l.Trim()).Where(l => l.Length == 44).ToHashSet() : new();
        if (!portal.SetEquals(_portal)) { _portal = portal; _cache.Clear(); }
        var linhas = new List<LinhaDoc>();
        foreach (var tipo in new[] { "NFe", "CTe" })
        {
            var dir = Path.Combine(raiz, cnpj, tipo);
            if (!Directory.Exists(dir)) continue;

            var completos = new HashSet<string>();
            foreach (var mes in Directory.EnumerateDirectories(dir))
            {
                foreach (var arq in Directory.EnumerateFiles(mes, "*.xml"))
                    if (Ler(arq, tipo, "XML completo") is { } l) { linhas.Add(l); if (l.Chave is not null) completos.Add(l.Chave); }
            }
            foreach (var mes in Directory.EnumerateDirectories(dir))
            {
                var res = Path.Combine(mes, "resumos");
                if (!Directory.Exists(res)) continue;
                foreach (var arq in Directory.EnumerateFiles(res, "*.xml"))
                    if (Ler(arq, tipo, "Só resumo") is { } l && (l.Chave is null || !completos.Contains(l.Chave)))
                        linhas.Add(l);
            }
        }
        return linhas.OrderByDescending(l => l.Data).ToList();
    }

    LinhaDoc? Ler(string arq, string tipo, string situacao)
    {
        var mtime = File.GetLastWriteTimeUtc(arq);
        if (_cache.TryGetValue(arq, out var c) && c.Mtime == mtime) return c.Linha;
        try
        {
            var doc = XDocument.Load(arq);
            var i = InfoXml.Ler(doc);
            var sit = i.CSitNFe == "3" ? "Cancelada (resumo)" : situacao;
            string? obs = null;
            if (_verduras is not null && tipo == "NFe" && situacao == "XML completo"
                && ResumoVerduras(doc, _verduras) is { } rv)
                obs = rv.NaoMapeados == 0 ? $"Verduras {rv.Mapeados}/{rv.Total}" : $"Verduras {rv.Mapeados}/{rv.Total} (falta código)";
            // Baixado pelo portal sem a assinatura original: serve para conferir, não para escriturar.
            if (situacao == "XML completo" && i.Chave is not null && _portal.Contains(i.Chave))
                obs = obs is null ? "Via portal (sem assinatura)" : obs + " · via portal";
            var l = new LinhaDoc(tipo, i.Data?.LocalDateTime, i.Numero, i.Emitente, i.CnpjEmitente, i.Valor, sit, i.Chave, arq, obs);
            _cache[arq] = (mtime, l);
            return l;
        }
        catch { return null; }
    }

    /// <summary>Gera o PDF do DANFE (NF-e) ou DACTE (CT-e) numa pasta temporária e abre no leitor padrão.</summary>
    public static void AbrirPdf(LinhaDoc l, Verduras? verduras = null)
    {
        if (l.Situacao != "XML completo")
            throw new InvalidOperationException("Por enquanto só temos o resumo desta nota. O DANFE fica disponível quando o XML completo chegar.");
        AbrirPdf(l.Caminho, verduras);
    }

    public static void AbrirPdf(string caminhoXml, Verduras? verduras = null)
    {
        var pdf = GerarPdf(caminhoXml, null, verduras);
        Process.Start(new ProcessStartInfo(pdf) { UseShellExecute = true });
    }

    // As duas janelas compartilham os layouts temporários e o renderizador de PDF.
    static readonly SemaphoreSlim FilaPdf = new(1, 1);

    internal static async Task<string> GerarPdfAsync(string caminhoXml, string? destino, Verduras? verduras, Action? antes = null)
    {
        await FilaPdf.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                antes?.Invoke();
                return GerarPdf(caminhoXml, destino, verduras);
            }).ConfigureAwait(false);
        }
        finally { FilaPdf.Release(); }
    }

    /// <summary>Gera o PDF e devolve o caminho. Se destino for nulo, usa a pasta temporária.</summary>
    public static string GerarPdf(string caminhoXml, string? destino = null, Verduras? verduras = null)
    {
        var xml = File.ReadAllText(caminhoXml);
        var info = InfoXml.Ler(xml);
        var dir = Path.Combine(Path.GetTempPath(), "PradoNFe");
        Directory.CreateDirectory(dir);
        var pdf = destino ?? Path.Combine(dir, $"{info.Chave ?? Path.GetFileNameWithoutExtension(caminhoXml)}.pdf");

        if (info.Tipo == TipoDoc.NFe)
        {
            var proc = FuncoesXml.XmlStringParaClasse<NFe.Classes.nfeProc>(xml);
            AplicarVerduras(proc, verduras); // só no DANFE em memória; o XML salvo não muda
            var cultura = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
                var config = new ConfiguracaoDanfeNfe(duasLinhas: true);
                new DanfeFrNfe(proc, config, "Prado NF-e", Layout("NFeRetrato.frx")).ExportarPdf(pdf);
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = cultura; }
        }
        else
        {
            var proc = FuncoesXml.XmlStringParaClasse<CTe.Classes.cteProc>(xml);
            new DacteFrCte(proc, new ConfiguracaoDacte(), Layout("CTeRetrato.frx")).ExportarPdf(pdf);
        }
        return pdf;
    }

    /// <summary>Fornecedores de verdura: põe o código interno da loja embaixo do código do fornecedor.</summary>
    static void AplicarVerduras(NFe.Classes.nfeProc proc, Verduras? verduras)
    {
        var inf = proc.NFe?.infNFe;
        if (verduras is null || inf?.det is null) return;
        var r = verduras.Mapear(inf.emit?.xNome, inf.emit?.CNPJ ?? inf.emit?.CPF, inf.det.Select(d => (d.prod.cProd, d.prod.xProd)));
        if (r is null) return;
        for (var i = 0; i < inf.det.Count; i++)
            if (r.Itens[i].CodigoInterno is { } cod)
                inf.det[i].prod.cProd = $"{inf.det[i].prod.cProd}\n[{cod}]";
    }

    /// <summary>Resumo para a lista: "Verduras 12/14" (null se o emitente não é verdureiro).</summary>
    public static ResumoVerduras? ResumoVerduras(string caminhoXml, Verduras verduras)
    {
        try { return ResumoVerduras(XDocument.Load(caminhoXml), verduras); }
        catch { return null; }
    }

    static ResumoVerduras? ResumoVerduras(XDocument doc, Verduras verduras)
    {
        try
        {
            XElement? E(XElement? x, string n) => x?.Elements().FirstOrDefault(e => e.Name.LocalName == n);
            var inf = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "infNFe");
            var emit = E(inf, "emit");
            var itens = inf?.Elements().Where(e => e.Name.LocalName == "det")
                .Select(d => (E(E(d, "prod"), "cProd")?.Value ?? "", E(E(d, "prod"), "xProd")?.Value ?? "")) ?? Enumerable.Empty<(string, string)>();
            return verduras.Mapear(E(emit, "xNome")?.Value, E(emit, "CNPJ")?.Value ?? E(emit, "CPF")?.Value, itens);
        }
        catch { return null; }
    }

    /// <summary>Extrai o layout .frx embutido para a pasta temporária e devolve o caminho.</summary>
    static string Layout(string nome)
    {
        var destino = Path.Combine(Path.GetTempPath(), "PradoNFe", "layouts", nome);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        using var src = typeof(Documentos).Assembly.GetManifestResourceStream("frx." + nome)
            ?? throw new InvalidOperationException($"Layout {nome} não encontrado no programa.");
        using var dst = File.Create(destino);
        if (nome != "NFeRetrato.frx") { src.CopyTo(dst); return destino; }

        // Mantém o leiaute fiscal embutido e ajusta só a apresentação da tabela de produtos.
        var modelo = XDocument.Load(src, LoadOptions.PreserveWhitespace);
        XElement? Objeto(string id) => modelo.Descendants().FirstOrDefault(n => (string?)n.Attribute("Name") == id);
        foreach (var id in new[] { "DadosProdutos", "prodTable", "prodRow" })
            Objeto(id)?.SetAttributeValue("Height", "16.0");
        Objeto("prodRow")?.SetAttributeValue("AutoSize", "true");
        Objeto("DadosProdutosHeader")?.SetAttributeValue("RepeatOnEveryPage", "true");
        foreach (var id in new[] { "prodCodigoCell", "prodNomeCell" })
        {
            var celula = Objeto(id);
            celula?.SetAttributeValue("Font", "Times New Roman, 7pt");
            celula?.SetAttributeValue("Padding", "2, 2, 2, 2");
            celula?.SetAttributeValue("WordWrap", "true");
            celula?.SetAttributeValue("VertAlign", "Top");
        }
        Objeto("prodNomeCell")?.SetAttributeValue("HorzAlign", "Left");
        modelo.Save(dst, SaveOptions.DisableFormatting);
        return destino;
    }
}
