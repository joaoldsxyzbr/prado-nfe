using System.Diagnostics;
using PradoNFe.Core;
using PradoNFe.Sefaz;

namespace PradoNFe.App;

public sealed class MainForm : Form
{
    readonly Configuracao _cfg = Configuracao.Carregar();
    readonly Documentos _docs = new();
    int _revisaoLista;
    bool _atualizandoEmpresas;
    bool _gerandoPdf;
    int _aplicacoesFiltroTeste;
    readonly System.Windows.Forms.Timer _timerFiltro = new() { Interval = 150 };
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 5 * 60 * 1000 };
    bool _ocupado;
    List<LinhaDoc> _linhas = new();
    InfoCertificado? _cert;
    Verduras? _verduras;
    static readonly TimeSpan LimiteSefaz = TimeSpan.FromMinutes(2);

    // Cabeçalho
    readonly Label lbEmpresa = new() { AutoSize = true, Font = Tema.FonteEmpresa, ForeColor = Tema.Texto };
    readonly Label lbCnpj = new() { AutoSize = true, Tag = Tema.PapelFixo };
    readonly Button btConfig = Tema.BotaoSecundario("Configurações");
    readonly Button btTema = Tema.BotaoSecundario("Modo escuro");

    // Chave
    readonly TextBox txChave = new()
    {
        Font = Tema.Fonte, Width = 480, Height = 57, Multiline = true, AcceptsReturn = true,
        ScrollBars = ScrollBars.Vertical, MaxLength = 64000,
        PlaceholderText = "Cole uma ou várias chaves (uma por linha)", BorderStyle = BorderStyle.FixedSingle
    };
    readonly Button btChave = Tema.BotaoPrimario("Consultar");
    readonly FlowLayoutPanel pnResultado = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 0), Visible = false, Tag = Tema.PapelBarra };
    readonly Button btResDanfe = Tema.BotaoSecundario("Abrir DANFE");
    readonly Button btResPasta = Tema.BotaoSecundario("Abrir pasta");
    readonly Button btResXml = Tema.BotaoSecundario("Salvar XML como...");
    readonly Button btResPdf = Tema.BotaoSecundario("Salvar PDF como...");
    string? _ultimoXml;
    readonly Label lbCaminho = new() { AutoSize = false, AutoEllipsis = true, Width = 900, Height = 22, Tag = Tema.PapelSuave, Margin = new Padding(0, 0, 0, 4), Visible = false };
    readonly LinkLabel lbPasta = new() { AutoSize = true, Tag = Tema.PapelFixo, Margin = new Padding(0, 2, 0, 0) };
    readonly DataGridView gridConsulta = new();
    readonly Panel painelConsulta = new() { Dock = DockStyle.Fill, Visible = false };
    readonly Button btNavegarTela = Tema.BotaoSecundario("Notas salvas");
    readonly Label lbConsultaVazia = new()
    {
        AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
        Tag = Tema.PapelSuave, Text = "Os XMLs encontrados aparecem aqui."
    };
    Control? blocoDeChaves, barraDeBusca, barraDeFiltros;
    bool vendoNotas, notasCarregadas, consultaTemResultados;
    readonly Button btDanfeConsulta = Tema.BotaoSecundario("Abrir DANFE");
    readonly Button btXmlConsulta = Tema.BotaoSecundario("Salvar XML");
    readonly Button btPastaConsulta = Tema.BotaoSecundario("Abrir pasta");
    readonly Button btPdfConsulta = Tema.BotaoSecundario("Salvar PDF como...");
    readonly Button btPararConsulta = Tema.BotaoSecundario("Parar");
    readonly Label lbConsultaResumo = Tema.Suave();
    Panel? acoesDasNotas;
    CancellationTokenSource? _cancelarConsulta;
    sealed record LinhaConsulta(string Chave, string Estado, string? Arquivo);
    readonly Button btPortal = Tema.BotaoSecundario("Pelo portal");
    readonly Label lbChaveStatus = new() { AutoSize = true, Tag = Tema.PapelFixo, Margin = new Padding(0, 6, 0, 0) };

    // Barra de busca
    readonly Button btBuscar = Tema.BotaoPrimario("Buscar notas novas");
    readonly Label lbStatus = new() { AutoSize = true, Tag = Tema.PapelFixo, Margin = new Padding(8, 9, 0, 0) };
    Func<int> _tipoSel = () => 0;
    readonly ComboBox cbEmpresa = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    readonly ComboBox cbPeriodo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    readonly TextBox txFiltro = new() { Width = 240, PlaceholderText = "Pesquisar emitente, nº ou CNPJ" };

    // Lista
    readonly DataGridView grid = new();
    readonly Label lbVazio = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Tag = Tema.PapelSuave, Font = Tema.FonteGrande };

    // Ações e rodapé
    readonly Button btDanfe = Tema.BotaoPrimario("Ver DANFE");
    readonly Button btXml = Tema.BotaoSecundario("Abrir pasta");
    readonly Button btSalvarXml = Tema.BotaoSecundario("Salvar XML como...");
    readonly Button btCopiar = Tema.BotaoSecundario("Copiar chave");
    readonly Label lbTotal = new() { AutoSize = true, Tag = Tema.PapelSuave, Margin = new Padding(8, 9, 0, 0) };
    readonly Button btDetalhes = Tema.BotaoLink("Mostrar detalhes");
    readonly TextBox txLog = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 9F) };
    readonly Panel pnLog = new() { Dock = DockStyle.Bottom, Height = 140, Visible = false, Padding = new Padding(12, 4, 12, 4), Tag = Tema.PapelBarra };

    public MainForm()
    {
        Text = "Prado NF-e";
        Font = Tema.Fonte;
        Tema.DefinirEscuro(_cfg.Escuro);
        var area0 = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        Width = Math.Min(1180, area0.Width - 40);
        Height = Math.Min(760, area0.Height - 40);
        MinimumSize = new Size(900, 560);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        MontarTela();
        Tema.Aplicar(this);
        AtualizarTextoTema();
        Shown += async (_, _) => await Iniciar();
        _timer.Tick += async (_, _) => { if (_cfg.Automatico) await Buscar(automatico: true); };
        _timer.Start();
    }

    // ---------------- Tela ----------------

    void MontarTela()
    {
        // Cabeçalho
        const int alturaMinimaCabecalho = 88;
        var cab = new Panel { Dock = DockStyle.Top, Height = alturaMinimaCabecalho, Padding = new Padding(20, 10, 20, 8) };
        var empresa = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        empresa.Controls.AddRange(new Control[] { lbEmpresa, lbCnpj, lbPasta });
        var botoesCab = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };
        botoesCab.Controls.AddRange(new Control[] { btNavegarTela, btTema, btConfig });
        cab.Controls.Add(empresa);
        cab.Controls.Add(botoesCab);
        var ajustandoCabecalho = false;
        void AjustarCabecalho()
        {
            if (ajustandoCabecalho) return;
            ajustandoCabecalho = true;
            try
            {
                var larguraTexto = cab.ClientSize.Width - cab.Padding.Horizontal - botoesCab.PreferredSize.Width - 8;
                foreach (Control rotulo in empresa.Controls)
                {
                    var limite = new Size(Math.Max(1, larguraTexto - rotulo.Margin.Horizontal), 0);
                    if (rotulo.MaximumSize != limite) rotulo.MaximumSize = limite;
                }

                // A área fixa de 88 px pode cortar a terceira linha quando a fonte cresce.
                var conteudo = Math.Max(empresa.PreferredSize.Height, botoesCab.PreferredSize.Height);
                var altura = Math.Max(alturaMinimaCabecalho, conteudo + cab.Padding.Vertical);
                if (cab.Height != altura) cab.Height = altura;
            }
            finally { ajustandoCabecalho = false; }
        }
        cab.Layout += (_, _) => AjustarCabecalho();
        empresa.Layout += (_, _) => AjustarCabecalho();
        botoesCab.Layout += (_, _) => AjustarCabecalho();
        AjustarCabecalho();

        // Bloco da chave (destaque)
        var blocoChave = new Panel { Dock = DockStyle.Top, Height = 148, Padding = new Padding(20, 12, 20, 8), Tag = Tema.PapelBarra };
        var fluxoChave = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Tag = Tema.PapelBarra };
        var linhaChave = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Tag = Tema.PapelBarra };
        txChave.Margin = new Padding(0, 0, 8, 0);
        btChave.Height = btPortal.Height = 36;
        linhaChave.Controls.AddRange(new Control[] { txChave, btChave, btPortal });
        fluxoChave.Controls.Add(Tema.Titulo("Consultar por chave"));
        fluxoChave.Controls.Add(linhaChave);
        fluxoChave.Controls.Add(lbChaveStatus);
        foreach (var b in new[] { btResDanfe, btResPasta, btResXml, btResPdf }) b.Height = 32;
        pnResultado.Controls.AddRange(new Control[] { btResDanfe, btResPasta, btResXml, btResPdf });
        fluxoChave.Controls.Add(lbCaminho);
        fluxoChave.Controls.Add(pnResultado);
        blocoChave.Resize += (_, _) => lbCaminho.Width = Math.Max(300, blocoChave.ClientSize.Width - 50);
        blocoChave.Controls.Add(fluxoChave);
        blocoDeChaves = blocoChave;

        // Barra: buscar | status (ocupa o resto, corta com "...")
        var barra = new TableLayoutPanel { Dock = DockStyle.Top, Height = 56, Padding = new Padding(20, 12, 20, 4), ColumnCount = 2, RowCount = 1 };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        lbStatus.AutoSize = false;
        lbStatus.AutoEllipsis = true;
        lbStatus.Dock = DockStyle.Fill;
        lbStatus.TextAlign = ContentAlignment.MiddleLeft;
        lbStatus.Margin = new Padding(10, 0, 10, 0);
        barra.Controls.Add(btBuscar, 0, 0);
        barra.Controls.Add(lbStatus, 1, 0);
        barraDeBusca = barra;

        // Filtros: tipo | empresa | período | pesquisa
        var filtros = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(20, 6, 20, 4), WrapContents = false };
        var seg = Tema.Segmentos(new[] { "Todas", "NF-e", "CT-e" }, _ => AplicarFiltro(), out _tipoSel);
        seg.Margin = new Padding(0, 0, 12, 0);
        foreach (var c in new Control[] { cbEmpresa, cbPeriodo, txFiltro }) c.Margin = new Padding(0, 4, 12, 0);
        txFiltro.Width = 280;
        filtros.Controls.AddRange(new Control[] { seg, cbEmpresa, cbPeriodo, txFiltro });
        barraDeFiltros = filtros;
        var dica = new ToolTip();
        lbStatus.MouseEnter += (_, _) => dica.SetToolTip(lbStatus, lbStatus.Text);

        // Lista
        ConfigurarGrid();
        var area = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 0, 20, 0) };
        area.Controls.Add(grid);
        area.Controls.Add(lbVazio);
        MontarResultadosConsulta();
        area.Controls.Add(painelConsulta);
        area.Controls.Add(lbConsultaVazia);

        // Ações da nota selecionada
        var acoes = new Panel { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(20, 10, 20, 8) };
        acoesDasNotas = acoes;
        var fa = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false };
        fa.Controls.AddRange(new Control[] { btDanfe, btSalvarXml, btXml, btCopiar, lbTotal });
        btDetalhes.Dock = DockStyle.Right;
        acoes.Controls.Add(fa);
        acoes.Controls.Add(btDetalhes);

        pnLog.Controls.Add(txLog);

        Controls.Add(area);
        Controls.Add(acoes);
        Controls.Add(pnLog);
        Controls.Add(filtros);
        Controls.Add(barra);
        Controls.Add(blocoChave);
        Controls.Add(cab);

        cbEmpresa.Visible = false;
        cbPeriodo.Items.AddRange(new object[] { "Últimos 30 dias", "Este mês", "Mês passado", "Últimos 90 dias", "Tudo" });
        cbPeriodo.SelectedIndex = 0;

        // Eventos
        btConfig.Click += async (_, _) => await AbrirConfiguracoes();
        btTema.Click += async (_, _) =>
        {
            _cfg.Escuro = !_cfg.Escuro;
            _cfg.Salvar();
            Tema.DefinirEscuro(_cfg.Escuro);
            Tema.Aplicar(this);
            AtualizarTextoTema();
            await AplicarConfiguracao();
        };
        btBuscar.Click += async (_, _) => await Buscar(automatico: false);
        btNavegarTela.Click += async (_, _) => await NavegarParaNotas(!vendoNotas);
        btChave.Click += async (_, _) => await BaixarChave();
        txChave.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || !e.Control) return;
            e.SuppressKeyPress = true;
            await BaixarChave();
        };
        cbEmpresa.SelectedIndexChanged += (_, _) => { if (!_atualizandoEmpresas) AplicarFiltro(); };
        btPortal.Click += async (_, _) => await AbrirPortal();
        cbPeriodo.SelectedIndexChanged += (_, _) => AplicarFiltro();
        _timerFiltro.Tick += (_, _) => AplicarFiltro();
        Disposed += (_, _) => _timerFiltro.Dispose();
        txFiltro.TextChanged += (_, _) =>
        {
            _timerFiltro.Stop();
            _timerFiltro.Start();
        };
        txFiltro.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            AplicarFiltro();
        };
        grid.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await VerDanfe(); };
        grid.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await VerDanfe(); } };
        grid.SelectionChanged += (_, _) => AtualizarBotoesAcao();
        btDanfe.Click += async (_, _) => await VerDanfe();
        btXml.Click += (_, _) => { if (Selecionada() is { } l) MostrarNaPasta(l.Caminho); };
        btSalvarXml.Click += (_, _) => SalvarXmls(Selecionadas());
        btResDanfe.Click += async (_, _) => { if (_ultimoXml is not null) await AbrirDanfe(_ultimoXml); };
        btResPasta.Click += (_, _) => { if (_ultimoXml is not null) MostrarNaPasta(_ultimoXml); };
        btResXml.Click += (_, _) => { if (_ultimoXml is not null) SalvarXmls(new() { LinhaDe(_ultimoXml) }); };
        btResPdf.Click += async (_, _) => { if (_ultimoXml is not null) await SalvarPdf(_ultimoXml); };
        lbPasta.LinkClicked += (_, _) => { if (Directory.Exists(_cfg.Pasta)) Process.Start("explorer.exe", $"\"{_cfg.Pasta}\""); };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Ver DANFE", null, async (_, _) => await VerDanfe());
        menu.Items.Add("Copiar chave", null, (_, _) => btCopiar.PerformClick());
        menu.Items.Add("Salvar XML como...", null, (_, _) => SalvarXmls(Selecionadas()));
        menu.Items.Add("Abrir pasta do XML", null, (_, _) => btXml.PerformClick());
        menu.Items.Add("Abrir no portal da SEFAZ", null, async (_, _) => { if (Selecionada()?.Chave is { } c) await AbrirPortal(c); });
        grid.ContextMenuStrip = menu;
        btCopiar.Click += (_, _) =>
        {
            var chaves = Selecionadas().Select(x => x.Chave).OfType<string>().ToList();
            if (chaves.Count == 0) return;
            Clipboard.SetText(string.Join(Environment.NewLine, chaves));
            Status(chaves.Count == 1 ? "Chave copiada." : $"{chaves.Count} chaves copiadas.");
        };
        btDetalhes.Click += (_, _) =>
        {
            pnLog.Visible = !pnLog.Visible;
            btDetalhes.Text = pnLog.Visible ? "Esconder detalhes" : "Mostrar detalhes";
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F5 && vendoNotas) { e.SuppressKeyPress = true; _ = Buscar(automatico: false); }
            if (e.Control && e.KeyCode == Keys.L && !vendoNotas)
            {
                e.SuppressKeyPress = true; txChave.Focus(); txChave.SelectAll();
            }
        };
        ExibirTela(false);
    }

    void ConfigurarGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = true;
        grid.AutoGenerateColumns = false;
        grid.RowHeadersVisible = false;
        grid.BorderStyle = BorderStyle.None;
        grid.BackgroundColor = Tema.Fundo;
        grid.GridColor = Tema.Borda;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeight = 36;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Tema.Fundo, ForeColor = Tema.TextoSuave, Font = Tema.FonteTitulo,
            SelectionBackColor = Tema.Fundo, Padding = new Padding(6, 0, 6, 0),
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Tema.Fundo, ForeColor = Tema.Texto, SelectionBackColor = Tema.Selecao,
            SelectionForeColor = Tema.Texto, Padding = new Padding(6, 0, 6, 0),
        };
        grid.AlternatingRowsDefaultCellStyle.BackColor = Tema.LinhaAlternada;
        grid.RowTemplate.Height = 34;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

        grid.Columns.AddRange(
            Col("Emissão", nameof(LinhaDoc.Data), 14, "dd/MM/yyyy"),
            Col("Emitente", nameof(LinhaDoc.Emitente), 40),
            Col("Número", nameof(LinhaDoc.Numero), 10),
            Col("Empresa", nameof(LinhaDoc.Empresa), 12),
            Col("Valor (R$)", nameof(LinhaDoc.Valor), 14, "N2", direita: true),
            Col("Tipo", nameof(LinhaDoc.Tipo), 8),
            Col("Situação", nameof(LinhaDoc.Situacao), 14),
            Col("Obs.", nameof(LinhaDoc.Obs), 16));

        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].DataPropertyName == nameof(LinhaDoc.Obs))
            {
                var o = e.Value as string ?? "";
                e.CellStyle!.ForeColor = o.Contains("falta") ? Tema.Alerta : Tema.Sucesso;
                return;
            }
            if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].DataPropertyName != nameof(LinhaDoc.Situacao)) return;
            var s = e.Value as string ?? "";
            e.CellStyle!.ForeColor = s.StartsWith("Cancel") ? Tema.Erro : s == "XML completo" ? Tema.Sucesso : Tema.Alerta;
            if (s == "XML completo") e.Value = "Completo";
            else if (s == "Só resumo") e.Value = "Aguardando XML";
        };
    }

    static DataGridViewTextBoxColumn Col(string titulo, string prop, int peso, string? formato = null, bool direita = false)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = titulo, DataPropertyName = prop, FillWeight = peso, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (formato is not null) c.DefaultCellStyle.Format = formato;
        if (direita)
        {
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        return c;
    }

    // ---------------- Fluxo ----------------

    /// <summary>Modo de demonstração (usado só para capturas de tela no CI): --demo &lt;pasta&gt; &lt;cnpj&gt;.</summary>
    public (string Pasta, string Cnpj)? Demo { get; init; }
    public bool DemoEscuro { get; init; }
    internal string? SaidaTesteResponsividade { get; init; }
    internal string? SaidaTesteConsulta { get; init; }

    static bool VisivelPorInteiro(Control controle)
    {
        if (!controle.Visible || controle.Width <= 0 || controle.Height <= 0) return false;
        var retangulo = controle.RectangleToScreen(controle.ClientRectangle);
        for (var pai = controle.Parent; pai is not null; pai = pai.Parent)
            if (!pai.RectangleToScreen(pai.ClientRectangle).Contains(retangulo)) return false;
        return true;
    }

    async Task Iniciar()
    {
        if (Demo is { } d)
        {
            Tema.DefinirEscuro(DemoEscuro);
            Tema.Aplicar(this);
            AtualizarTextoTema();
            _cfg.Pasta = d.Pasta;
            CarregarVerduras();
            _cert = new InfoCertificado("DEMO", "EMPRESA DEMONSTRAÇÃO LTDA", d.Cnpj, DateTime.Today.AddYears(1), "A1", false, "Usuário");
            // Cada subpasta com CNPJ vira uma empresa (para mostrar matriz + filial nos prints).
            var cnpjs = Directory.GetDirectories(d.Pasta).Select(Path.GetFileName).OfType<string>().Where(Empresa.CnpjValido).OrderBy(x => x).ToList();
            _cfg.Empresas = cnpjs.Select((c, i) => new Empresa { Cnpj = c, Apelido = i == 0 ? "Matriz" : $"Filial {i + 1}" }).ToList();
            lbEmpresa.Text = _cert.Nome;
            lbCnpj.Text = $"CNPJ {Formatar.Cnpj(_cert.Cnpj)}  ·  certificado A1 válido até {_cert.Validade:dd/MM/yyyy}";
            cbPeriodo.SelectedIndex = 4;
            MostrarPasta();
            if (SaidaTesteConsulta is { } saidaConsulta)
            {
                try
                {
                    var consultaIniciaLimpa = !btBuscar.Visible && !cbPeriodo.Visible;
                    var chaves = new[] {
                        "35261211222333000181550010000012341000012349",
                        "35261211222333000181550010000012351000012354",
                    };
                    txChave.Text = string.Join(Environment.NewLine, chaves.Append(chaves[0]));
                    await BaixarChave();
                    var resumoConsulta = lbChaveStatus.Text;
                    gridConsulta.ClearSelection();
                    gridConsulta.Rows[1].Selected = true;
                    var chavePortal = ChavePortalDaConsulta() == chaves[1];
                    var pastaConsulta = new List<string>();
                    var rotulos = new[] { lbEmpresa, lbCnpj, lbPasta };
                    var pontos = rotulos.Select(c => c.Font.SizeInPoints).ToArray();
                    var comandos = new Control[] { txChave, btChave, btPortal, btNavegarTela, btTema, btConfig, btDanfeConsulta, btPastaConsulta, btXmlConsulta, btPdfConsulta };
                    foreach (var (largura, altura, escala) in new[] { (930, 600, 1f), (930, 600, 1.25f), (900, 560, 1.5f) })
                    {
                        Size = new Size(largura, altura);
                        // Fontes usadas pelos controles até o fechamento imediato desta instância de teste.
                        for (var i = 0; i < rotulos.Length; i++)
                            rotulos[i].Font = new Font(i == 0 ? "Segoe UI Semibold" : "Segoe UI", pontos[i] * escala);
                        await Task.Yield();
                        var pasta = VisivelPorInteiro(lbPasta);
                        var inicioBotoes = btNavegarTela.RectangleToScreen(btNavegarTela.ClientRectangle).Left;
                        var semSobreposicao = rotulos.All(r => r.RectangleToScreen(r.ClientRectangle).Right <= inicioBotoes);
                        var dentro = lbPasta.RectangleToScreen(lbPasta.ClientRectangle);
                        var limite = lbPasta.Parent!.RectangleToScreen(lbPasta.Parent.ClientRectangle);
                        pastaConsulta.Add($"{largura}x{altura} texto {escala:0.##}x: cabeçalho={rotulos.All(VisivelPorInteiro)} comandos={comandos.All(VisivelPorInteiro)} link={pasta} semSobreposicao={semSobreposicao} linkY={dentro.Bottom} areaY={limite.Bottom} dpi={DeviceDpi}");
                        if (DemoEscuro && escala > 1f)
                        {
                            try
                            {
                                using var imagem = new Bitmap(Width, Height);
                                DrawToBitmap(imagem, new Rectangle(Point.Empty, Size));
                                imagem.Save(Path.ChangeExtension(saidaConsulta, $"{escala * 100:0}.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            catch (Exception ex) { pastaConsulta.Add($"Renderização do teste: {ex}"); }
                        }
                    }
                    var acoesDoXml = painelConsulta.Visible && btDanfeConsulta.Enabled && btXmlConsulta.Enabled
                        && btPastaConsulta.Enabled && btPdfConsulta.Enabled;
                    await NavegarParaNotas(true);
                    var listaSeparada = btBuscar.Visible && cbPeriodo.Visible && !txChave.Visible && grid.Rows.Count == 3;
                    await NavegarParaNotas(false);
                    var voltou = painelConsulta.Visible && !btBuscar.Visible && txChave.Visible;
                    if (_linhas.FirstOrDefault() is { } exemplo) ChaveResultado("XML de demonstração", exemplo.Caminho);
                    var acoesInteiras = blocoDeChaves is { } bloco && btResPdf.Visible &&
                        bloco.RectangleToScreen(bloco.ClientRectangle).Contains(btResPdf.RectangleToScreen(btResPdf.ClientRectangle));
                    txChave.Text = "35261211222333000181550010000012361000012360";
                    await BaixarChave();
                    var soConferencia = _linhas.Any(l => l.Chave == "35261211222333000181550010000012361000012360" && l.Situacao == CopiaPortal.Situacao)
                        && gridConsulta.Rows[0].Tag is LinhaConsulta { Arquivo: null } && !btXmlConsulta.Enabled;
                    File.WriteAllText(saidaConsulta, $"{resumoConsulta}\nInício sem busca geral: {consultaIniciaLimpa}\nNotas separadas e volta: {listaSeparada && voltou && acoesDoXml}\nAções de XML visíveis por inteiro: {acoesInteiras}\nPortal usa a segunda chave selecionada: {chavePortal}\nPortal separado do XML de consulta: {soConferencia}\n{string.Join(Environment.NewLine, pastaConsulta)}");
                }
                catch (Exception ex) { File.WriteAllText(saidaConsulta, ex.ToString()); }
                Close();
                return;
            }
            if (SaidaTesteResponsividade is { } saida)
            {
                // Atraso reproduzível no caminho real de leitura da lista, sem certificado ou rede.
                var pulsos = 0;
                using var batimento = new System.Windows.Forms.Timer { Interval = 100 };
                batimento.Tick += (_, _) => pulsos++;
                batimento.Start();
                await RecarregarLista();
                var pulsosLista = pulsos;
                if (!_linhas.Any(l => l.Obs?.StartsWith("Verduras 3/4", StringComparison.Ordinal) == true))
                {
                    File.WriteAllText(saida, "Falha: observação de verdureiro ausente.");
                    Close();
                    return;
                }
                pulsos = 0;
                var testePdf = Path.ChangeExtension(saida, ".pdf");
                if (_linhas.FirstOrDefault(l => l.Situacao == "XML completo") is { } amostra)
                    await GerarPdfParaArquivo(amostra.Caminho, testePdf, _verduras);
                batimento.Stop();
                var bytes = File.Exists(testePdf) ? new FileInfo(testePdf).Length : 0;
                var pulsosPdf = pulsos;
                var antesFiltro = _aplicacoesFiltroTeste;
                foreach (var termo in new[] { "z", "zz", "zzz", "zzzz", "zzzzzsemresultados" })
                    txFiltro.Text = termo;
                await Task.Delay(400);
                var rebinds = _aplicacoesFiltroTeste - antesFiltro;
                var encontradas = grid.Rows.Count;
                txFiltro.Clear();
                await Task.Delay(400);
                var restauradas = grid.Rows.Count;
                int simultaneos = 0, sobreposicoes = 0, arquivosPdfs = 0;
                var alvos = _linhas.Where(l => l.Situacao == "XML completo").Take(2).ToArray();
                void AtrasoConcorrente()
                {
                    if (Interlocked.Increment(ref simultaneos) > 1)
                        Interlocked.Increment(ref sobreposicoes);
                    try { Thread.Sleep(500); }
                    finally { Interlocked.Decrement(ref simultaneos); }
                }
                if (alvos.Length == 2)
                {
                    ThreadPool.GetMinThreads(out var workers, out var io);
                    if (workers < 2) ThreadPool.SetMinThreads(2, io);
                    try
                    {
                        await Task.WhenAll(alvos.Select((l, i) => Documentos.GerarPdfAsync(l.Caminho,
                            Path.ChangeExtension(saida, $"lote-{i}.pdf"), _verduras, AtrasoConcorrente)));
                        arquivosPdfs = Enumerable.Range(0, 2).Count(i =>
                            new FileInfo(Path.ChangeExtension(saida, $"lote-{i}.pdf")).Length >= 5000);
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(Path.ChangeExtension(saida, ".erro.log"), ex.ToString());
                    }
                }
                File.WriteAllText(saida, $"{pulsosLista} {_linhas.Count} {pulsosPdf} {bytes} {rebinds} {encontradas} {restauradas} {sobreposicoes} {arquivosPdfs}");
                Close();
                return;
            }
            await RecarregarLista();
            if (IsDisposed || Disposing) return;
            if (_linhas.FirstOrDefault() is { } primeira) ChaveResultado("XML baixado.", primeira.Caminho);
            Status("Última busca: 10/12 13:25. A SEFAZ só permite nova busca às 14:25.");
            return;
        }
        if (!ConfiguracaoCompleta())
        {
            Status("Vamos configurar: escolha o certificado e a pasta dos XMLs.");
            await AbrirConfiguracoes();
        }
        else await AplicarConfiguracao();
    }

    bool ConfiguracaoCompleta() =>
        !string.IsNullOrWhiteSpace(_cfg.Thumbprint) && !string.IsNullOrWhiteSpace(_cfg.Pasta)
        && Certificados.Listar().Any(c => c.Thumbprint == _cfg.Thumbprint);

    async Task AbrirConfiguracoes()
    {
        using var f = new ConfigForm(_cfg);
        f.ShowDialog(this);
        await AplicarConfiguracao();
    }

    async Task AplicarConfiguracao()
    {
        _cert = Certificados.Listar().FirstOrDefault(c => c.Thumbprint == _cfg.Thumbprint);
        if (_cert is null)
        {
            lbEmpresa.Text = "Nenhum certificado escolhido";
            lbCnpj.Text = "Clique em Configurações";
        }
        else
        {
            lbEmpresa.Text = _cert.Nome;
            lbCnpj.Text = $"CNPJ {Formatar.Cnpj(_cert.Cnpj)}  ·  certificado {(_cert.Tipo.StartsWith("A1") ? "A1" : "A3")} válido até {_cert.Validade:dd/MM/yyyy}"
                          + (_cert.Vencido ? "  ·  VENCIDO" : "");
            lbCnpj.ForeColor = _cert.Vencido ? Tema.Erro : Tema.TextoSuave;
        }
        MostrarPasta();
        CarregarVerduras();
        AtualizarStatusConsulta();
        notasCarregadas = false;
        if (vendoNotas) await RecarregarLista();
    }

    void MostrarPasta()
    {
        lbPasta.Text = string.IsNullOrWhiteSpace(_cfg.Pasta) ? "Pasta dos XMLs: não escolhida" : $"XMLs salvos em: {_cfg.Pasta}";
        lbPasta.LinkArea = new LinkArea(0, lbPasta.Text.Length);
        lbPasta.LinkColor = lbPasta.ActiveLinkColor = lbPasta.VisitedLinkColor = Tema.Primaria;
        lbPasta.LinkBehavior = LinkBehavior.HoverUnderline;
    }

    void CarregarVerduras()
    {
        try { _verduras = Verduras.Carregar(string.IsNullOrWhiteSpace(_cfg.Pasta) ? null : Path.Combine(_cfg.Pasta, "_prado")); }
        catch (Exception ex)
        {
            _verduras = Verduras.Padrao();
            Status($"Arquivo de verduras com erro, usando o padrão: {ex.Message}", Tema.Alerta);
        }
    }

    void AtualizarTextoTema() => btTema.Text = Tema.Escuro ? "Modo claro" : "Modo escuro";

    // O limite impede novos lotes, mas a chamada atual precisa terminar e gravar o estado
    // antes de liberar a fila da interface. Continua fora da thread da tela.
    static async Task<T> ComLimite<T>(Func<CancellationToken, T> f)
    {
        using var limite = new CancellationTokenSource(LimiteSefaz);
        return await Task.Run(() => f(limite.Token));
    }

    /// <summary>Empresas consultadas: as cadastradas em Configurações ou, se nenhuma, o CNPJ do certificado.</summary>
    List<Empresa> Empresas => _cfg.EmpresasAtivas(_cert?.Cnpj);

    (Sincronizador S, Armazenamento A, List<Empresa> Empresas)? Preparar(bool silencioso)
    {
        string? erro = null;
        if (_cert is null || string.IsNullOrWhiteSpace(_cfg.Pasta)) erro = "Falta configurar o certificado e a pasta. Clique em Configurações.";
        else if (_cert.Vencido) erro = "O certificado está vencido.";
        else if (Empresas.Count == 0) erro = "Cadastre pelo menos um CNPJ em Configurações.";
        if (erro is not null) { if (silencioso) Log(erro); else MessageBox.Show(this, erro, Text); return null; }

        var cert = Certificados.Abrir(_cert!.Thumbprint);
        if (cert is null) { Status("Certificado não encontrado no Windows. Abra Configurações e recarregue.", Tema.Erro); return null; }

        var arm = new Armazenamento(_cfg.Pasta!);
        var estado = new EstadoStore(arm.PastaInterna);
        var gateway = new ZeusSefazGateway(cert, _cfg.ValidarCertificadoServidor, timeoutMs: 30000);
        return (new Sincronizador(gateway, arm, estado), arm, Empresas);
    }

    List<TipoDoc> Tipos()
    {
        var tipos = new List<TipoDoc>();
        if (_cfg.BaixarNFe) tipos.Add(TipoDoc.NFe);
        if (_cfg.BaixarCTe) tipos.Add(TipoDoc.CTe);
        return tipos;
    }

    async Task Buscar(bool automatico)
    {
        if (_ocupado) return;
        var p = Preparar(silencioso: automatico);
        if (p is null) return;
        var (s, _, empresas) = p.Value;
        var tipos = Tipos();
        var varias = empresas.Count > 1;

        await Ocupado("Buscando notas novas na SEFAZ...", async prog =>
        {
            int novos = 0, consultou = 0;
            var avisos = new List<string>();
            foreach (var emp in empresas)
            {
                var nome = varias ? $"{emp.Curto} " : "";
                foreach (var t in tipos)
                {
                    if (varias) Status($"Buscando {t} de {emp.Rotulo}...");
                    try
                    {
                        var r = await ComLimite(ct => s.Sincronizar(emp.Cnpj, emp.Uf, t, prog, ct));
                        if (r.Consultou) consultou++;
                        novos += r.NovosCompletos + r.NovosResumos;
                        if (r.Interrompida || r.Mensagem.Contains("recusou") || r.Mensagem.Contains("656")) avisos.Add($"{nome}{t}: {r.Mensagem}");
                    }
                    catch (Exception ex) { avisos.Add($"{nome}{t}: {Explicar(ex)}"); prog.Report($"{nome}{t}: erro: {Explicar(ex)}"); }
                }
                if (_cfg.CienciaAutomatica && tipos.Contains(TipoDoc.NFe))
                {
                    try { await ComLimite(ct => s.EnviarCiencias(emp.Cnpj, prog, ct)); }
                    catch (Exception ex) { prog.Report($"{nome}Ciência: erro: {Explicar(ex)}"); }
                }
            }

            if (avisos.Count > 0) Status(string.Join("  ", avisos), Tema.Erro);
            else if (consultou == 0) Status(MensagemEspera() + " Para uma nota específica, use a chave acima.", Tema.Alerta);
            else Status(novos == 0 ? "Tudo em dia. Nenhuma nota nova." : $"{novos} nota(s) nova(s) baixada(s).", Tema.Sucesso);
        });
    }

    async Task BaixarChave()
    {
        if (_ocupado) return;
        var chaves = Chaves.Extrair(txChave.Text);
        if (chaves.Count == 0)
        {
            ChaveStatus("Cole pelo menos uma chave válida de 44 dígitos.", Tema.Erro);
            return;
        }
        if (chaves.Count > 250)
        {
            ChaveStatus("Consulte no máximo 250 chaves por vez.", Tema.Alerta);
            return;
        }
        var pasta = _cfg.Pasta;
        var empresas = Empresas.Select(e => e.Cnpj).ToArray();
        var itens = chaves.Select(c => new ItemLote { Chave = c }).ToList();
        var posicoes = chaves.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);
        MostrarResultadosConsulta(chaves);

        void MostrarLinha(LinhaConsulta linha)
        {
            if (IsDisposed || Disposing || !posicoes.TryGetValue(linha.Chave, out var pos)) return;
            var row = gridConsulta.Rows[pos];
            row.Tag = linha;
            row.Cells[1].Value = linha.Estado;
            AtualizarAcoesConsulta();
        }
        static LinhaConsulta Resumo(ItemLote it) => new(it.Chave, it.Mensagem, it.Caminho);

        using var cancelar = new CancellationTokenSource();
        _cancelarConsulta = cancelar;
        btConfig.Enabled = btPortal.Enabled = btNavegarTela.Enabled = false;
        btPararConsulta.Enabled = true;
        txChave.ReadOnly = true;
        try
        {
            await Ocupado("Consultando chaves...", async _ =>
            {
                try
                {
                    // Não requer certificado para achar arquivos que já existem.
                    var locais = await Task.Run(() =>
                    {
                        if (!Directory.Exists(pasta)) return new Dictionary<string, string?>();
                        var armazenamento = new Armazenamento(pasta!);
                        var encontrados = new Dictionary<string, string?>();
                        foreach (var chave in chaves)
                        {
                            if (cancelar.IsCancellationRequested) break;
                            encontrados[chave] = empresas.Select(e => armazenamento.ProcurarCompleto(e, chave))
                                .FirstOrDefault(c => c is not null);
                        }
                        return encontrados;
                    });
                    foreach (var it in itens)
                    {
                        if (locais.TryGetValue(it.Chave, out var caminho) && caminho is not null)
                        {
                            it.Estado = EstadoItemLote.JaTinha;
                            it.Caminho = caminho;
                            it.Mensagem = "XML já estava na pasta";
                        }
                        else if (Chaves.EhCTe(it.Chave))
                        {
                            it.Estado = EstadoItemLote.Ignorado;
                            it.Mensagem = "CT-e: use Buscar notas novas ou o Portal";
                        }
                        MostrarLinha(Resumo(it));
                    }
                    var pendentes = itens.Where(it => it.Estado == EstadoItemLote.Aguardando).ToList();
                    if (pendentes.Count > 0 && !cancelar.IsCancellationRequested)
                    {
                        if (Demo is not null)
                        {
                            foreach (var it in pendentes) it.Mensagem = "Não há XML de teste para esta chave";
                        }
                        else if (Preparar(silencioso: true) is { } p)
                        {
                            var (s, arm, filiais) = p;
                            var lote = new LoteChaves(s, arm, filiais.Select(e => (e.Cnpj, e.Uf)).ToList(),
                                cienciaAutomatica: _cfg.CienciaAutomatica);
                            var prog = new Progress<LinhaConsulta>(MostrarLinha);
                            await Task.Run(() => lote.Executar(pendentes,
                                it => ((IProgress<LinhaConsulta>)prog).Report(Resumo(it)), cancelar.Token));
                        }
                        else
                        {
                            foreach (var it in pendentes) it.Mensagem = "Verifique o certificado e a pasta em Configurações";
                        }
                    }
                }
                catch (OperationCanceledException) when (cancelar.IsCancellationRequested) { }
                catch (Exception ex)
                {
                    foreach (var it in itens.Where(it => it.Estado == EstadoItemLote.Aguardando))
                        it.Mensagem = $"Consulta interrompida: {Explicar(ex)}";
                    Log($"Consulta por chave: {Explicar(ex)}");
                }

                if (IsDisposed || Disposing) return;
                foreach (var it in itens)
                {
                    if (cancelar.IsCancellationRequested && it.Estado == EstadoItemLote.Aguardando)
                        it.Mensagem = "Parada antes desta chave";
                    MostrarLinha(Resumo(it));
                }
                var total = itens.Count(it => it.Caminho is not null);
                var resumo = $"{total} de {itens.Count} com XML";
                ChaveStatus(resumo, total == itens.Count ? Tema.Sucesso : Tema.Alerta);
                lbConsultaResumo.Text = resumo;
                Status("Consulta por chave concluída.");
            });
        }
        finally
        {
            _cancelarConsulta = null;
            if (!IsDisposed && !Disposing)
            {
                btConfig.Enabled = btPortal.Enabled = btNavegarTela.Enabled = true;
                btPararConsulta.Enabled = false;
                txChave.ReadOnly = false;
                AtualizarAcoesConsulta();
            }
        }
    }

    void MontarResultadosConsulta()
    {
        gridConsulta.Dock = DockStyle.Fill;
        gridConsulta.ReadOnly = true;
        gridConsulta.AllowUserToAddRows = gridConsulta.AllowUserToDeleteRows = false;
        gridConsulta.RowHeadersVisible = false;
        gridConsulta.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        gridConsulta.MultiSelect = true;
        gridConsulta.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        gridConsulta.EnableHeadersVisualStyles = false;
        gridConsulta.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chave", FillWeight = 47 });
        gridConsulta.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Resultado", FillWeight = 53 });
        gridConsulta.SelectionChanged += (_, _) => AtualizarAcoesConsulta();
        gridConsulta.CellDoubleClick += async (_, e) =>
        {
            if (_ocupado || e.RowIndex < 0 || gridConsulta.Rows[e.RowIndex].Tag is not LinhaConsulta linha) return;
            if (linha.Arquivo is { } arquivo) await AbrirDanfe(arquivo);
            else await AbrirPortal(linha.Chave);
        };
        var barra = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, WrapContents = false };
        barra.Controls.AddRange(new Control[] { btDanfeConsulta, btPastaConsulta, btXmlConsulta, btPdfConsulta, btPararConsulta, lbConsultaResumo });
        painelConsulta.Controls.Add(gridConsulta);
        painelConsulta.Controls.Add(barra);
        btPararConsulta.Click += (_, _) =>
        {
            _cancelarConsulta?.Cancel();
            btPararConsulta.Enabled = false;
            lbConsultaResumo.Text = "Parando após a operação atual…";
        };
        btDanfeConsulta.Click += async (_, _) =>
        {
            var sel = XmlsSelecionadosConsulta();
            if (sel.Count == 1) await AbrirDanfe(sel[0].Caminho);
            else if (sel.Count > 1) await GerarVarios(sel);
        };
        btXmlConsulta.Click += (_, _) => SalvarXmls(XmlsSelecionadosConsulta());
        btPastaConsulta.Click += (_, _) =>
        {
            var sel = XmlsSelecionadosConsulta();
            if (sel.Count == 1) MostrarNaPasta(sel[0].Caminho);
        };
        btPdfConsulta.Click += async (_, _) =>
        {
            var sel = XmlsSelecionadosConsulta();
            if (sel.Count == 1) await SalvarPdf(sel[0].Caminho);
            else if (sel.Count > 1) await GerarVarios(sel);
        };
    }

    void MostrarResultadosConsulta(IReadOnlyList<string> chaves)
    {
        gridConsulta.Rows.Clear();
        foreach (var c in chaves) gridConsulta.Rows.Add(c, "Aguardando");
        if (gridConsulta.Rows.Count > 0) gridConsulta.Rows[0].Selected = true;
        lbConsultaResumo.Text = "Consultando…";
        consultaTemResultados = true;
        ExibirTela(false);
        AtualizarAcoesConsulta();
    }

    async Task NavegarParaNotas(bool mostrar)
    {
        if (_cancelarConsulta is not null) return;
        ExibirTela(mostrar);
        if (mostrar && !notasCarregadas) await RecarregarLista();
    }

    void ExibirTela(bool mostrarNotas)
    {
        vendoNotas = mostrarNotas;
        SuspendLayout();
        try
        {
            btNavegarTela.Text = mostrarNotas ? "Voltar à consulta" : "Notas salvas";
            if (blocoDeChaves is not null) blocoDeChaves.Visible = !mostrarNotas;
            if (barraDeBusca is not null) barraDeBusca.Visible = mostrarNotas;
            if (barraDeFiltros is not null) barraDeFiltros.Visible = mostrarNotas;
            if (acoesDasNotas is not null) acoesDasNotas.Visible = mostrarNotas;
            pnLog.Visible = false;
            btDetalhes.Text = "Mostrar detalhes";
            grid.Visible = mostrarNotas && grid.Rows.Count > 0;
            lbVazio.Visible = mostrarNotas && grid.Rows.Count == 0;
            painelConsulta.Visible = !mostrarNotas && consultaTemResultados;
            lbConsultaVazia.Visible = !mostrarNotas && !consultaTemResultados;
            if (!mostrarNotas)
            {
                if (consultaTemResultados) painelConsulta.BringToFront();
                else lbConsultaVazia.BringToFront();
            }
        }
        finally { ResumeLayout(true); }
    }

    List<LinhaDoc> XmlsSelecionadosConsulta() => gridConsulta.SelectedRows.Cast<DataGridViewRow>()
        .Select(r => r.Tag).OfType<LinhaConsulta>().Where(l => l.Arquivo is not null)
        .Select(l => LinhaDe(l.Arquivo!)).ToList();

    void AtualizarAcoesConsulta()
    {
        var selecao = XmlsSelecionadosConsulta();
        var quantidade = selecao.Count;
        var exportaveis = selecao.Count(l => l.Situacao != CopiaPortal.Situacao);
        btXmlConsulta.Enabled = btPdfConsulta.Enabled = exportaveis > 0;
        btDanfeConsulta.Enabled = quantidade == 1 ? PodeAbrirPrevia(selecao[0]) : exportaveis > 0;
        btPastaConsulta.Enabled = quantidade == 1;
        btDanfeConsulta.Text = quantidade > 1 ? "Gerar PDFs" : "Abrir DANFE";
        btPdfConsulta.Text = quantidade > 1 ? "Salvar PDFs em lote" : "Salvar PDF como...";
    }

    string? ChavePortalDaConsulta() => PortalConsulta.EscolherChave(Chaves.Extrair(txChave.Text),
        gridConsulta.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Tag).OfType<LinhaConsulta>().Select(l => l.Chave));

    async Task AbrirPortal(string? chave = null)
    {
        if (_ocupado) return;
        if (_cert is null || string.IsNullOrWhiteSpace(_cfg.Pasta)) { MessageBox.Show(this, "Configure o certificado e a pasta primeiro.", Text); return; }
        chave ??= ChavePortalDaConsulta();
        if (chave is null)
        {
            MessageBox.Show(this, "Cole uma chave válida ou selecione uma única nota no resultado da consulta.", Text);
            return;
        }
        using var f = new PortalForm(_cert.Thumbprint, new Armazenamento(_cfg.Pasta!), Empresas, chave);
        f.ShowDialog(this);
        if (f.Salvo is not { } xml) return;

        if (!vendoNotas)
        {
            var linha = gridConsulta.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => Equals(r.Cells[0].Value, chave));
            if (linha is not null && (linha.Tag as LinhaConsulta)?.Arquivo is null)
            {
                var situacao = f.SemFilial ? "Portal · conferência sem filial" : "Portal · só conferência";
                linha.Tag = new LinhaConsulta(chave, situacao, xml);
                linha.Cells[1].Value = situacao;
                var completos = gridConsulta.Rows.Cast<DataGridViewRow>().Count(r => r.Tag is LinhaConsulta { Arquivo: { } a } && !CopiaPortal.CaminhoDeConferencia(a));
                lbConsultaResumo.Text = $"{completos} de {gridConsulta.Rows.Count} com XML completo";
                AtualizarAcoesConsulta();
            }
            else if (linha is null) ChaveResultado(f.SemFilial ? "Cópia do Portal salva sem filial." : "Cópia de conferência salva pelo Portal.", xml);
        }
        if (f.SemFilial) Status("Cópia do Portal salva sem filial, para conferência.", Tema.Alerta);
        notasCarregadas = false;
        if (vendoNotas) await RecarregarLista();
    }

    async Task Ocupado(string mensagem, Func<IProgress<string>, Task> acao)
    {
        _ocupado = true;
        btBuscar.Enabled = btChave.Enabled = false;
        btBuscar.Text = "Buscando...";
        Status(mensagem);
        UseWaitCursor = true;
        try { await acao(new Progress<string>(Log)); }
        finally
        {
            _ocupado = false;
            if (!IsDisposed && !Disposing) btBuscar.Enabled = btChave.Enabled = true;
            btBuscar.Text = "Buscar notas novas";
            UseWaitCursor = false;
            notasCarregadas = false;
            if (vendoNotas) await RecarregarLista();
        }
    }

    // ---------------- Lista ----------------

    async Task RecarregarLista()
    {
        var revisao = ++_revisaoLista;
        var pasta = _cfg.Pasta;
        var empresas = Empresas.Select(e => (e.Cnpj, e.Curto)).ToArray();
        var varias = empresas.Length > 1;
        var verduras = _verduras;
        var testeLento = SaidaTesteResponsividade is not null;

        List<LinhaDoc> linhas;
        try
        {
            linhas = await Task.Run(() =>
            {
                lock (_docs)
                {
                    if (testeLento) Thread.Sleep(1200);
                    if (!Directory.Exists(pasta)) return new List<LinhaDoc>();
                    if (!ReferenceEquals(_docs.Verduras, verduras)) _docs.Verduras = verduras;
                    return empresas.SelectMany(e => _docs.Listar(pasta!, e.Cnpj)
                            .Select(l => varias ? l with { Empresa = e.Curto } : l))
                        .Concat(_docs.Listar(pasta!, CopiaPortal.CaixaSemFilial)
                            .Where(l => l.Situacao == CopiaPortal.Situacao)
                            .Select(l => l with { Empresa = CopiaPortal.CaixaSemFilial }))
                        .OrderByDescending(l => l.Data).ToList();
                }
            });
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing && revisao == _revisaoLista)
                Status($"Não consegui ler a pasta dos XMLs: {ex.Message}", Tema.Erro);
            return;
        }
        if (IsDisposed || Disposing || revisao != _revisaoLista) return;
        _linhas = linhas;
        notasCarregadas = true;

        // Evita aplicar o filtro várias vezes enquanto o combo é reconstruído.
        var sel = cbEmpresa.SelectedIndex;
        _atualizandoEmpresas = true;
        cbEmpresa.BeginUpdate();
        try
        {
            cbEmpresa.Items.Clear();
            cbEmpresa.Items.Add("Todas as empresas");
            foreach (var e in empresas) cbEmpresa.Items.Add(e.Curto);
            if (linhas.Any(l => l.Empresa == CopiaPortal.CaixaSemFilial)) cbEmpresa.Items.Add(CopiaPortal.CaixaSemFilial);
            cbEmpresa.SelectedIndex = sel >= 0 && sel < cbEmpresa.Items.Count ? sel : 0;
        }
        finally
        {
            cbEmpresa.EndUpdate();
            _atualizandoEmpresas = false;
        }
        cbEmpresa.Visible = cbEmpresa.Items.Count > 2;
        foreach (DataGridViewColumn c in grid.Columns)
            if (c.DataPropertyName == nameof(LinhaDoc.Empresa)) c.Visible = cbEmpresa.Visible;
        AplicarFiltro();
    }

    void AplicarFiltro()
    {
        _timerFiltro.Stop();
        if (SaidaTesteResponsividade is not null) _aplicacoesFiltroTeste++;
        IEnumerable<LinhaDoc> q = _linhas;
        if (_tipoSel() == 1) q = q.Where(l => l.Tipo == "NFe");
        if (_tipoSel() == 2) q = q.Where(l => l.Tipo == "CTe");
        if (cbEmpresa.SelectedIndex > 0) q = q.Where(l => l.Empresa == (string)cbEmpresa.SelectedItem!);

        var hoje = DateTime.Today;
        var inicioMes = new DateTime(hoje.Year, hoje.Month, 1);
        q = cbPeriodo.SelectedIndex switch
        {
            0 => q.Where(l => l.Data >= hoje.AddDays(-30)),
            1 => q.Where(l => l.Data >= inicioMes),
            2 => q.Where(l => l.Data >= inicioMes.AddMonths(-1) && l.Data < inicioMes),
            3 => q.Where(l => l.Data >= hoje.AddDays(-90)),
            _ => q,
        };

        var f = txFiltro.Text.Trim();
        if (f.Length > 0)
        {
            var fd = Digitos(f);
            q = q.Where(l =>
                (l.Emitente?.Contains(f, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (fd.Length > 0 && ((l.Numero?.Contains(fd) ?? false) || (l.Chave?.Contains(fd) ?? false) || (l.CnpjEmitente?.Contains(fd) ?? false))));
        }

        var vis = q.ToList();
        grid.DataSource = vis;
        var total = vis.Sum(l => l.Valor ?? 0);
        lbTotal.Text = vis.Count == 0 ? "" : $"{vis.Count} nota(s)  ·  total R$ {total:N2}";

        lbVazio.Text = _linhas.Count == 0
            ? "Nenhuma nota ainda.\nClique em \"Buscar notas novas\" ou cole uma chave acima."
            : "Nenhuma nota neste filtro.";
        lbVazio.Visible = vendoNotas && vis.Count == 0;
        grid.Visible = vendoNotas && vis.Count > 0;
        AtualizarBotoesAcao();
    }

    LinhaDoc? Selecionada() => grid.CurrentRow?.DataBoundItem as LinhaDoc;

    List<LinhaDoc> Selecionadas() =>
        grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.DataBoundItem as LinhaDoc).OfType<LinhaDoc>()
            .OrderByDescending(l => l.Data).ToList();

    void AtualizarBotoesAcao()
    {
        var sel = Selecionadas();
        var l = Selecionada();
        if (sel.Count > 1)
        {
            var n = sel.Count(x => x.Situacao == "XML completo");
            btDanfe.Enabled = n > 0;
            btDanfe.Text = $"Gerar {n} PDF(s)";
            btXml.Enabled = btCopiar.Enabled = true;
            btCopiar.Text = $"Copiar {sel.Count} chaves";
            btSalvarXml.Text = $"Exportar {sel.Count} XMLs";
            btSalvarXml.Enabled = sel.Any(x => x.Situacao != CopiaPortal.Situacao);
            return;
        }
        btDanfe.Enabled = l is not null && PodeAbrirPrevia(l);
        btXml.Enabled = btCopiar.Enabled = l is not null;
        btDanfe.Text = l?.Tipo == "CTe" ? "Ver DACTE" : "Ver DANFE";
        btCopiar.Text = "Copiar chave";
        btSalvarXml.Text = "Salvar XML como...";
        btSalvarXml.Enabled = l is not null && l.Situacao != CopiaPortal.Situacao;
    }

    async Task VerDanfe()
    {
        var sel = Selecionadas();
        if (sel.Count > 1) { await GerarVarios(sel); return; }
        if (Selecionada() is not { } l) return;
        if (!PodeAbrirPrevia(l))
        {
            Status("Essa nota ainda está só como resumo. O DANFE fica disponível quando o XML completo chegar.", Tema.Alerta);
            return;
        }
        await AbrirDanfe(l.Caminho);
    }

    /// <summary>Várias notas selecionadas: gera os PDFs numa pasta e abre a pasta.</summary>
    Task GerarVarios(List<LinhaDoc> sel) => DurantePdf(async () =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "PradoNFe", $"danfes-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var completos = sel.Where(x => x.Situacao == "XML completo").ToArray();
        var verduras = _verduras;
        int ok = 0, erro = 0;
        foreach (var (nota, i) in completos.Select((nota, i) => (nota, i)))
        {
            if (IsDisposed || Disposing) return;
            var l = nota;
            try
            {
                Status($"Gerando PDF {i + 1}/{completos.Length}...");
                var nome = $"{l.Data:yyyy-MM-dd} {Seguro(l.Emitente)} {l.Numero}.pdf".Trim();
                await GerarPdfParaArquivo(l.Caminho, Path.Combine(dir, nome), verduras);
                ok++;
            }
            catch (Exception ex) { if (!IsDisposed && !Disposing) Log($"PDF {l.Chave}: {ex.Message}"); erro++; }
        }
        if (IsDisposed || Disposing) return;
        Status($"{ok} PDF(s) gerado(s){(erro > 0 ? $", {erro} com erro (veja detalhes)" : "")}.", erro > 0 ? Tema.Alerta : Tema.Sucesso);
        if (ok > 0) Process.Start("explorer.exe", $"\"{dir}\"");
    });

    static string Seguro(string? s)
    {
        var t = new string((s ?? "").Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim();
        return t.Length > 40 ? t[..40] : t;
    }

    Task AbrirDanfe(string caminhoXml) => DurantePdf(async () =>
    {
        if (!PodeAbrirPrevia(LinhaDe(caminhoXml))) return;
        Status("Gerando PDF...");
        var pdf = await GerarPdfParaArquivo(caminhoXml, null, _verduras, previaInternaNfe: true);
        if (IsDisposed || Disposing) return;
        Process.Start(new ProcessStartInfo(pdf) { UseShellExecute = true });
        Status("PDF aberto no leitor padrão.", Tema.Sucesso);
    });

    // ---------------- Status ----------------

    void AtualizarStatusConsulta()
    {
        if (_cert?.Cnpj is null || string.IsNullOrWhiteSpace(_cfg.Pasta) || !Directory.Exists(_cfg.Pasta)) { Status(""); return; }
        var est = new EstadoStore(Path.Combine(_cfg.Pasta!, "_prado"));
        var ult = Empresas.SelectMany(e => new[] { TipoDoc.NFe, TipoDoc.CTe }.Select(t => est.Obter(e.Cnpj, t).UltimaConsulta)).Max();
        Status(ult is null ? "Ainda não buscou notas. Clique em \"Buscar notas novas\"." : $"Última busca: {ult:dd/MM HH:mm}. {MensagemEspera()}");
    }

    /// <summary>Com várias empresas, cada CNPJ tem sua espera; mostra quando a próxima libera.</summary>
    string MensagemEspera()
    {
        if (_cert?.Cnpj is null || _cfg.Pasta is null) return "";
        var est = new EstadoStore(Path.Combine(_cfg.Pasta, "_prado"));
        var tipos = Tipos();
        var esperas = Empresas.SelectMany(e => tipos.Select(t => est.Obter(e.Cnpj, t).ProximaConsultaPermitida)).ToList();
        var bloqueadas = esperas.Where(d => d > DateTimeOffset.Now).ToList();
        if (bloqueadas.Count == 0) return "Nova busca liberada.";
        if (bloqueadas.Count < esperas.Count) return $"Parte das consultas liberada; o resto às {bloqueadas.Min():HH:mm}.";
        return $"A SEFAZ só permite nova busca às {bloqueadas.Min():HH:mm}.";
    }

    void Status(string msg, Color? cor = null)
    {
        lbStatus.Text = msg;
        lbStatus.ForeColor = cor ?? Tema.TextoSuave;
        if (!string.IsNullOrEmpty(msg)) Log(msg);
    }

    void ChaveStatus(string msg, Color cor)
    {
        pnResultado.Visible = lbCaminho.Visible = false;
        if (blocoDeChaves is not null) blocoDeChaves.Height = LogicalToDeviceUnits(148);
        _ultimoXml = null;
        lbChaveStatus.Text = msg;
        lbChaveStatus.ForeColor = cor;
        Log(msg);
    }

    /// <summary>Mostra onde o XML ficou e oferece as ações; não abre nada sozinho.</summary>
    void ChaveResultado(string msg, string caminhoXml)
    {
        var conferencia = CopiaPortal.CaminhoDeConferencia(caminhoXml);
        ChaveStatus($"{msg} Salvo na pasta dos XMLs:", conferencia ? Tema.Alerta : Tema.Sucesso);
        btResXml.Enabled = btResPdf.Enabled = !conferencia;
        btResDanfe.Enabled = PodeAbrirPrevia(LinhaDe(caminhoXml));
        Log($"XML em {caminhoXml}");
        _ultimoXml = caminhoXml;
        lbCaminho.Text = caminhoXml;
        lbCaminho.Visible = true;
        btResDanfe.Text = caminhoXml.Contains($"{Path.DirectorySeparatorChar}CTe{Path.DirectorySeparatorChar}") ? "Abrir DACTE" : "Abrir DANFE";
        pnResultado.Visible = true;
        if (blocoDeChaves is not null) blocoDeChaves.Height = LogicalToDeviceUnits(216);
        btResDanfe.Focus();
    }

    static void MostrarNaPasta(string arquivo) => Process.Start("explorer.exe", $"/select,\"{arquivo}\"");

    static bool PodeAbrirPrevia(LinhaDoc l) =>
        l.Situacao == "XML completo" || (l.Situacao == CopiaPortal.Situacao && l.Tipo == "NFe");

    LinhaDoc LinhaDe(string caminho) =>
        _linhas.FirstOrDefault(l => l.Caminho == caminho)
        ?? new LinhaDoc(caminho.Contains($"{Path.DirectorySeparatorChar}CTe{Path.DirectorySeparatorChar}") ? "CTe" : "NFe",
            null, null, null, null, null, CopiaPortal.CaminhoDeConferencia(caminho) ? CopiaPortal.Situacao : "XML completo",
            Path.GetFileNameWithoutExtension(caminho), caminho);

    /// <summary>Uma nota: "Salvar como" com nome escolhido. Várias: copia para uma pasta escolhida.</summary>
    void SalvarXmls(List<LinhaDoc> notas)
    {
        notas = notas.Where(l => l.Situacao != CopiaPortal.Situacao).ToList();
        if (notas.Count == 0) return;
        if (notas.Count == 1)
        {
            var l = notas[0];
            using var dlg = new SaveFileDialog { FileName = Path.GetFileName(l.Caminho), Filter = "XML (*.xml)|*.xml", Title = "Salvar XML" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            File.Copy(l.Caminho, dlg.FileName, overwrite: true);
            Status($"XML salvo em {dlg.FileName}", Tema.Sucesso);
            return;
        }
        using var pasta = new FolderBrowserDialog { Description = $"Pasta para copiar {notas.Count} XML(s)", UseDescriptionForTitle = true };
        if (pasta.ShowDialog(this) != DialogResult.OK) return;
        var n = 0;
        foreach (var l in notas)
        {
            try { File.Copy(l.Caminho, Path.Combine(pasta.SelectedPath, Path.GetFileName(l.Caminho)), overwrite: true); n++; }
            catch (Exception ex) { Log($"Copiar {l.Caminho}: {ex.Message}"); }
        }
        Status($"{n} XML(s) copiados para {pasta.SelectedPath}", Tema.Sucesso);
        Process.Start("explorer.exe", $"\"{pasta.SelectedPath}\"");
    }

    Task SalvarPdf(string caminhoXml) => DurantePdf(async () =>
    {
        if (LinhaDe(caminhoXml).Situacao == CopiaPortal.Situacao) return;
        using var dlg = new SaveFileDialog { FileName = Path.GetFileNameWithoutExtension(caminhoXml) + ".pdf", Filter = "PDF (*.pdf)|*.pdf", Title = "Salvar DANFE em PDF" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var destino = dlg.FileName;
        Status("Gerando PDF...");
        await GerarPdfParaArquivo(caminhoXml, destino, _verduras);
        if (!IsDisposed && !Disposing) Status($"PDF salvo em {destino}", Tema.Sucesso);
    });

    Task<string> GerarPdfParaArquivo(string caminhoXml, string? destino, Verduras? verduras, bool previaInternaNfe = false)
    {
        Action? atraso = SaidaTesteResponsividade is null ? null : () => Thread.Sleep(1200);
        return Documentos.GerarPdfAsync(caminhoXml, destino, verduras, atraso, previaInternaNfe);
    }

    async Task DurantePdf(Func<Task> operacao)
    {
        if (_gerandoPdf)
        {
            Status("Já tem um PDF sendo gerado. Espere terminar.", Tema.Alerta);
            return;
        }
        _gerandoPdf = true;
        try { await operacao(); }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                Status($"Não consegui gerar ou abrir o PDF: {ex.Message}", Tema.Erro);
                Log($"PDF: {ex}");
            }
        }
        finally { _gerandoPdf = false; }
    }

    void Log(string msg) => txLog.AppendText($"{DateTime.Now:HH:mm:ss}  {msg}{Environment.NewLine}");

    static string Explicar(Exception ex)
    {
        var msg = ex.GetBaseException().Message;
        if (msg.Contains("SSL", StringComparison.OrdinalIgnoreCase) || msg.Contains("TLS", StringComparison.OrdinalIgnoreCase) || msg.Contains("trust", StringComparison.OrdinalIgnoreCase))
            msg += " (falha na conexão segura: verifique internet/proxy do trabalho e se o certificado está válido)";
        return msg;
    }

    static string Digitos(string s) => new(s.Where(char.IsDigit).ToArray());
}
