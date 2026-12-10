using System.Text.Json;

namespace PradoNFe.Core;

/// <summary>
/// Limite da SEFAZ para consulta pontual por chave (consChNFe): cerca de 20 por hora por CNPJ
/// (NT 2014.002, regras de uso indevido de 2022). Passar disso dá 656 e bloqueia o CNPJ por 1 hora.
/// Guardamos o horário de cada consulta em _prado/cota-chave.json (janela deslizante de 1 hora),
/// contando todas as chamadas, para ficar do lado seguro.
/// </summary>
public sealed class CotaChave
{
    public const int LimitePorHora = 18; // margem abaixo de 20
    static readonly TimeSpan Janela = TimeSpan.FromHours(1);

    readonly string? _arquivo;
    readonly Func<DateTimeOffset> _agora;
    readonly Dictionary<string, Registro> _dados;

    public sealed class Registro
    {
        public List<DateTimeOffset> Consultas { get; set; } = new();
        public DateTimeOffset? BloqueadoAte { get; set; }
    }

    public CotaChave(string? pastaInterna, Func<DateTimeOffset>? agora = null)
    {
        _agora = agora ?? (() => DateTimeOffset.Now);
        if (pastaInterna is not null)
        {
            Directory.CreateDirectory(pastaInterna);
            _arquivo = Path.Combine(pastaInterna, "cota-chave.json");
        }
        try
        {
            _dados = _arquivo is not null && File.Exists(_arquivo)
                ? JsonSerializer.Deserialize<Dictionary<string, Registro>>(File.ReadAllText(_arquivo)) ?? new()
                : new();
        }
        catch { _dados = new(); }
    }

    Registro Obter(string cnpj)
    {
        if (!_dados.TryGetValue(cnpj, out var r)) _dados[cnpj] = r = new Registro();
        var corte = _agora() - Janela;
        r.Consultas.RemoveAll(t => t <= corte);
        return r;
    }

    public int Restantes(string cnpj)
    {
        var r = Obter(cnpj);
        if (r.BloqueadoAte > _agora()) return 0;
        return Math.Max(0, LimitePorHora - r.Consultas.Count);
    }

    public bool Disponivel(string cnpj) => Restantes(cnpj) > 0;

    /// <summary>Quando abre a próxima vaga (null se já há vaga).</summary>
    public DateTimeOffset? ProximaVaga(string cnpj)
    {
        var r = Obter(cnpj);
        var agora = _agora();
        DateTimeOffset? bloqueio = r.BloqueadoAte > agora ? r.BloqueadoAte : null;
        DateTimeOffset? porCota = r.Consultas.Count >= LimitePorHora ? r.Consultas.Min() + Janela : null;
        if (bloqueio is null) return porCota;
        if (porCota is null) return bloqueio;
        return bloqueio > porCota ? bloqueio : porCota;
    }

    public void Registrar(string cnpj)
    {
        Obter(cnpj).Consultas.Add(_agora());
        Salvar();
    }

    /// <summary>Recebeu 656: não consulta esse CNPJ por chave na próxima hora.</summary>
    public void Bloquear(string cnpj)
    {
        Obter(cnpj).BloqueadoAte = _agora() + Janela;
        Salvar();
    }

    void Salvar()
    {
        if (_arquivo is null) return;
        try
        {
            var tmp = _arquivo + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_dados));
            File.Move(tmp, _arquivo, overwrite: true);
        }
        catch { /* cota é proteção extra; falha ao gravar não impede o uso */ }
    }
}
