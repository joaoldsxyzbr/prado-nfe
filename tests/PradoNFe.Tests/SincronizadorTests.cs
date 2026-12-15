using PradoNFe.Core;

namespace PradoNFe.Tests;

public class SincronizadorTests : IDisposable
{
    const string Cnpj = "12345678000199";
    const string ChaveA = "35261211111111000111550010000000011000000011";
    const string ChaveB = "35261222222222000122550010000000021000000022";

    readonly string _dir = Path.Combine(Path.GetTempPath(), "prado-" + Guid.NewGuid().ToString("N"));
    readonly SefazFalsa _sefaz = new();
    DateTimeOffset _agora = new(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(-3));

    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    (Sincronizador s, Armazenamento a, EstadoStore e) Criar()
    {
        var a = new Armazenamento(_dir);
        var e = new EstadoStore(a.PastaInterna);
        return (new Sincronizador(_sefaz, a, e, () => _agora), a, e);
    }

    static string ResNFe(string chave, string cSit = "1") =>
        $"<resNFe xmlns=\"http://www.portalfiscal.inf.br/nfe\" versao=\"1.01\"><chNFe>{chave}</chNFe><CNPJ>11111111000111</CNPJ><xNome>FORNECEDOR A</xNome><IE>1</IE><dhEmi>2026-12-05T10:00:00-03:00</dhEmi><tpNF>1</tpNF><vNF>150.25</vNF><digVal>x</digVal><dhRecbto>2026-12-05T10:00:01-03:00</dhRecbto><nProt>1</nProt><cSitNFe>{cSit}</cSitNFe></resNFe>";

    static string NfeProc(string chave) =>
        $"<nfeProc xmlns=\"http://www.portalfiscal.inf.br/nfe\" versao=\"4.00\"><NFe><infNFe Id=\"NFe{chave}\" versao=\"4.00\"><ide><nNF>1</nNF><dhEmi>2026-12-05T10:00:00-03:00</dhEmi></ide><emit><CNPJ>11111111000111</CNPJ><xNome>FORNECEDOR A</xNome></emit><total><ICMSTot><vNF>150.25</vNF></ICMSTot></total></infNFe></NFe><protNFe><infProt><chNFe>{chave}</chNFe></infProt></protNFe></nfeProc>";

    [Fact]
    public void Pagina_ate_maxNSU_e_depois_espera_uma_hora()
    {
        var (s, a, e) = Criar();
        _sefaz.Fila.Enqueue(new(138, "Docs", 50, 51, new[] { new DocDistribuido(50, "resNFe_v1.01.xsd", ResNFe(ChaveA)) }));
        _sefaz.Fila.Enqueue(new(138, "Docs", 51, 51, new[] { new DocDistribuido(51, "procNFe_v4.00.xsd", NfeProc(ChaveB)) }));

        var r = s.Sincronizar(Cnpj, 35, TipoDoc.NFe);

        Assert.Equal(2, _sefaz.Chamadas.Count);
        Assert.Equal(new long[] { 0, 50 }, _sefaz.Chamadas.ToArray());
        Assert.Equal(1, r.NovosCompletos);
        Assert.Equal(1, r.NovosResumos);
        Assert.Equal(51, e.Obter(Cnpj, TipoDoc.NFe).UltNsu);
        Assert.Equal(_agora.AddHours(1), r.ProximaConsultaPermitida);
        Assert.True(File.Exists(Path.Combine(_dir, Cnpj, "NFe", "2026-12", ChaveB + ".xml")));
        Assert.True(File.Exists(Path.Combine(_dir, Cnpj, "NFe", "2026-12", "resumos", ChaveA + "-resumo.xml")));
        Assert.Contains(ChaveA, e.Obter(Cnpj, TipoDoc.NFe).CienciaPendente);
    }

    [Fact]
    public void Nao_consulta_antes_de_uma_hora_mesmo_reabrindo_o_programa()
    {
        var (s, _, _) = Criar();
        _sefaz.Fila.Enqueue(new(137, "Nenhum documento", 10, 10, Array.Empty<DocDistribuido>()));
        s.Sincronizar(Cnpj, 35, TipoDoc.NFe);

        _agora = _agora.AddMinutes(59);
        var (s2, _, e2) = Criar(); // estado recarregado do disco
        var r = s2.Sincronizar(Cnpj, 35, TipoDoc.NFe);

        Assert.False(r.Consultou);
        Assert.Single(_sefaz.Chamadas);
        Assert.Equal(10, e2.Obter(Cnpj, TipoDoc.NFe).UltNsu);

        _agora = _agora.AddMinutes(2);
        _sefaz.Fila.Enqueue(new(137, "Nenhum documento", 10, 10, Array.Empty<DocDistribuido>()));
        Assert.True(s2.Sincronizar(Cnpj, 35, TipoDoc.NFe).Consultou);
    }

    [Theory]
    [InlineData(TipoDoc.NFe, 10)]
    [InlineData(TipoDoc.CTe, 9)]
    public void Retorno_138_sem_avanco_para_sem_repetir_o_cursor(TipoDoc tipo, int devolvido)
    {
        var (s, _, e) = Criar();
        e.Obter(Cnpj, tipo).UltNsu = 10;
        _sefaz.Fila.Enqueue(new(138, "Docs", devolvido, 20, Array.Empty<DocDistribuido>()));
        _sefaz.Fila.Enqueue(new(656, "Não deve chegar aqui", 0, 0, Array.Empty<DocDistribuido>()));

        var r = s.Sincronizar(Cnpj, 35, tipo);

        Assert.Single(_sefaz.Chamadas);
        Assert.Equal(10, e.Obter(Cnpj, tipo).UltNsu);
        Assert.Equal(_agora.AddHours(1), r.ProximaConsultaPermitida);
        Assert.Contains("sem avanço", r.Mensagem);
        _agora = _agora.AddMinutes(59);
        var (reaberto, _, estado) = Criar();
        Assert.False(reaberto.Sincronizar(Cnpj, 35, tipo).Consultou);
        Assert.Equal(10, estado.Obter(Cnpj, tipo).UltNsu);
        Assert.Single(_sefaz.Chamadas);
    }

    [Fact]
    public void Limite_durante_resposta_grava_o_lote_atual_e_nao_inicia_outro()
    {
        using var limite = new CancellationTokenSource();
        var (s, a, _) = Criar();
        _sefaz.AntesDaResposta = limite.Cancel;
        _sefaz.Fila.Enqueue(new(138, "Docs", 1, 2, new[] { new DocDistribuido(1, "procNFe_v4.00.xsd", NfeProc(ChaveA)) }));
        var r = s.Sincronizar(Cnpj, 35, TipoDoc.NFe, ct: limite.Token);
        Assert.True(r.Interrompida);
        Assert.Single(_sefaz.Chamadas);
        Assert.Equal(1, new EstadoStore(a.PastaInterna).Obter(Cnpj, TipoDoc.NFe).UltNsu);
        Assert.NotNull(a.ProcurarCompleto(Cnpj, ChaveA));
    }

    [Fact]
    public void Erro_656_bloqueia_por_uma_hora()
    {
        var (s, _, _) = Criar();
        _sefaz.Fila.Enqueue(new(656, "Consumo Indevido", 0, 0, Array.Empty<DocDistribuido>()));
        var r = s.Sincronizar(Cnpj, 35, TipoDoc.NFe);
        Assert.Equal(_agora.AddHours(1), r.ProximaConsultaPermitida);
        Assert.Contains("656", r.Mensagem);
    }

    [Fact]
    public void Falha_ao_gravar_uma_nota_nao_derruba_as_outras_e_nao_passa_o_nsu()
    {
        var (s, a, e) = Criar();
        var doc = new DocDistribuido(50, "procNFe_v4.00.xsd", NfeProc(ChaveA));
        var alvo = a.CaminhoPara(Cnpj, TipoDoc.NFe, InfoXml.Ler(doc.Xml), doc);
        Directory.CreateDirectory(alvo + ".tmp"); // impede a gravação atômica só desta nota

        _sefaz.Fila.Enqueue(new(138, "Docs", 51, 51, new[]
        {
            doc,
            new DocDistribuido(51, "procNFe_v4.00.xsd", NfeProc(ChaveB)),
        }));

        var r = s.Sincronizar(Cnpj, 35, TipoDoc.NFe);

        Assert.Equal(1, r.Falhas);
        Assert.Equal(1, r.NovosCompletos);
        Assert.Contains("não puderam ser gravados", r.Mensagem);
        Assert.True(r.Interrompida);
        Assert.True(File.Exists(Path.Combine(_dir, Cnpj, "NFe", "2026-12", ChaveB + ".xml")));
        Assert.Equal(49, e.Obter(Cnpj, TipoDoc.NFe).UltNsu);
        Assert.Equal(_agora.AddMinutes(15), r.ProximaConsultaPermitida);
    }

    [Fact]
    public void NFe_e_CTe_tem_controle_separado()
    {
        var (s, _, e) = Criar();
        _sefaz.Fila.Enqueue(new(137, "Nenhum", 5, 5, Array.Empty<DocDistribuido>()));
        s.Sincronizar(Cnpj, 35, TipoDoc.NFe);
        _sefaz.Fila.Enqueue(new(137, "Nenhum", 7, 7, Array.Empty<DocDistribuido>()));
        Assert.True(s.Sincronizar(Cnpj, 35, TipoDoc.CTe).Consultou);
        Assert.Equal(5, e.Obter(Cnpj, TipoDoc.NFe).UltNsu);
        Assert.Equal(7, e.Obter(Cnpj, TipoDoc.CTe).UltNsu);
    }

    [Fact]
    public void Ciencia_registrada_sai_da_fila_e_nota_cancelada_nao_entra()
    {
        var (s, _, e) = Criar();
        _sefaz.Fila.Enqueue(new(138, "Docs", 2, 2, new[]
        {
            new DocDistribuido(1, "resNFe_v1.01.xsd", ResNFe(ChaveA)),
            new DocDistribuido(2, "resNFe_v1.01.xsd", ResNFe(ChaveB, cSit: "3")),
        }));
        s.Sincronizar(Cnpj, 35, TipoDoc.NFe);
        Assert.Equal(new[] { ChaveA }, e.Obter(Cnpj, TipoDoc.NFe).CienciaPendente.ToArray());

        _sefaz.RespostaCiencia = new RespostaEvento(135, "Evento registrado", null);
        var c = s.EnviarCiencias(Cnpj);

        Assert.Equal(1, c.Registradas);
        Assert.Empty(e.Obter(Cnpj, TipoDoc.NFe).CienciaPendente);
        Assert.Contains(ChaveA, e.Obter(Cnpj, TipoDoc.NFe).CienciaRegistrada);
    }

    [Fact]
    public void Erro_de_rede_na_ciencia_mantem_pendente()
    {
        var (s, _, e) = Criar();
        e.Obter(Cnpj, TipoDoc.NFe).CienciaPendente.Add(ChaveA);
        _sefaz.ErroCiencia = new System.Net.WebException("timeout");
        var c = s.EnviarCiencias(Cnpj);
        Assert.Equal(1, c.Falhas);
        Assert.Contains(ChaveA, e.Obter(Cnpj, TipoDoc.NFe).CienciaPendente);
    }

    [Fact]
    public void Xml_e_gravado_byte_a_byte_e_nao_duplica()
    {
        var (s, _, _) = Criar();
        var xml = NfeProc(ChaveA);
        _sefaz.Fila.Enqueue(new(138, "Docs", 1, 1, new[] { new DocDistribuido(1, "procNFe_v4.00.xsd", xml) }));
        s.Sincronizar(Cnpj, 35, TipoDoc.NFe);
        var arq = Path.Combine(_dir, Cnpj, "NFe", "2026-12", ChaveA + ".xml");
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(xml), File.ReadAllBytes(arq));
    }

    [Fact]
    public void Baixar_por_chave_valida_tamanho_e_recusa_CTe()
    {
        var (s, _, _) = Criar();
        Assert.False(s.BaixarPorChave(Cnpj, 35, "123").Sucesso);
        var chaveCte = "35261211111111000111570010000000011000000011";
        var r = s.BaixarPorChave(Cnpj, 35, chaveCte);
        Assert.False(r.Sucesso);
        Assert.Contains("CT-e", r.Mensagem);
        Assert.Empty(_sefaz.Chamadas);
    }

    [Fact]
    public void Baixar_por_chave_salva_xml_completo()
    {
        var (s, _, _) = Criar();
        _sefaz.Fila.Enqueue(new(138, "Docs", 0, 0, new[] { new DocDistribuido(0, "procNFe_v4.00.xsd", NfeProc(ChaveA)) }));
        var r = s.BaixarPorChave(Cnpj, 35, ChaveA);
        Assert.True(r.Sucesso);
        Assert.True(r.Completo);
        Assert.EndsWith(ChaveA + ".xml", r.Caminho);
    }

    [Fact]
    public void Baixar_por_chave_so_resumo_e_ciencia_na_hora()
    {
        var (s, a, e) = Criar();
        _sefaz.Fila.Enqueue(new(138, "Docs", 0, 0, new[] { new DocDistribuido(0, "resNFe_v1.01.xsd", ResNFe(ChaveA)) }));
        var r = s.BaixarPorChave(Cnpj, 35, ChaveA);
        Assert.True(r.Sucesso);
        Assert.False(r.Completo);
        Assert.Null(a.ProcurarCompleto(Cnpj, ChaveA));

        Assert.True(Sincronizador.CienciaFoiAceita(s.RegistrarCiencia(Cnpj, ChaveA).CStat));
        Assert.Contains(ChaveA, e.Obter(Cnpj, TipoDoc.NFe).CienciaRegistrada);
        Assert.Empty(e.Obter(Cnpj, TipoDoc.NFe).CienciaPendente);

        _sefaz.Fila.Enqueue(new(138, "Docs", 0, 0, new[] { new DocDistribuido(0, "procNFe_v4.00.xsd", NfeProc(ChaveA)) }));
        Assert.True(s.BaixarPorChave(Cnpj, 35, ChaveA).Completo);
        Assert.NotNull(a.ProcurarCompleto(Cnpj, ChaveA));
    }

    sealed class SefazFalsa : ISefazGateway
    {
        public Queue<RespostaDistribuicao> Fila { get; } = new();
        public List<long> Chamadas { get; } = new();
        public RespostaEvento RespostaCiencia { get; set; } = new(135, "ok", null);
        public Exception? ErroCiencia { get; set; }
        public Action? AntesDaResposta { get; set; }

        public RespostaDistribuicao DistribuicaoNFe(string cnpj, int codigoUf, long ultNsu) { Chamadas.Add(ultNsu); AntesDaResposta?.Invoke(); return Fila.Dequeue(); }
        public RespostaDistribuicao DistribuicaoCTe(string cnpj, int codigoUf, long ultNsu) { Chamadas.Add(ultNsu); return Fila.Dequeue(); }
        public RespostaDistribuicao ConsultaChaveNFe(string cnpj, int codigoUf, string chave) { Chamadas.Add(-1); return Fila.Dequeue(); }
        public RespostaEvento CienciaDaOperacao(string cnpj, string chave) => ErroCiencia is null ? RespostaCiencia : throw ErroCiencia;
    }
}
