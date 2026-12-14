using PradoNFe.Core;

namespace PradoNFe.Tests;

public class LoteTests : IDisposable
{
    const string Cnpj = "12345678000195";
    readonly string _dir = Path.Combine(Path.GetTempPath(), "lote-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    /// <summary>Gera uma chave com DV correto a partir de 43 dígitos.</summary>
    static string ComDv(string base43)
    {
        int soma = 0, peso = 2;
        for (var i = 42; i >= 0; i--) { soma += (base43[i] - '0') * peso; peso = peso == 9 ? 2 : peso + 1; }
        var r = soma % 11;
        return base43 + (r < 2 ? 0 : 11 - r);
    }

    static readonly string K1 = ComDv("3526121122233300018155001000001234100001234");
    static readonly string K2 = ComDv("3526121122233300018155001000001235100001235");
    static readonly string KCte = ComDv("3526121122233300018157001000000001100000001");

    [Fact]
    public void Extrai_chaves_de_texto_bagunçado_e_valida_dv()
    {
        var formatada = string.Join(" ", Enumerable.Range(0, 11).Select(i => K2.Substring(i * 4, 4)));
        var texto = $"{K1}\n  {formatada}  \n{K1};{KCte}\nlixo 123\n{K1[..43]}9";
        var r = Chaves.Extrair(texto);
        Assert.Equal(new[] { K1, K2, KCte }, r);
        Assert.True(Chaves.EhCTe(KCte));
        Assert.False(Chaves.Valida(K1[..43] + (K1[43] == '9' ? '0' : '9')));
    }

    static string Proc(string chave) =>
        $"<nfeProc xmlns=\"http://www.portalfiscal.inf.br/nfe\"><NFe><infNFe Id=\"NFe{chave}\"><ide><nNF>1</nNF><dhEmi>2026-12-05T10:00:00-03:00</dhEmi></ide></infNFe></NFe><protNFe><infProt><chNFe>{chave}</chNFe></infProt></protNFe></nfeProc>";
    static string Res(string chave) =>
        $"<resNFe xmlns=\"http://www.portalfiscal.inf.br/nfe\"><chNFe>{chave}</chNFe><dhEmi>2026-12-05T10:00:00-03:00</dhEmi><cSitNFe>1</cSitNFe></resNFe>";

    sealed class Falsa : ISefazGateway
    {
        public Queue<RespostaDistribuicao> Fila = new();
        public List<string> Chamadas = new();
        public RespostaDistribuicao DistribuicaoNFe(string c, int u, long n) => throw new NotSupportedException();
        public RespostaDistribuicao DistribuicaoCTe(string c, int u, long n) => throw new NotSupportedException();
        public RespostaDistribuicao ConsultaChaveNFe(string cnpj, int uf, string chave) { Chamadas.Add($"{cnpj}:{chave}"); return Fila.Dequeue(); }
        public RespostaEvento CienciaDaOperacao(string cnpj, string chave) { Chamadas.Add($"ciencia:{chave}"); return new(135, "ok", null); }
    }

    (LoteChaves, Falsa, List<TimeSpan>) Criar(params (string, int)[] empresas)
    {
        var f = new Falsa();
        var arm = new Armazenamento(_dir);
        var s = new Sincronizador(f, arm, new EstadoStore(arm.PastaInterna));
        var esperas = new List<TimeSpan>();
        var l = new LoteChaves(s, arm, empresas.Length > 0 ? empresas : new[] { (Cnpj, 35) },
            TimeSpan.FromSeconds(3), (t, _) => { esperas.Add(t); return Task.CompletedTask; });
        return (l, f, esperas);
    }

    [Fact]
    public async Task Baixa_em_ritmo_seguro_e_ignora_CTe()
    {
        var (l, f, esperas) = Criar();
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "procNFe", Proc(K1)) }));
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "procNFe", Proc(K2)) }));
        var itens = new[] { K1, KCte, K2 }.Select(k => new ItemLote { Chave = k }).ToList();

        await l.Executar(itens);

        Assert.Equal(EstadoItemLote.Baixado, itens[0].Estado);
        Assert.Equal(EstadoItemLote.Ignorado, itens[1].Estado);
        Assert.Equal(EstadoItemLote.Baixado, itens[2].Estado);
        Assert.Equal(2, f.Chamadas.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(3) }, esperas); // pausa entre as duas chamadas
    }

    [Fact]
    public async Task Para_tudo_no_656()
    {
        var (l, f, _) = Criar();
        f.Fila.Enqueue(new(656, "Consumo indevido", 0, 0, Array.Empty<DocDistribuido>()));
        var itens = new[] { K1, K2 }.Select(k => new ItemLote { Chave = k }).ToList();
        await l.Executar(itens);
        Assert.Equal(EstadoItemLote.Erro, itens[0].Estado);
        Assert.Contains("656", itens[0].Mensagem);
        Assert.Equal(EstadoItemLote.Interrompido, itens[1].Estado);
        Assert.Single(f.Chamadas);
    }

    [Fact]
    public async Task Resumo_vira_ciencia_e_segunda_passada()
    {
        var (l, f, _) = Criar();
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "resNFe", Res(K1)) }));
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "procNFe", Proc(K1)) }));
        var itens = new List<ItemLote> { new() { Chave = K1 } };
        await l.Executar(itens);
        Assert.Equal(EstadoItemLote.Baixado, itens[0].Estado);
        Assert.Contains($"ciencia:{K1}", f.Chamadas);
    }

    [Fact]
    public async Task Resumo_com_ciencia_desligada_nao_envia_evento_nem_repete_consulta()
    {
        var f = new Falsa();
        var arm = new Armazenamento(_dir);
        var s = new Sincronizador(f, arm, new EstadoStore(arm.PastaInterna));
        var l = new LoteChaves(s, arm, new[] { (Cnpj, 35) }, TimeSpan.Zero, cienciaAutomatica: false);
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "resNFe", Res(K1)) }));
        var item = new ItemLote { Chave = K1 };

        await l.Executar(new[] { item });

        Assert.Equal(EstadoItemLote.SoResumo, item.Estado);
        Assert.Contains("não enviada", item.Mensagem);
        Assert.Equal(new[] { $"{Cnpj}:{K1}" }, f.Chamadas);
    }

    [Fact]
    public async Task Tenta_a_proxima_filial_quando_recusada()
    {
        var (l, f, _) = Criar(("11111111000191", 35), (Cnpj, 35));
        f.Fila.Enqueue(new(640, "Interessado sem permissão", 0, 0, Array.Empty<DocDistribuido>()));
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "procNFe", Proc(K1)) }));
        var itens = new List<ItemLote> { new() { Chave = K1 } };
        await l.Executar(itens);
        Assert.Equal(EstadoItemLote.Baixado, itens[0].Estado);
        Assert.Equal(Cnpj, itens[0].Cnpj);
    }

    [Fact]
    public async Task Nao_consulta_o_que_ja_tem()
    {
        var (l, f, _) = Criar();
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "procNFe", Proc(K1)) }));
        await l.Executar(new List<ItemLote> { new() { Chave = K1 } });
        var itens = new List<ItemLote> { new() { Chave = K1 } };
        await l.Executar(itens);
        Assert.Equal(EstadoItemLote.JaTinha, itens[0].Estado);
        Assert.Single(f.Chamadas);
    }

    [Fact]
    public async Task Respeita_limite_por_hora_e_guarda_entre_execucoes()
    {
        var agora = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(-3));
        var arm = new Armazenamento(_dir);
        var cota = new CotaChave(arm.PastaInterna, () => agora);
        for (var i = 0; i < CotaChave.LimitePorHora - 1; i++) cota.Registrar(Cnpj);

        var f = new Falsa();
        var s = new Sincronizador(f, arm, new EstadoStore(arm.PastaInterna));
        var l = new LoteChaves(s, arm, new[] { (Cnpj, 35) }, TimeSpan.Zero, (_, _) => Task.CompletedTask,
            new CotaChave(arm.PastaInterna, () => agora));
        f.Fila.Enqueue(new(138, "ok", 0, 0, new[] { new DocDistribuido(0, "procNFe", Proc(K1)) }));
        var itens = new[] { K1, K2 }.Select(k => new ItemLote { Chave = k }).ToList();
        await l.Executar(itens);

        Assert.Equal(EstadoItemLote.Baixado, itens[0].Estado);
        Assert.Equal(EstadoItemLote.Interrompido, itens[1].Estado);
        Assert.Contains("11:00", itens[1].Mensagem); // mostra quando continuar
        Assert.Single(f.Chamadas);

        // Uma hora depois a vaga volta.
        var depois = new CotaChave(arm.PastaInterna, () => agora.AddMinutes(61));
        Assert.True(depois.Disponivel(Cnpj));
    }

    [Fact]
    public void Bloqueio_656_dura_uma_hora()
    {
        var agora = DateTimeOffset.Now;
        var c = new CotaChave(null, () => agora);
        c.Bloquear(Cnpj);
        Assert.False(c.Disponivel(Cnpj));
        Assert.Equal(agora.AddHours(1), c.ProximaVaga(Cnpj));
    }
}
