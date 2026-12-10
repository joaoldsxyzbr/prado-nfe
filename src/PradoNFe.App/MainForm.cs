using System.Diagnostics;
using PradoNFe.Core;
using PradoNFe.Sefaz;

namespace PradoNFe.App;

public sealed class MainForm : Form
{
    readonly Configuracao _cfg = Configuracao.Carregar();
    readonly Documentos _docs = new();
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 5 * 60 * 1000 };
    bool _ocupado;

    // Controles
    readonly ComboBox cbCert = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    readonly Button btRecarregarCert = new() { Text = "Recarregar", AutoSize = true };
    readonly ComboBox cbUf = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
    readonly TextBox txCnpj = new() { Width = 140, PlaceholderText = "CNPJ (se não detectar)" };
    readonly TextBox txPasta = new() { Dock = DockStyle.Fill, ReadOnly = true };
    readonly Button btPasta = new() { Text = "Escolher...", AutoSize = true };
    readonly Button btAbrirPasta = new() { Text = "Abrir pasta", AutoSize = true };
    readonly CheckBox ckNFe = new() { Text = "NF-e", AutoSize = true };
    readonly CheckBox ckCTe = new() { Text = "CT-e", AutoSize = true };
    readonly CheckBox ckCiencia = new() { Text = "Ciência automática (para obter XML completo)", AutoSize = true };
    readonly CheckBox ckAuto = new() { Text = "Baixar sozinho enquanto aberto", AutoSize = true };
    readonly Button btBaixar = new() { Text = "Baixar agora", AutoSize = true, Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold) };
    readonly Button btChave = new() { Text = "Baixar por chave...", AutoSize = true };
    readonly TextBox txFiltro = new() { Width = 260, PlaceholderText = "Filtrar por emitente, número ou chave" };
    readonly Label lbTotal = new() { AutoSize = true, Padding = new Padding(8, 6, 0, 0) };
    readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoGenerateColumns = false, RowHeadersVisible = false,
        MultiSelect = false,
    };
    readonly TextBox txLog = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
    List<LinhaDoc> _linhas = new();

    public MainForm()
    {
        Text = "Prado NF-e";
        Width = 1100; Height = 720;
        StartPosition = FormStartPosition.CenterScreen;
        MontarTela();
        CarregarValores();
        _timer.Tick += async (_, _) => { if (ckAuto.Checked) await Baixar(automatico: true); };
        _timer.Start();
    }

    void MontarTela()
    {
        var topo = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(8) };
        topo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        topo.Controls.Add(Rotulo("Certificado:"), 0, 0);
        topo.Controls.Add(cbCert, 1, 0);
        topo.Controls.Add(btRecarregarCert, 2, 0);

        var linhaUf = Fluxo(Rotulo("UF da empresa:"), cbUf, Rotulo("CNPJ:"), txCnpj);
        topo.Controls.Add(Rotulo("Empresa:"), 0, 1);
        topo.Controls.Add(linhaUf, 1, 1);

        topo.Controls.Add(Rotulo("Pasta dos XMLs:"), 0, 2);
        topo.Controls.Add(txPasta, 1, 2);
        topo.Controls.Add(Fluxo(btPasta, btAbrirPasta), 2, 2);

        topo.Controls.Add(Rotulo("Baixar:"), 0, 3);
        topo.Controls.Add(Fluxo(ckNFe, ckCTe, ckCiencia, ckAuto), 1, 3);

        topo.Controls.Add(Fluxo(btBaixar, btChave, txFiltro, lbTotal), 1, 4);

        grid.Columns.AddRange(
            Col("Tipo", nameof(LinhaDoc.Tipo), 50),
            Col("Emissão", nameof(LinhaDoc.Data), 120, "dd/MM/yyyy HH:mm"),
            Col("Número", nameof(LinhaDoc.Numero), 80),
            Col("Emitente", nameof(LinhaDoc.Emitente), 300),
            Col("CNPJ emitente", nameof(LinhaDoc.CnpjEmitente), 120),
            Col("Valor", nameof(LinhaDoc.Valor), 100, "N2"),
            Col("Situação", nameof(LinhaDoc.Situacao), 110),
            Col("Chave", nameof(LinhaDoc.Chave), 330));
        grid.Columns[5].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 420 };
        split.Panel1.Controls.Add(grid);
        split.Panel2.Controls.Add(txLog);

        var dica = new Label
        {
            Dock = DockStyle.Bottom, AutoSize = false, Height = 22, Padding = new Padding(8, 4, 0, 0),
            Text = "Dois cliques numa nota abrem o DANFE/DACTE. Botão direito: abrir o XML na pasta.",
        };

        Controls.Add(split);
        Controls.Add(dica);
        Controls.Add(topo);

        btRecarregarCert.Click += (_, _) => CarregarCertificados();
        btPasta.Click += (_, _) => EscolherPasta();
        btAbrirPasta.Click += (_, _) => { if (Directory.Exists(txPasta.Text)) Process.Start("explorer.exe", txPasta.Text); };
        btBaixar.Click += async (_, _) => await Baixar(automatico: false);
        btChave.Click += async (_, _) => await BaixarPorChave();
        txFiltro.TextChanged += (_, _) => AplicarFiltro();
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirPdf(); };
        grid.CellMouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            grid.Rows[e.RowIndex].Selected = true;
            if (grid.Rows[e.RowIndex].DataBoundItem is LinhaDoc l)
                Process.Start("explorer.exe", $"/select,\"{l.Caminho}\"");
        };
        cbCert.SelectedIndexChanged += (_, _) => { AtualizarCnpjDetectado(); SalvarValores(); RecarregarLista(); };
        foreach (var c in new Control[] { cbUf, txCnpj, ckNFe, ckCTe, ckCiencia, ckAuto })
        {
            if (c is CheckBox ck) ck.CheckedChanged += (_, _) => SalvarValores();
            else if (c is ComboBox cb) cb.SelectedIndexChanged += (_, _) => SalvarValores();
            else c.Leave += (_, _) => { SalvarValores(); RecarregarLista(); };
        }
    }

    void CarregarValores()
    {
        foreach (var (cod, sigla) in Configuracao.Ufs) cbUf.Items.Add(new ItemUf(cod, sigla));
        cbUf.SelectedItem = cbUf.Items.Cast<ItemUf>().FirstOrDefault(u => u.Codigo == _cfg.CodigoUf);
        txCnpj.Text = _cfg.CnpjManual ?? "";
        txPasta.Text = _cfg.Pasta ?? "";
        ckNFe.Checked = _cfg.BaixarNFe;
        ckCTe.Checked = _cfg.BaixarCTe;
        ckCiencia.Checked = _cfg.CienciaAutomatica;
        ckAuto.Checked = _cfg.Automatico;
        CarregarCertificados();
        RecarregarLista();
    }

    void SalvarValores()
    {
        _cfg.Thumbprint = (cbCert.SelectedItem as InfoCertificado)?.Thumbprint ?? _cfg.Thumbprint;
        _cfg.CodigoUf = (cbUf.SelectedItem as ItemUf)?.Codigo ?? _cfg.CodigoUf;
        _cfg.CnpjManual = string.IsNullOrWhiteSpace(txCnpj.Text) ? null : Digitos(txCnpj.Text);
        _cfg.Pasta = string.IsNullOrWhiteSpace(txPasta.Text) ? null : txPasta.Text;
        _cfg.BaixarNFe = ckNFe.Checked;
        _cfg.BaixarCTe = ckCTe.Checked;
        _cfg.CienciaAutomatica = ckCiencia.Checked;
        _cfg.Automatico = ckAuto.Checked;
        _cfg.Salvar();
    }

    void CarregarCertificados()
    {
        cbCert.Items.Clear();
        var certs = Certificados.Listar();
        foreach (var c in certs) cbCert.Items.Add(c);
        cbCert.SelectedItem = certs.FirstOrDefault(c => c.Thumbprint == _cfg.Thumbprint) ?? certs.FirstOrDefault();
        if (certs.Count == 0)
            Log("Nenhum certificado com chave privada encontrado no Windows. Se for A3, conecte o token e clique em Recarregar.");
        else
            foreach (var c in certs)
                Log($"Certificado: {c.Nome} | CNPJ {c.Cnpj ?? "não detectado"} | {c.Tipo} | chave {(c.Exportavel ? "exportável" : "não exportável")} | vence {c.Validade:dd/MM/yyyy} | repositório: {c.Local}");
    }

    void AtualizarCnpjDetectado()
    {
        if (cbCert.SelectedItem is InfoCertificado c && c.Cnpj is not null && string.IsNullOrWhiteSpace(_cfg.CnpjManual))
            txCnpj.PlaceholderText = c.Cnpj;
    }

    string? CnpjAtual()
    {
        var manual = Digitos(txCnpj.Text);
        if (manual.Length is 11 or 14) return manual;
        return (cbCert.SelectedItem as InfoCertificado)?.Cnpj;
    }

    void EscolherPasta()
    {
        using var dlg = new FolderBrowserDialog { Description = "Pasta onde os XMLs serão salvos", UseDescriptionForTitle = true, SelectedPath = txPasta.Text };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        txPasta.Text = dlg.SelectedPath;
        SalvarValores();
        RecarregarLista();
    }

    (Sincronizador S, string Cnpj, int Uf)? Preparar(bool silencioso)
    {
        string? erro = null;
        var cnpj = CnpjAtual();
        if (cbCert.SelectedItem is not InfoCertificado info) erro = "Escolha o certificado.";
        else if (info.Vencido) erro = "O certificado escolhido está vencido.";
        else if (string.IsNullOrWhiteSpace(txPasta.Text)) erro = "Escolha a pasta onde salvar os XMLs.";
        else if (cnpj is null) erro = "Não consegui ler o CNPJ do certificado. Digite o CNPJ.";
        if (erro is not null) { if (!silencioso) MessageBox.Show(this, erro, Text); else Log(erro); return null; }

        var cert = Certificados.Abrir(((InfoCertificado)cbCert.SelectedItem!).Thumbprint);
        if (cert is null) { Log("Certificado não encontrado no Windows. Clique em Recarregar."); return null; }

        var arm = new Armazenamento(txPasta.Text);
        var estado = new EstadoStore(arm.PastaInterna);
        var gateway = new ZeusSefazGateway(cert, _cfg.ValidarCertificadoServidor);
        return (new Sincronizador(gateway, arm, estado), cnpj!, (cbUf.SelectedItem as ItemUf)?.Codigo ?? 35);
    }

    async Task Baixar(bool automatico)
    {
        if (_ocupado) return;
        var p = Preparar(silencioso: automatico);
        if (p is null) return;
        var (s, cnpj, uf) = p.Value;
        var tipos = new List<TipoDoc>();
        if (ckNFe.Checked) tipos.Add(TipoDoc.NFe);
        if (ckCTe.Checked) tipos.Add(TipoDoc.CTe);
        var ciencia = ckCiencia.Checked;

        await Executar(async prog =>
        {
            foreach (var t in tipos)
            {
                try { await Task.Run(() => s.Sincronizar(cnpj, uf, t, prog)); }
                catch (Exception ex) { prog.Report($"{t}: erro de comunicação: {Explicar(ex)}"); }
            }
            if (ciencia && tipos.Contains(TipoDoc.NFe))
            {
                try { await Task.Run(() => s.EnviarCiencias(cnpj, prog)); }
                catch (Exception ex) { prog.Report($"Ciência: erro: {Explicar(ex)}"); }
            }
        });
    }

    async Task BaixarPorChave()
    {
        var chave = Perguntar("Baixar por chave de acesso", "Cole a chave de acesso da NF-e (44 dígitos):");
        if (string.IsNullOrWhiteSpace(chave)) return;
        var p = Preparar(silencioso: false);
        if (p is null) return;
        var (s, cnpj, uf) = p.Value;
        await Executar(async prog =>
        {
            try
            {
                var r = await Task.Run(() => s.BaixarPorChave(cnpj, uf, chave));
                prog.Report($"Chave {Digitos(chave)}: {r.Mensagem}");
                if (!r.Sucesso) MessageBox.Show(this, r.Mensagem, Text);
            }
            catch (Exception ex) { prog.Report($"Erro: {Explicar(ex)}"); }
        });
    }

    async Task Executar(Func<IProgress<string>, Task> acao)
    {
        _ocupado = true;
        btBaixar.Enabled = btChave.Enabled = false;
        UseWaitCursor = true;
        try { await acao(new Progress<string>(Log)); }
        finally
        {
            _ocupado = false;
            btBaixar.Enabled = btChave.Enabled = true;
            UseWaitCursor = false;
            RecarregarLista();
        }
    }

    void RecarregarLista()
    {
        var cnpj = CnpjAtual();
        _linhas = (cnpj is null || !Directory.Exists(txPasta.Text)) ? new() : _docs.Listar(txPasta.Text, cnpj);
        AplicarFiltro();
    }

    void AplicarFiltro()
    {
        var f = txFiltro.Text.Trim();
        var vis = string.IsNullOrEmpty(f) ? _linhas : _linhas.Where(l =>
            (l.Emitente?.Contains(f, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (l.Numero?.Contains(f) ?? false) || (l.Chave?.Contains(f) ?? false) ||
            (l.CnpjEmitente?.Contains(f) ?? false)).ToList();
        grid.DataSource = vis;
        lbTotal.Text = $"{vis.Count} documentos";
    }

    void AbrirPdf()
    {
        if (grid.CurrentRow?.DataBoundItem is not LinhaDoc l) return;
        try { UseWaitCursor = true; Documentos.AbrirPdf(l); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
        finally { UseWaitCursor = false; }
    }

    void Log(string msg)
    {
        txLog.AppendText($"{DateTime.Now:HH:mm:ss}  {msg}{Environment.NewLine}");
    }

    static string Explicar(Exception ex)
    {
        var msg = ex.GetBaseException().Message;
        if (msg.Contains("SSL", StringComparison.OrdinalIgnoreCase) || msg.Contains("TLS", StringComparison.OrdinalIgnoreCase) || msg.Contains("trust", StringComparison.OrdinalIgnoreCase))
            msg += " (falha na conexão segura: verifique internet/proxy do trabalho e se o certificado está válido)";
        return msg;
    }

    static string Digitos(string s) => new(s.Where(char.IsDigit).ToArray());

    static Label Rotulo(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 0, 0) };

    static FlowLayoutPanel Fluxo(params Control[] cs)
    {
        var f = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        f.Controls.AddRange(cs);
        return f;
    }

    static DataGridViewTextBoxColumn Col(string titulo, string prop, int largura, string? formato = null)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = titulo, DataPropertyName = prop, Width = largura };
        if (formato is not null) c.DefaultCellStyle.Format = formato;
        return c;
    }

    string? Perguntar(string titulo, string texto)
    {
        using var f = new Form { Text = titulo, Width = 520, Height = 150, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        var lb = new Label { Text = texto, Left = 10, Top = 10, AutoSize = true };
        var tx = new TextBox { Left = 10, Top = 35, Width = 480 };
        var ok = new Button { Text = "OK", Left = 330, Top = 70, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Cancelar", Left = 415, Top = 70, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange(new Control[] { lb, tx, ok, cancel });
        f.AcceptButton = ok; f.CancelButton = cancel;
        return f.ShowDialog(this) == DialogResult.OK ? tx.Text : null;
    }

    sealed record ItemUf(int Codigo, string Sigla) { public override string ToString() => Sigla; }
}
