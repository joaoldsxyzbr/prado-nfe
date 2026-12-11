using System.Text.RegularExpressions;

namespace PradoNFe.Core;

public enum EstadoItemLote { Aguardando, JaTinha, Baixado, SoResumo, CienciaRegistrada, Erro, Ignorado, Interrompido }

public sealed class ItemLote
{
    public required string Chave { get; init; }
    public EstadoItemLote Estado { get; set; } = EstadoItemLote.Aguardando;
    public string Mensagem { get; set; } = "Aguardando";
    public string? Caminho { get; set; }
    public string? Cnpj { get; set; }
}

/// <summary>Chaves de acesso: extração de texto colado e validação do dígito verificador.</summary>
public static class Chaves
{
    // NT Conjunta DFe 2025.001: as letras pertencem somente ao corpo do CNPJ.
    const string Estrutura = "[0-9]{6}[0-9A-Z]{12}[0-9]{26}";
    static readonly Regex PrefixoIdFiscal = new(@"(?<![0-9A-Z])(?:NFe|CTe)(?=[0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Isolada = new(@"(?<![0-9A-Z])" + Estrutura + @"(?![0-9A-Z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Formatada = new(@"(?<![0-9A-Z])(?:[0-9][ .]*){6}(?:[0-9A-Z][ .]*){12}(?:[0-9][ .]*){25}[0-9](?![0-9A-Z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Extrai chaves válidas na ordem, aceitando espaços e pontos da formatação.</summary>
    public static List<string> Extrair(string texto)
    {
        var chaves = new List<string>();
        foreach (var trecho in Regex.Split(texto ?? "", @"[\r\n,;\t|/]+"))
        {
            var bloco = PrefixoIdFiscal.Replace(trecho, " ");
            var compacta = string.Concat(bloco.Where(c => c is not (' ' or '.')));
            // Mantém suporte legado a várias chaves numéricas coladas sem separador.
            if (compacta.Length >= 44 && compacta.Length % 44 == 0 && compacta.All(char.IsAsciiDigit))
            {
                for (var i = 0; i < compacta.Length; i += 44) chaves.Add(compacta.Substring(i, 44));
                continue;
            }

            var candidatos = Isolada.Matches(bloco).Cast<Match>()
                .Concat(Formatada.Matches(bloco).Cast<Match>()).OrderBy(m => m.Index);
            foreach (var m in candidatos)
                chaves.Add(string.Concat(m.Value.Where(c => c is not (' ' or '.'))).ToUpperInvariant());
        }

        return chaves.Where(Valida).Distinct().ToList();
    }

    /// <summary>Dígito verificador módulo 11 (2..9) sobre os valores ASCII menos 48.</summary>
    public static bool Valida(string chave)
    {
        if (chave is null || !Regex.IsMatch(chave, @"\A" + Estrutura + @"\z")) return false;
        int soma = 0, peso = 2;
        for (var i = 42; i >= 0; i--)
        {
            soma += (chave[i] - '0') * peso;
            peso = peso == 9 ? 2 : peso + 1;
        }
        var resto = soma % 11;
        var dv = resto < 2 ? 0 : 11 - resto;
        return dv == chave[43] - '0';
    }

    public static bool EhAlfanumerica(string chave) => chave.Any(char.IsAsciiLetter);

    public static string Modelo(string chave) => chave.Substring(20, 2);
    public static bool EhCTe(string chave) => Modelo(chave) is "57" or "67";
}

/// <summary>
/// Baixa várias NF-e pela chave, uma por vez, num ritmo seguro.
/// Para tudo no primeiro 656 (consumo indevido), para não piorar o bloqueio.
/// Notas que vierem só como resumo recebem ciência e são tentadas de novo no fim.
/// </summary>
public sealed class LoteChaves
{
    public static readonly TimeSpan IntervaloPadrao = TimeSpan.FromSeconds(3);

    readonly Sincronizador _s;
    readonly Armazenamento _arm;
    readonly IReadOnlyList<(string Cnpj, int Uf)> _empresas;
    readonly Func<TimeSpan, CancellationToken, Task> _esperar;
    readonly TimeSpan _intervalo;
    readonly CotaChave _cota;

    public LoteChaves(Sincronizador s, Armazenamento arm, IReadOnlyList<(string Cnpj, int Uf)> empresas,
        TimeSpan? intervalo = null, Func<TimeSpan, CancellationToken, Task>? esperar = null, CotaChave? cota = null)
    {
        _s = s; _arm = arm; _empresas = empresas;
        _cota = cota ?? new CotaChave(arm.PastaInterna);
        _intervalo = intervalo ?? IntervaloPadrao;
        _esperar = esperar ?? ((t, ct) => Task.Delay(t, ct));
    }

    public async Task Executar(IList<ItemLote> itens, Action<ItemLote>? mudou = null, CancellationToken ct = default)
    {
        var chamadas = 0;
        async Task Pausa()
        {
            if (chamadas++ > 0) await _esperar(_intervalo, ct);
        }

        // Toda consulta por chave passa por aqui: respeita a cota por CNPJ e registra 656.
        ResultadoChave? Consultar(string cnpj, int uf, string chave)
        {
            if (!_cota.Disponivel(cnpj)) return null;
            _cota.Registrar(cnpj);
            var r = _s.BaixarPorChave(cnpj, uf, chave);
            if (r.CStat == 656) _cota.Bloquear(cnpj);
            return r;
        }
        string SemCota() =>
            $"Limite da SEFAZ (~20 consultas por chave por hora por CNPJ) atingido. Continue às {_empresas.Select(e => _cota.ProximaVaga(e.Cnpj)).Where(d => d is not null).DefaultIfEmpty(null).Min():HH:mm}.";

        var aguardandoXml = new List<ItemLote>();
        foreach (var it in itens)
        {
            if (ct.IsCancellationRequested) break;

            if (_empresas.Select(e => _arm.ProcurarCompleto(e.Cnpj, it.Chave)).FirstOrDefault(c => c is not null) is { } local)
            {
                Marcar(it, EstadoItemLote.JaTinha, "Já estava baixada", local); mudou?.Invoke(it); continue;
            }
            if (Chaves.EhAlfanumerica(it.Chave))
            {
                Marcar(it, EstadoItemLote.Ignorado, "Chave alfanumérica: consulta disponível apenas em arquivos locais nesta versão");
                mudou?.Invoke(it);
                continue;
            }
            if (Chaves.EhCTe(it.Chave))
            {
                Marcar(it, EstadoItemLote.Ignorado, "CT-e: a SEFAZ não libera pela chave (chega na busca normal)"); mudou?.Invoke(it); continue;
            }

            var parar = false;
            var tentou = false;
            foreach (var (cnpj, uf) in _empresas)
            {
                if (!_cota.Disponivel(cnpj)) continue;
                tentou = true;
                await Pausa();
                var r = Consultar(cnpj, uf, it.Chave)!;
                it.Cnpj = cnpj;
                if (r.CStat == 656)
                {
                    Marcar(it, EstadoItemLote.Erro, "SEFAZ bloqueou por excesso de consultas (656). Lote interrompido; tente daqui a 1 hora.");
                    parar = true;
                    break;
                }
                if (r.Sucesso && r.Completo) { Marcar(it, EstadoItemLote.Baixado, "XML baixado", r.Caminho); break; }
                if (r.Sucesso)
                {
                    Marcar(it, EstadoItemLote.SoResumo, "Só resumo: registrando ciência...");
                    mudou?.Invoke(it);
                    await Pausa();
                    var c = _s.RegistrarCiencia(cnpj, it.Chave);
                    if (Sincronizador.CienciaFoiAceita(c.CStat)) { Marcar(it, EstadoItemLote.CienciaRegistrada, "Ciência registrada; baixando de novo no fim"); aguardandoXml.Add(it); }
                    else Marcar(it, EstadoItemLote.Erro, $"Ciência recusada: {c.CStat} - {c.XMotivo}");
                    break;
                }
                // Recusada para este CNPJ: tenta a próxima empresa cadastrada.
                Marcar(it, EstadoItemLote.Erro, r.Mensagem);
            }
            if (!tentou)
            {
                // Nenhum CNPJ com vaga: para aqui; o resto fica para depois.
                Marcar(it, EstadoItemLote.Interrompido, SemCota());
                parar = true;
            }
            mudou?.Invoke(it);
            if (parar)
            {
                foreach (var resto in itens.Where(x => x.Estado == EstadoItemLote.Aguardando))
                { Marcar(resto, EstadoItemLote.Interrompido, "Não consultada (lote interrompido)"); mudou?.Invoke(resto); }
                break;
            }
        }

        // Segunda passada para as que só tinham resumo.
        foreach (var it in aguardandoXml)
        {
            if (ct.IsCancellationRequested) break;
            await Pausa();
            var uf = _empresas.First(e => e.Cnpj == it.Cnpj).Uf;
            var r = Consultar(it.Cnpj!, uf, it.Chave);
            if (r is null) { Marcar(it, EstadoItemLote.CienciaRegistrada, "Ciência registrada; o XML chega na próxima busca de notas novas"); mudou?.Invoke(it); continue; }
            if (r.CStat == 656) { Marcar(it, EstadoItemLote.Erro, "SEFAZ bloqueou (656). O XML chega na próxima busca de notas novas."); mudou?.Invoke(it); return; }
            if (r.Completo) Marcar(it, EstadoItemLote.Baixado, "XML baixado (após ciência)", r.Caminho);
            else Marcar(it, EstadoItemLote.CienciaRegistrada, "Ciência registrada; o XML chega na próxima busca de notas novas");
            mudou?.Invoke(it);
        }
    }

    static void Marcar(ItemLote it, EstadoItemLote e, string msg, string? caminho = null)
    {
        it.Estado = e;
        it.Mensagem = msg;
        if (caminho is not null) it.Caminho = caminho;
    }
}
