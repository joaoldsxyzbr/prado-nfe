using System.Text.Json;

namespace PradoNFe.Core;

/// <summary>Controle por CNPJ e tipo (NF-e ou CT-e): último NSU e quando a próxima consulta é permitida.</summary>
public sealed class EstadoConsulta
{
    public long UltNsu { get; set; }
    public DateTimeOffset? ProximaConsultaPermitida { get; set; }
    public DateTimeOffset? UltimaConsulta { get; set; }
    public string? UltimoRetorno { get; set; }

    /// <summary>Chaves de NF-e cuja Ciência da Operação já foi registrada (ou já existia).</summary>
    public HashSet<string> CienciaRegistrada { get; set; } = new();

    /// <summary>Chaves que só vieram como resumo e ainda precisam de ciência.</summary>
    public HashSet<string> CienciaPendente { get; set; } = new();
}

/// <summary>Estado persistido em {pasta}/_prado/estado.json, junto com os XMLs.</summary>
public sealed class EstadoStore
{
    static readonly JsonSerializerOptions Opcoes = new() { WriteIndented = true };
    readonly string _arquivo;
    readonly Dictionary<string, EstadoConsulta> _dados;

    public EstadoStore(string pastaInterna)
    {
        Directory.CreateDirectory(pastaInterna);
        _arquivo = Path.Combine(pastaInterna, "estado.json");
        _dados = File.Exists(_arquivo)
            ? JsonSerializer.Deserialize<Dictionary<string, EstadoConsulta>>(File.ReadAllText(_arquivo)) ?? new()
            : new();
    }

    public EstadoConsulta Obter(string cnpj, TipoDoc tipo)
    {
        var chave = $"{cnpj}|{tipo}";
        if (!_dados.TryGetValue(chave, out var e))
            _dados[chave] = e = new EstadoConsulta();
        return e;
    }

    public void Salvar()
    {
        var tmp = _arquivo + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_dados, Opcoes));
        File.Move(tmp, _arquivo, overwrite: true);
    }
}
