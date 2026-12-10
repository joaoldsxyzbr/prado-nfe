using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PradoNFe.Core;

/// <summary>Um produto do catálogo interno da loja e os nomes que os fornecedores usam para ele.</summary>
public sealed record ProdutoInterno(string Codigo, string Nome, string[] Apelidos);

/// <summary>Fornecedor com tratamento especial: identificado pelo nome do emitente (e, se souber, pelo CNPJ/CPF).</summary>
public sealed record FornecedorVerdura(string Id, string Nome, string[] NomesEmitente, string[] Documentos);

public sealed record MapeamentoItem(string CodigoFornecedor, string Descricao, string? CodigoInterno);

public sealed record ResumoVerduras(string Fornecedor, int Total, int Mapeados, IReadOnlyList<MapeamentoItem> Itens)
{
    public int NaoMapeados => Total - Mapeados;
}

/// <summary>
/// Tratamento dos fornecedores de verduras (Fernando Klein, Dionisio Koch): no DANFE, cada item ganha o
/// código interno da loja embaixo do código do fornecedor.
///
/// Mais robusto que a versão do nfe-v2:
///  - fornecedor reconhecido por CNPJ/CPF (se cadastrado) ou pelo nome, tolerando sufixos como "ME", "EIRELI";
///  - produto reconhecido pelo nome exato OU pelo nome + palavras irrelevantes ("HIDROPONICA", "MACO", "UN"...),
///    sempre preferindo o apelido mais longo ("ALFACE AMERICANA" ganha de "ALFACE");
///  - se houver dúvida, NÃO chuta: o item fica sem código e aparece como "não mapeado";
///  - catálogo validado ao carregar (apelido repetido em dois códigos é erro) e editável em
///    {pasta}/_prado/verduras.json sem recompilar.
/// </summary>
public sealed class Verduras
{
    public IReadOnlyList<FornecedorVerdura> Fornecedores { get; }
    public IReadOnlyList<ProdutoInterno> Catalogo { get; }

    readonly Dictionary<string, ProdutoInterno> _porApelido;
    readonly int _maxPalavrasApelido;

    /// <summary>Palavras que podem vir depois do nome do produto sem mudar o que ele é.</summary>
    static readonly HashSet<string> PalavrasIrrelevantes = new(StringComparer.Ordinal)
    {
        "HIDROPONICA", "HIDROPONICO", "HIDRO", "ORGANICA", "ORGANICO", "COMUM", "NACIONAL", "FRESCA", "FRESCO",
        "MACO", "MACOS", "MC", "MAC", "UN", "UND", "UNID", "UNIDADE", "PE", "PES", "CX", "KG", "BDJ", "BANDEJA",
        "PCT", "PACOTE", "DZ", "G", "P", "M", "GG", "GRANDE", "PEQUENA", "PEQUENO", "MEDIA", "MEDIO", "TIPO", "EXTRA",
    };

    /// <summary>Sufixos societários ignorados ao comparar nomes de emitente.</summary>
    static readonly HashSet<string> SufixosEmpresa = new(StringComparer.Ordinal)
    {
        "ME", "MEI", "EPP", "EIRELI", "LTDA", "SA", "S", "A", "PRODUTOR", "RURAL", "E", "CIA", "FILHO", "FILHOS",
    };

    public Verduras(IEnumerable<FornecedorVerdura> fornecedores, IEnumerable<ProdutoInterno> catalogo)
    {
        Fornecedores = fornecedores.ToList();
        Catalogo = catalogo.ToList();
        _porApelido = new(StringComparer.Ordinal);

        foreach (var p in Catalogo)
        {
            if (string.IsNullOrWhiteSpace(p.Codigo)) throw new InvalidDataException($"Produto \"{p.Nome}\" sem código interno.");
            foreach (var a in p.Apelidos.Append(p.Nome))
            {
                var n = Normalizar(a);
                if (n.Length == 0) throw new InvalidDataException($"Apelido vazio no código {p.Codigo}.");
                if (_porApelido.TryGetValue(n, out var outro) && outro.Codigo != p.Codigo)
                    throw new InvalidDataException($"Apelido \"{n}\" aponta para dois códigos: {outro.Codigo} e {p.Codigo}.");
                _porApelido[n] = p;
            }
        }
        _maxPalavrasApelido = _porApelido.Keys.Select(k => k.Split(' ').Length).DefaultIfEmpty(1).Max();

        var nomes = new Dictionary<string, string>();
        foreach (var f in Fornecedores)
            foreach (var nome in f.NomesEmitente.Select(NomeEmpresa))
            {
                if (nome.Length == 0) throw new InvalidDataException($"Fornecedor {f.Id} com nome vazio.");
                if (nomes.TryGetValue(nome, out var id) && id != f.Id)
                    throw new InvalidDataException($"Nome \"{nome}\" repetido nos fornecedores {id} e {f.Id}.");
                nomes[nome] = f.Id;
            }
    }

    // ---------------- Reconhecimento ----------------

    public FornecedorVerdura? Fornecedor(string? nomeEmitente, string? documentoEmitente)
    {
        var doc = Digitos(documentoEmitente);
        if (doc.Length > 0)
            foreach (var f in Fornecedores)
                if (f.Documentos.Select(Digitos).Contains(doc)) return f;

        var nome = NomeEmpresa(nomeEmitente);
        if (nome.Length == 0) return null;
        return Fornecedores.FirstOrDefault(f => f.NomesEmitente.Select(NomeEmpresa).Contains(nome));
    }

    public ProdutoInterno? Produto(string? descricao)
    {
        var n = Normalizar(descricao);
        if (n.Length == 0) return null;
        if (_porApelido.TryGetValue(n, out var exato)) return exato;

        // Apelido mais longo que é começo do nome, desde que o resto sejam só palavras irrelevantes/números.
        var palavras = n.Split(' ');
        for (var k = Math.Min(_maxPalavrasApelido, palavras.Length - 1); k >= 1; k--)
        {
            var inicio = string.Join(' ', palavras.Take(k));
            if (!_porApelido.TryGetValue(inicio, out var p)) continue;
            var resto = palavras.Skip(k);
            if (resto.All(w => PalavrasIrrelevantes.Contains(w) || Regex.IsMatch(w, @"^\d+(G|KG|UN)?$")))
                return p;
            return null; // começa igual mas tem palavra que muda o produto (ex.: "CEBOLA ROXA"): não chuta
        }
        return null;
    }

    public ResumoVerduras? Mapear(string? nomeEmitente, string? documentoEmitente, IEnumerable<(string CodigoFornecedor, string Descricao)> itens)
    {
        var f = Fornecedor(nomeEmitente, documentoEmitente);
        if (f is null) return null;
        var lista = itens.Select(i => new MapeamentoItem(i.CodigoFornecedor, i.Descricao, Produto(i.Descricao)?.Codigo)).ToList();
        return new ResumoVerduras(f.Nome, lista.Count, lista.Count(i => i.CodigoInterno is not null), lista);
    }

    // ---------------- Normalização ----------------

    public static string Normalizar(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var semAcento = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) semAcento.Append(c);
        var t = Regex.Replace(semAcento.ToString().ToUpperInvariant(), "[^A-Z0-9]+", " ").Trim();
        t = Regex.Replace(t, @"\s+", " ");
        return Regex.Replace(t, @"^(VERDURAS?|HORTALICAS?|FOLHOSOS?)( |$)", "").Trim();
    }

    static string NomeEmpresa(string? s)
    {
        var palavras = Normalizar(s).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (palavras.Count > 1 && SufixosEmpresa.Contains(palavras[^1])) palavras.RemoveAt(palavras.Count - 1);
        // CPF/CNPJ colado no nome (comum em MEI: "FERNANDO KLEIN 12345678000199")
        palavras.RemoveAll(w => Regex.IsMatch(w, @"^\d{11,14}$"));
        return string.Join(' ', palavras);
    }

    static string Digitos(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());

    // ---------------- Carregar ----------------

    sealed record Arquivo(List<FornecedorVerdura> Fornecedores, List<ProdutoInterno> Catalogo);
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Usa {pastaInterna}/verduras.json se existir; senão cria esse arquivo com o padrão, para o usuário poder editar.</summary>
    public static Verduras Carregar(string? pastaInterna)
    {
        if (pastaInterna is null) return Padrao();
        var arq = Path.Combine(pastaInterna, "verduras.json");
        try
        {
            if (File.Exists(arq))
            {
                var a = JsonSerializer.Deserialize<Arquivo>(File.ReadAllText(arq), Json)!;
                return new Verduras(a.Fornecedores ?? new(), a.Catalogo ?? new());
            }
            Directory.CreateDirectory(pastaInterna);
            var p = Padrao();
            File.WriteAllText(arq, JsonSerializer.Serialize(new Arquivo(p.Fornecedores.ToList(), p.Catalogo.ToList()), Json));
            return p;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"Erro no arquivo {arq}: {ex.Message}", ex);
        }
    }

    /// <summary>Catálogo e fornecedores trazidos do nfe-v2 (supplier-rules.js), só verduras.</summary>
    public static Verduras Padrao() => new(
        new[]
        {
            new FornecedorVerdura("fernando-klein", "Fernando Klein", new[] { "FERNANDO KLEIN" }, Array.Empty<string>()),
            new FornecedorVerdura("dionisio", "Dionisio Koch", new[] { "DIONISIO", "DIONISIO KOCH" }, Array.Empty<string>()),
        },
        new[]
        {
            new ProdutoInterno("73457", "ALFACE CRESPA", new[] { "ALFACE", "ALFACE CRESPA" }),
            new ProdutoInterno("104128", "ALFACE LISA", new[] { "ALFACE LISA" }),
            new ProdutoInterno("104129", "ALFACE ROXA", new[] { "ALFACE ROXA" }),
            new ProdutoInterno("30228", "ALFACE AMERICANA", new[] { "ALFACE AMERICANA", "AMERICANA" }),
            new ProdutoInterno("104130", "ALFAVACA", new[] { "ALFAVACA" }),
            new ProdutoInterno("104109", "AGRIAO", new[] { "AGRIAO" }),
            new ProdutoInterno("104108", "BROCOLIS", new[] { "BROCOLIS" }),
            new ProdutoInterno("104106", "CEBOLINHA", new[] { "CEBOLA", "CEBOLINHA" }),
            new ProdutoInterno("104113", "COENTRO", new[] { "COENTRO" }),
            new ProdutoInterno("104107", "COUVE", new[] { "COUVE", "COUVE FOLHA" }),
            new ProdutoInterno("104104", "CHICORIA", new[] { "CHICORIA" }),
            new ProdutoInterno("104110", "ESPINAFRE", new[] { "ESPINAFRE" }),
            new ProdutoInterno("104115", "HORTELA", new[] { "HORTELA" }),
            new ProdutoInterno("104114", "MANJERICAO", new[] { "MANJERICAO" }),
            new ProdutoInterno("104111", "RUCULA", new[] { "RUCULA" }),
            new ProdutoInterno("104112", "RADITE", new[] { "RADITE" }),
            new ProdutoInterno("104105", "SALSINHA", new[] { "SALSA", "SALSINHA" }),
            new ProdutoInterno("104144", "ALECRIM", new[] { "ALECRIM" }),
        });
}
