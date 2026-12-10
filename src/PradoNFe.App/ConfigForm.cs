namespace PradoNFe.App;

/// <summary>Janela de configurações: certificado, UF, pasta e opções. Fica fora da tela principal.</summary>
public sealed class ConfigForm : Form
{
    readonly Configuracao _cfg;
    readonly ComboBox cbCert = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 520 };
    readonly Label lbCertInfo = new() { AutoSize = true, Tag = Tema.PapelFixo, MaximumSize = new Size(560, 0) };
    readonly ComboBox cbUf = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
    readonly TextBox txPasta = new() { Width = 420, ReadOnly = true };
    readonly CheckBox ckNFe = new() { Text = "NF-e", AutoSize = true };
    readonly CheckBox ckCTe = new() { Text = "CT-e", AutoSize = true };
    readonly CheckBox ckCiencia = new() { Text = "Dar ciência automaticamente (necessário para receber o XML completo)", AutoSize = true };
    readonly CheckBox ckAuto = new() { Text = "Buscar notas novas sozinho enquanto o programa estiver aberto", AutoSize = true };
    List<InfoCertificado> _certs = new();

    public ConfigForm(Configuracao cfg)
    {
        _cfg = cfg;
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
        p.Controls.Add(Tema.Titulo("Estado (UF) da empresa"));
        p.Controls.Add(cbUf);
        p.Controls.Add(Tema.Espaco());
        p.Controls.Add(Tema.Titulo("Pasta onde salvar os XMLs"));
        p.Controls.Add(Linha(txPasta, btPasta));
        p.Controls.Add(Tema.Espaco());
        p.Controls.Add(Tema.Titulo("O que buscar"));
        p.Controls.Add(Linha(ckNFe, ckCTe));
        p.Controls.Add(ckCiencia);
        p.Controls.Add(ckAuto);
        p.Controls.Add(Tema.Espaco());
        p.Controls.Add(Linha(btSalvar, btCancelar));
        Controls.Add(p);

        foreach (var (cod, sigla) in Configuracao.Ufs) cbUf.Items.Add(new ItemUf(cod, sigla));
        cbUf.SelectedItem = cbUf.Items.Cast<ItemUf>().FirstOrDefault(u => u.Codigo == _cfg.CodigoUf);
        txPasta.Text = _cfg.Pasta ?? "";
        ckNFe.Checked = _cfg.BaixarNFe;
        ckCTe.Checked = _cfg.BaixarCTe;
        ckCiencia.Checked = _cfg.CienciaAutomatica;
        ckAuto.Checked = _cfg.Automatico;
        CarregarCertificados();

        cbCert.SelectedIndexChanged += (_, _) => MostrarInfoCert();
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
        _cfg.CodigoUf = (cbUf.SelectedItem as ItemUf)?.Codigo ?? 35;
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
