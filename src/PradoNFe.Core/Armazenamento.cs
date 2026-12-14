using System.Text;

namespace PradoNFe.Core;

public sealed record DocSalvo(string Caminho, InfoXml Info, bool Novo);

/// <summary>
/// Grava os XMLs na pasta escolhida pelo usuário, sem alterar o conteúdo (a assinatura continua válida).
/// Layout: {raiz}/{CNPJ}/{NFe|CTe}/{AAAA-MM}/[resumos|eventos/]arquivo.xml
/// </summary>
public sealed class Armazenamento
{
    static readonly UTF8Encoding Utf8SemBom = new(false);

    readonly Lazy<HashSet<string>> _portalLegado;
    public string Raiz { get; }

    public Armazenamento(string raiz)
    {
        Raiz = raiz;
        _portalLegado = new(() => LerMarcacoesPortalLegado(raiz));
        Directory.CreateDirectory(raiz);
    }

    public string PastaInterna => Path.Combine(Raiz, "_prado");

    public DocSalvo Salvar(string cnpj, TipoDoc tipoConsulta, DocDistribuido doc)
    {
        InfoXml info;
        try { info = InfoXml.Ler(doc.Xml); }
        catch { info = new InfoXml("?", CategoriaDoc.Outro, tipoConsulta, null, null, null, null, null, null, null, null, null); }

        var caminho = CaminhoPara(cnpj, tipoConsulta, info, doc);
        // Uma cópia marcada pelo app antigo não é um XML fiscal já recebido.
        // Preserve seu arquivo e grave o retorno da SEFAZ ao lado, sem migrar o legado.
        if (info.Categoria == CategoriaDoc.Completo && info.Chave is { } chave && _portalLegado.Value.Contains(chave))
            caminho = Path.Combine(Path.GetDirectoryName(caminho)!, PastaSefaz, Path.GetFileName(caminho));
        if (File.Exists(caminho))
            return new DocSalvo(caminho, info, false);

        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        var tmp = caminho + ".tmp";
        File.WriteAllText(tmp, doc.Xml, Utf8SemBom);
        File.Move(tmp, caminho, overwrite: true);
        return new DocSalvo(caminho, info, true);
    }

    public string CaminhoPara(string cnpj, TipoDoc tipoConsulta, InfoXml info, DocDistribuido doc)
    {
        var tipo = info.Categoria == CategoriaDoc.Outro ? tipoConsulta : info.Tipo;
        var baseDir = Path.Combine(Raiz, cnpj, tipo.ToString());
        var mes = info.Data?.ToString("yyyy-MM") ?? "sem-data";

        return info.Categoria switch
        {
            CategoriaDoc.Completo when info.Chave is not null =>
                Path.Combine(baseDir, mes, $"{info.Chave}.xml"),
            CategoriaDoc.Resumo when info.Chave is not null =>
                Path.Combine(baseDir, mes, "resumos", $"{info.Chave}-resumo.xml"),
            CategoriaDoc.Evento when info.Chave is not null =>
                Path.Combine(baseDir, mes, "eventos",
                    $"{info.Chave}-{info.TpEvento ?? "evt"}-{info.NSeqEvento ?? "1"}{(info.Raiz == "resEvento" ? "-resumo" : "")}.xml"),
            _ => Path.Combine(baseDir, "outros", $"{doc.Nsu:D15}-{Seguro(doc.Schema)}.xml"),
        };
    }

    /// <summary>Procura o XML completo de uma chave já baixada (NF-e ou CT-e). Null se não houver.</summary>
    public string? ProcurarCompleto(string cnpj, string chave)
    {
        foreach (var tipo in new[] { "NFe", "CTe" })
        {
            var dir = Path.Combine(Raiz, cnpj, tipo);
            if (!Directory.Exists(dir)) continue;
            foreach (var mes in Directory.EnumerateDirectories(dir))
            {
                var arq = Path.Combine(mes, chave + ".xml");
                var original = Path.Combine(mes, PastaSefaz, chave + ".xml");
                if (File.Exists(original)) return original;
                if (File.Exists(arq) && !_portalLegado.Value.Contains(chave)) return arq;
            }
        }
        return null;
    }

    public const string PastaSefaz = "sefaz";

    public static HashSet<string> LerMarcacoesPortalLegado(string raiz)
    {
        var arq = Path.Combine(raiz, "_prado", "portal.txt");
        return File.Exists(arq)
            ? File.ReadLines(arq).Select(l => l.Trim()).Where(l => l.Length == 44).ToHashSet(StringComparer.Ordinal)
            : new(StringComparer.Ordinal);
    }

    public void Log(string mensagem)
    {
        Directory.CreateDirectory(PastaInterna);
        File.AppendAllText(Path.Combine(PastaInterna, "log.txt"),
            $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {mensagem}{Environment.NewLine}", Utf8SemBom);
    }

    static string Seguro(string s) =>
        string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}
