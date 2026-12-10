namespace PradoNFe.App;

/// <summary>Janela de configurações: certificado, UF, pasta e opções. Fica fora da tela principal.</summary>
public sealed class ConfigForm : Form
{
    readonly Configuracao _cfg;
    readonly ComboBox cbCert = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 520 };
    readonly Label lbCertInfo = new() { AutoSize = true, Tag = Tema.PapelFixo, MaximumSize = new Size(560, 0) };
    readonly TextBox txPasta = new() { Width = 420, ReadOnly = true };
    readonly CheckBox ckNFe = new() { Text = "NF-e", AutoSize = true };
    readonly CheckBox ckCTe = new() { Text = "CT-e", AutoSize = true };
    readonly CheckBox ckCiencia = new() { Text = "Dar ciência automaticamente (necessário para receber o XML completo)", AutoSize = true };
    readonly CheckBox ckAuto = new() { Text = "Buscar notas novas sozinho enquanto o programa estiver aberto", AutoSize = true };
    readonly ListBox lbEmpresas = new() { Width = 380, Height = 220, IntegralHeight = false };
    readonly TextBox txCnpj = new() { Width = 170, PlaceholderText = "CNPJ (só números)" };
    readonly TextBox txApelido = new() { Width = 120, PlaceholderText = "Apelido (ex. Loja 2)" };
    readonly ComboBox cbUfEmp = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 64 };
    readonly Label lbEmpAviso = new() { AutoSize = true, Tag = Tema.PapelFixo, MaximumSize = new Size(380, 0) };
    List<InfoCertificado> _certs = new();
    readonly List<Empresa> _empresas;

    public ConfigForm(Configuracao cfg)
    {
        _cfg = cfg;
        _empresas = cfg.Empresas.Select(e => new Empresa { Cnpj = e.Cnpj, Uf = e.Uf, Apelido = e.Apelido }).ToList();
        Text = "Configurações";
        Font = Tema.Fonte;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(20);

        var btRecarregar = Tema.BotaoLink("Recarregar certificados");
        var btPasta = Tema.BotaoSecundario("Escolher...");
        var btSalvar = Tema.BotaoPrimario("Salvar");
        var btCancelar = Tema.BotaoSecundario("Cancelar");

        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        p.Controls.Add(Tema.Titulo("Certificado digital"));
        p.Controls.Add(cbCert);
        p.Controls.Add(lbCertInfo);
        p.Controls.Add(btRecarregar);
        p.Controls.Add(Tema.Espaco());
        p.Controls.Add(Tema.Titulo("Pasta onde salvar os XMLs"));
        p.Controls.Add(Linha(txPasta, btPasta));
        p.Controls.Add(Tema.Espaco());
        p.Controls.Add(Tema.Titulo("O que buscar"));
        p.Controls.Add(Linha(ckNFe, ckCTe));
        p.Controls.Add(ckCiencia);
        p.Controls.Add(ckAuto);

        var btAdd = Tema.BotaoSecundario("Adicionar");
        var btRem = Tema.BotaoLink("Remover selecionada");
        var e = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(28, 0, 0, 0) };
        e.Controls.Add(Tema.Titulo("Empresas consultadas (matriz e filiais)"));
        e.Controls.Add(Tema.Suave("A SEFAZ entrega notas por CNPJ completo. O certificado da\nmatriz consulta as filiais de mesma raiz (8 primeiros dígitos)."));
        e.Controls.Add(lbEmpresas);
        e.Controls.Add(btRem);
        e.Controls.Add(Linha(txCnpj, cbUfEmp));
        e.Controls.Add(Linha(txApelido, btAdd));
        e.Controls.Add(lbEmpAviso);

        var colunas = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        colunas.Controls.Add(p);
        colunas.Controls.Add(e);
        var raiz = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        raiz.Controls.Add(colunas);
        raiz.Controls.Add(Tema.Espaco());
        raiz.Controls.Add(Linha(btSalvar, btCancelar));
        Controls.Add(raiz);

        foreach (var (cod, sigla) in Configuracao.Ufs) cbUfEmp.Items.Add(new ItemUf(cod, sigla));
        cbUfEmp.SelectedItem = cbUfEmp.Items.Cast<ItemUf>().FirstOrDefault(u => u.Codigo == _cfg.CodigoUf);
        btAdd.Click += (_, _) => AdicionarEmpresa();
        txCnpj.KeyDown += (_, a) => { if (a.KeyCode == Keys.Enter) { a.SuppressKeyPress = true; AdicionarEmpresa(); } };
        txApelido.KeyDown += (_, a) => { if (a.KeyCode == Keys.Enter) { a.SuppressKeyPress = true; AdicionarEmpresa(); } };
        btRem.Click += (_, _) =>
        {
            if (lbEmpresas.SelectedIndex < 0) return;
            _empresas.RemoveAt(lbEmpresas.SelectedIndex);
            AtualizarEmpresas();
        };

        txPasta.Text = _cfg.Pasta ?? "";
        ckNFe.Checked = _cfg.BaixarNFe;
        ckCTe.Checked = _cfg.BaixarCTe;
        ckCiencia.Checked = _cfg.CienciaAutomatica;
        ckAuto.Checked = _cfg.Automatico;
        CarregarCertificados();

        cbCert.SelectedIndexChanged += (_, _) => { MostrarInfoCert(); GarantirMatriz(); AtualizarEmpresas(); };
        btRecarregar.Click += (_, _) => CarregarCertificados();
        btPasta.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { Description = "Pasta onde os XMLs serão salvos", UseDescriptionForTitle = true, SelectedPath = txPasta.Text };
            if (dlg.ShowDialog(this) == DialogResult.OK) txPasta.Text = dlg.SelectedPath;
        };
        btCancelar.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        btSalvar.Click += (_, _) => Salvar();
        AcceptButton = btSalvar;
        CancelButton = btCancelar;
        Tema.Aplicar(this);
        MostrarInfoCert();
        GarantirMatriz();
        AtualizarEmpresas();
    }

    string? CnpjCert => cbCert.SelectedIndex >= 0 ? _certs[cbCert.SelectedIndex].Cnpj : null;

    /// <summary>Lista vazia: começa com o CNPJ do próprio certificado.</summary>
    void GarantirMatriz()
    {
        if (_empresas.Count == 0 && CnpjCert is { } c)
            _empresas.Add(new Empresa { Cnpj = c, Uf = _cfg.CodigoUf, Apelido = "Matriz" });
    }

    void AtualizarEmpresas()
    {
        lbEmpresas.Items.Clear();
        foreach (var emp in _empresas)
        {
            var uf = Configuracao.Ufs.FirstOrDefault(u => u.Codigo == emp.Uf).Sigla ?? "?";
            lbEmpresas.Items.Add($"{emp.Rotulo}  ·  {uf}");
        }
        var raiz = CnpjCert?[..8];
        var fora = raiz is null ? 0 : _empresas.Count(x => !x.Cnpj.StartsWith(raiz));
        lbEmpAviso.Text = fora > 0
            ? $"Atenção: {fora} CNPJ(s) com raiz diferente do certificado. A SEFAZ deve recusar esses."
            : $"{_empresas.Count} empresa(s). Cada uma tem sua fila e espera própria na SEFAZ.";
        lbEmpAviso.ForeColor = fora > 0 ? Tema.Alerta : Tema.TextoSuave;
    }

    void AdicionarEmpresa()
    {
        var cnpj = new string(txCnpj.Text.Where(char.IsDigit).ToArray());
        if (!Empresa.CnpjValido(cnpj)) { MessageBox.Show(this, "CNPJ inválido. Confira os 14 dígitos.", Text); return; }
        if (_empresas.Any(x => x.Cnpj == cnpj)) { MessageBox.Show(this, "Esse CNPJ já está na lista.", Text); return; }
        _empresas.Add(new Empresa
        {
            Cnpj = cnpj,
            Uf = (cbUfEmp.SelectedItem as ItemUf)?.Codigo ?? 35,
            Apelido = string.IsNullOrWhiteSpace(txApelido.Text) ? null : txApelido.Text.Trim(),
        });
        txCnpj.Clear(); txApelido.Clear(); txCnpj.Focus();
        AtualizarEmpresas();
    }

    void CarregarCertificados()
    {
        _certs = Certificados.Listar();
        cbCert.Items.Clear();
        foreach (var c in _certs) cbCert.Items.Add($"{c.Nome}  ·  {Formatar.Cnpj(c.Cnpj)}");
        var idx = _certs.FindIndex(c => c.Thumbprint == _cfg.Thumbprint);
        cbCert.SelectedIndex = idx >= 0 ? idx : (_certs.Count > 0 ? 0 : -1);
        MostrarInfoCert();
    }

    void MostrarInfoCert()
    {
        if (cbCert.SelectedIndex < 0)
        {
            lbCertInfo.Text = "Nenhum certificado de empresa (e-CNPJ) encontrado neste Windows. Se for token/cartão, conecte e clique em Recarregar.";
            lbCertInfo.ForeColor = Tema.Erro;
            return;
        }
        var c = _certs[cbCert.SelectedIndex];
        var tipo = c.Tipo.StartsWith("A1") ? "A1 (instalado no Windows)" : $"{c.Tipo} (token/cartão: pode pedir PIN)";
        lbCertInfo.Text = $"Tipo: {tipo}  ·  Chave {(c.Exportavel ? "exportável" : "não exportável")}  ·  " +
                          (c.Vencido ? $"VENCIDO em {c.Validade:dd/MM/yyyy}" : $"Válido até {c.Validade:dd/MM/yyyy}");
        lbCertInfo.ForeColor = c.Vencido ? Tema.Erro : Tema.TextoSuave;
    }

    void Salvar()
    {
        if (cbCert.SelectedIndex < 0) { MessageBox.Show(this, "Escolha um certificado.", Text); return; }
        if (string.IsNullOrWhiteSpace(txPasta.Text)) { MessageBox.Show(this, "Escolha a pasta onde salvar os XMLs.", Text); return; }
        if (!ckNFe.Checked && !ckCTe.Checked) { MessageBox.Show(this, "Marque NF-e, CT-e ou os dois.", Text); return; }

        var c = _certs[cbCert.SelectedIndex];
        _cfg.Thumbprint = c.Thumbprint;
        _cfg.CnpjManual = null;
        if (_empresas.Count == 0) { MessageBox.Show(this, "Cadastre pelo menos uma empresa (CNPJ).", Text); return; }
        _cfg.Empresas = _empresas;
        _cfg.CodigoUf = _empresas[0].Uf;
        _cfg.Pasta = txPasta.Text;
        _cfg.BaixarNFe = ckNFe.Checked;
        _cfg.BaixarCTe = ckCTe.Checked;
        _cfg.CienciaAutomatica = ckCiencia.Checked;
        _cfg.Automatico = ckAuto.Checked;
        _cfg.Salvar();
        DialogResult = DialogResult.OK;
        Close();
    }

    static FlowLayoutPanel Linha(params Control[] cs)
    {
        var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        f.Controls.AddRange(cs);
        return f;
    }

    sealed record ItemUf(int Codigo, string Sigla) { public override string ToString() => Sigla; }
}
