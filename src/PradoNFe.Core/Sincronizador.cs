namespace PradoNFe.Core;

public sealed record ResultadoSincronizacao(
    TipoDoc Tipo,
    bool Consultou,
    int NovosCompletos,
    int NovosResumos,
    int NovosEventos,
    int Lotes,
    string Mensagem,
    DateTimeOffset? ProximaConsultaPermitida, bool Interrompida = false, int Falhas = 0);

public sealed record ResultadoChave(bool Sucesso, bool Completo, string Mensagem, string? Caminho, int? CStat = null);

public sealed record ResultadoCiencia(int Registradas, int Falhas, int Restantes);

/// <summary>
/// Regras da Distribuição DF-e (NT 2014.002):
///  - cStat 138: há documentos; continua pedindo enquanto ultNSU &lt; maxNSU.
///  - cStat 137 (nenhum documento) ou ultNSU == maxNSU: só consultar de novo depois de 1 hora.
///  - cStat 656 (consumo indevido): bloqueio; esperar 1 hora.
/// Errar isso é o que faz ferramentas caseiras tomarem 656. Aqui a espera é gravada em disco
/// e respeitada mesmo se o programa for fechado e aberto de novo.
/// </summary>
public sealed class Sincronizador
{
    public static readonly TimeSpan EsperaSemDocumentos = TimeSpan.FromHours(1);
    public static readonly TimeSpan EsperaAposErro = TimeSpan.FromMinutes(15);
    public const int MaxLotesPorExecucao = 100;
    public const int MaxCienciasPorExecucao = 50;

    static readonly int[] CienciaOk = { 135, 136, 573 };

    readonly ISefazGateway _sefaz;
    readonly Armazenamento _arm;
    readonly EstadoStore _estado;
    readonly Func<DateTimeOffset> _agora;

    public Sincronizador(ISefazGateway sefaz, Armazenamento arm, EstadoStore estado, Func<DateTimeOffset>? agora = null)
    {
        _sefaz = sefaz;
        _arm = arm;
        _estado = estado;
        _agora = agora ?? (() => DateTimeOffset.Now);
    }

    public ResultadoSincronizacao Sincronizar(string cnpj, int codigoUf, TipoDoc tipo,
        IProgress<string>? progresso = null, CancellationToken ct = default)
    {
        var est = _estado.Obter(cnpj, tipo);
        var agora = _agora();

        if (est.ProximaConsultaPermitida is { } prox && agora < prox)
        {
            var msg = $"{tipo}: aguardando até {prox:HH:mm} para consultar de novo (regra da SEFAZ).";
            return new(tipo, false, 0, 0, 0, 0, msg, prox);
        }

        int completos = 0, resumos = 0, eventos = 0, lotes = 0, falhas = 0;
        string mensagem = "";
        bool interrompida = false;

        while (lotes < MaxLotesPorExecucao && !ct.IsCancellationRequested)
        {
            progresso?.Report($"{tipo}: consultando a partir do NSU {est.UltNsu}...");
            var r = tipo == TipoDoc.NFe
                ? _sefaz.DistribuicaoNFe(cnpj, codigoUf, est.UltNsu)
                : _sefaz.DistribuicaoCTe(cnpj, codigoUf, est.UltNsu);
            lotes++;
            agora = _agora();
            est.UltimaConsulta = agora;
            est.UltimoRetorno = $"{r.CStat} - {r.XMotivo}";
            _arm.Log($"{cnpj} {tipo} ultNSU={est.UltNsu} -> {r.CStat} {r.XMotivo} (ultNSU={r.UltNsu} maxNSU={r.MaxNsu}, {r.Documentos.Count} docs)");

            if (r.CStat == 138)
            {
                // Grava primeiro os XMLs e só depois avança o NSU: se cair no meio, nada se perde.
                long? falhouNo = null;
                foreach (var d in r.Documentos)
                {
                    DocSalvo s;
                    try { s = _arm.Salvar(cnpj, tipo, d); }
                    catch (Exception ex)
                    {
                        // Uma nota que não grava não pode derrubar as outras: registra e segue.
                        falhas++;
                        falhouNo = falhouNo is { } anterior ? Math.Min(anterior, d.Nsu) : d.Nsu;
                        _arm.Log($"{cnpj} {tipo} NSU {d.Nsu}: falha ao gravar ({ex.GetType().Name}: {ex.Message})");
                        progresso?.Report($"{tipo}: falha ao gravar o NSU {d.Nsu}: {ex.Message}");
                        continue;
                    }
                    if (!s.Novo) continue;
                    switch (s.Info.Categoria)
                    {
                        case CategoriaDoc.Completo:
                            completos++;
                            if (s.Info.Chave is { } ch) est.CienciaPendente.Remove(ch);
                            break;
                        case CategoriaDoc.Resumo:
                            resumos++;
                            if (tipo == TipoDoc.NFe && s.Info.Chave is { } chr
                                && s.Info.CSitNFe != "3" // cancelada: não aceita evento
                                && !est.CienciaRegistrada.Contains(chr)
                                && !JaTemCompleto(cnpj, s))
                                est.CienciaPendente.Add(chr);
                            break;
                        case CategoriaDoc.Evento:
                            eventos++;
                            break;
                    }
                }
                var semAvanco = r.UltNsu <= est.UltNsu && r.UltNsu < r.MaxNsu;
                if (falhouNo is { } parado)
                {
                    // Não passa do documento que falhou: ele volta na próxima consulta.
                    var alvo = Math.Min(r.UltNsu, parado - 1);
                    if (alvo > est.UltNsu) est.UltNsu = alvo;
                    est.ProximaConsultaPermitida = agora + EsperaAposErro;
                    _estado.Salvar();
                    interrompida = true;
                    mensagem = $"{falhas} documento(s) não puderam ser gravados; nova tentativa a partir do NSU {est.UltNsu + 1} após {est.ProximaConsultaPermitida:HH:mm}";
                    break;
                }
                if (r.UltNsu > est.UltNsu) est.UltNsu = r.UltNsu;
                var fim = r.UltNsu >= r.MaxNsu;
                if (fim || semAvanco) est.ProximaConsultaPermitida = agora + EsperaSemDocumentos;
                _estado.Salvar();
                if (semAvanco)
                {
                    interrompida = true;
                    mensagem = $"resposta 138 sem avanço do NSU; busca interrompida para não repetir a consulta. Aguarde até {est.ProximaConsultaPermitida:HH:mm}";
                    break;
                }
                if (fim) { mensagem = "em dia"; break; }
                continue;
            }

            if (r.CStat == 137)
            {
                if (r.UltNsu > est.UltNsu) est.UltNsu = r.UltNsu;
                est.ProximaConsultaPermitida = agora + EsperaSemDocumentos;
                _estado.Salvar();
                mensagem = "nenhum documento novo";
                break;
            }

            if (r.CStat == 656)
            {
                if (r.UltNsu > est.UltNsu) est.UltNsu = r.UltNsu;
                est.ProximaConsultaPermitida = agora + EsperaSemDocumentos;
                _estado.Salvar();
                mensagem = $"SEFAZ bloqueou por consumo indevido (656). Nova tentativa só após {est.ProximaConsultaPermitida:HH:mm}.";
                break;
            }

            est.ProximaConsultaPermitida = agora + EsperaAposErro;
            _estado.Salvar();
            mensagem = $"SEFAZ recusou: {r.CStat} - {r.XMotivo}";
            break;
        }

        if (lotes >= MaxLotesPorExecucao && mensagem == "")
            mensagem = "limite de lotes desta execução atingido; continua na próxima";

        if (ct.IsCancellationRequested && mensagem == "")
        {
            interrompida = true;
            mensagem = "tempo da busca terminou; nenhum novo lote foi solicitado depois da chamada em andamento";
        }

        var resumo = $"{tipo}: {completos} XML completos, {resumos} resumos, {eventos} eventos novos"
            + (falhas > 0 ? $", {falhas} falha(s) ao gravar" : "")
            + $" ({mensagem}).";
        progresso?.Report(resumo);
        return new(tipo, lotes > 0, completos, resumos, eventos, lotes, resumo, est.ProximaConsultaPermitida, interrompida, falhas);
    }

    /// <summary>
    /// Envia Ciência da Operação para as NF-e que vieram só como resumo. Depois disso, a SEFAZ
    /// passa a entregar o XML completo nas próximas consultas por NSU.
    /// </summary>
    public ResultadoCiencia EnviarCiencias(string cnpj, IProgress<string>? progresso = null, CancellationToken ct = default)
    {
        var est = _estado.Obter(cnpj, TipoDoc.NFe);
        int ok = 0, falhas = 0;

        foreach (var chave in est.CienciaPendente.Take(MaxCienciasPorExecucao).ToList())
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                var r = _sefaz.CienciaDaOperacao(cnpj, chave);
                _arm.Log($"{cnpj} ciência {chave} -> {r.CStat} {r.XMotivo}");
                est.CienciaPendente.Remove(chave);
                if (CienciaOk.Contains(r.CStat))
                {
                    est.CienciaRegistrada.Add(chave);
                    ok++;
                }
                else
                {
                    falhas++;
                    progresso?.Report($"Ciência recusada para {chave}: {r.CStat} - {r.XMotivo}");
                }
            }
            catch (Exception ex)
            {
                // Falha de comunicação: mantém pendente para tentar de novo depois.
                falhas++;
                _arm.Log($"{cnpj} ciência {chave} -> erro: {ex.Message}");
                progresso?.Report($"Erro ao enviar ciência ({chave}): {ex.Message}");
                break;
            }
            _estado.Salvar();
        }

        _estado.Salvar();
        if (ok + falhas > 0)
            progresso?.Report($"Ciência da Operação: {ok} registradas, {falhas} falhas, {est.CienciaPendente.Count} pendentes.");
        return new(ok, falhas, est.CienciaPendente.Count);
    }

    /// <summary>Registra a Ciência da Operação de uma chave específica, na hora.</summary>
    public RespostaEvento RegistrarCiencia(string cnpj, string chave)
    {
        var est = _estado.Obter(cnpj, TipoDoc.NFe);
        var r = _sefaz.CienciaDaOperacao(cnpj, chave);
        _arm.Log($"{cnpj} ciência {chave} -> {r.CStat} {r.XMotivo}");
        if (CienciaOk.Contains(r.CStat))
        {
            est.CienciaRegistrada.Add(chave);
            est.CienciaPendente.Remove(chave);
            _estado.Salvar();
        }
        return r;
    }

    public static bool CienciaFoiAceita(int cStat) => CienciaOk.Contains(cStat);

    /// <summary>Fallback 1: baixa uma NF-e pela chave de acesso (consChNFe), sem captcha.</summary>
    public ResultadoChave BaixarPorChave(string cnpj, int codigoUf, string chave)
    {
        chave = new string(chave.Where(char.IsDigit).ToArray());
        if (chave.Length != 44)
            return new(false, false, "A chave de acesso precisa ter 44 dígitos.", null);
        if (chave.Substring(20, 2) == "57")
            return new(false, false, "Essa chave é de CT-e. A SEFAZ não oferece download de CT-e pela chave; ele chega pela busca normal de notas novas.", null);

        var r = _sefaz.ConsultaChaveNFe(cnpj, codigoUf, chave);
        _arm.Log($"{cnpj} consChNFe {chave} -> {r.CStat} {r.XMotivo} ({r.Documentos.Count} docs)");
        if (r.CStat != 138 || r.Documentos.Count == 0)
            return new(false, false, $"SEFAZ: {r.CStat} - {r.XMotivo}", null, r.CStat);

        string? caminho = null;
        var est = _estado.Obter(cnpj, TipoDoc.NFe);
        var soResumo = true;
        foreach (var d in r.Documentos)
        {
            var s = _arm.Salvar(cnpj, TipoDoc.NFe, d);
            if (s.Info.Categoria == CategoriaDoc.Completo) { caminho = s.Caminho; soResumo = false; est.CienciaPendente.Remove(chave); }
            caminho ??= s.Caminho;
        }
        if (soResumo && !est.CienciaRegistrada.Contains(chave)) est.CienciaPendente.Add(chave);
        _estado.Salvar();

        return soResumo
            ? new(true, false, "A SEFAZ entregou só o resumo desta nota.", caminho, r.CStat)
            : new(true, true, "XML completo baixado.", caminho, r.CStat);
    }

    bool JaTemCompleto(string cnpj, DocSalvo resumo) =>
        resumo.Info.Chave is { } chave && _arm.ProcurarCompleto(cnpj, chave) is not null;
}
