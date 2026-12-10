using System.Diagnostics;
using CTe.Dacte.Base;
using CTe.Dacte.OpenFast;
using DFe.Utils;
using NFe.Danfe.Base.NFe;
using NFe.Danfe.OpenFast.NFe;
using PradoNFe.Core;

namespace PradoNFe.App;

public sealed record LinhaDoc(
    string Tipo, DateTime? Data, string? Numero, string? Emitente, string? CnpjEmitente,
    decimal? Valor, string Situacao, string? Chave, string Caminho);

/// <summary>Lista os XMLs já baixados (com cache por data de modificação) e gera DANFE/DACTE.</summary>
public sealed class Documentos
{
    readonly Dictionary<string, (DateTime Mtime, LinhaDoc Linha)> _cache = new();

    public List<LinhaDoc> Listar(string raiz, string cnpj)
    {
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
            var i = InfoXml.Ler(File.ReadAllText(arq));
            var sit = i.CSitNFe == "3" ? "Cancelada (resumo)" : situacao;
            var l = new LinhaDoc(tipo, i.Data?.LocalDateTime, i.Numero, i.Emitente, i.CnpjEmitente, i.Valor, sit, i.Chave, arq);
            _cache[arq] = (mtime, l);
            return l;
        }
        catch { return null; }
    }

    /// <summary>Gera o PDF do DANFE (NF-e) ou DACTE (CT-e) numa pasta temporária e abre no leitor padrão.</summary>
    public static void AbrirPdf(LinhaDoc l)
    {
        if (l.Situacao != "XML completo")
            throw new InvalidOperationException("Por enquanto só temos o resumo desta nota. O DANFE fica disponível quando o XML completo chegar.");
        AbrirPdf(l.Caminho);
    }

    public static void AbrirPdf(string caminhoXml)
    {
        var pdf = GerarPdf(caminhoXml);
        Process.Start(new ProcessStartInfo(pdf) { UseShellExecute = true });
    }

    /// <summary>Gera o PDF e devolve o caminho. Se destino for nulo, usa a pasta temporária.</summary>
    public static string GerarPdf(string caminhoXml, string? destino = null)
    {
        var xml = File.ReadAllText(caminhoXml);
        var info = InfoXml.Ler(xml);
        var dir = Path.Combine(Path.GetTempPath(), "PradoNFe");
        Directory.CreateDirectory(dir);
        var pdf = destino ?? Path.Combine(dir, $"{info.Chave ?? Path.GetFileNameWithoutExtension(caminhoXml)}.pdf");

        if (info.Tipo == TipoDoc.NFe)
        {
            var proc = FuncoesXml.XmlStringParaClasse<NFe.Classes.nfeProc>(xml);
            new DanfeFrNfe(proc, new ConfiguracaoDanfeNfe(), "Prado NF-e", Layout("NFeRetrato.frx")).ExportarPdf(pdf);
        }
        else
        {
            var proc = FuncoesXml.XmlStringParaClasse<CTe.Classes.cteProc>(xml);
            new DacteFrCte(proc, new ConfiguracaoDacte(), Layout("CTeRetrato.frx")).ExportarPdf(pdf);
        }
        return pdf;
    }

    /// <summary>Extrai o layout .frx embutido para a pasta temporária e devolve o caminho.</summary>
    static string Layout(string nome)
    {
        var destino = Path.Combine(Path.GetTempPath(), "PradoNFe", "layouts", nome);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        using var src = typeof(Documentos).Assembly.GetManifestResourceStream("frx." + nome)
            ?? throw new InvalidOperationException($"Layout {nome} não encontrado no programa.");
        using var dst = File.Create(destino);
        src.CopyTo(dst);
        return destino;
    }
}
