using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PradoNFe.Core;

namespace PradoNFe.App;

/// <summary>
/// Fallback pelo portal da SEFAZ, num navegador embutido (Edge/WebView2).
/// O certificado é escolhido automaticamente no repositório do Windows (a chave nunca sai de lá).
/// O captcha é resolvido pela pessoa. Quando o portal entrega o XML ("Download do documento"),
/// o arquivo fica em uma área separada de conferência.
/// </summary>
public sealed class PortalForm : Form
{
    // Endereços públicos do portal. Se mudarem, os botões "Início" levam à página principal.
    const string NFeConsulta = "https://www.nfe.fazenda.gov.br/portal/consultaRecaptcha.aspx?tipoConsulta=completa&tipoConteudo=XbSeqxE8pl8=";
    const string NFeInicio = "https://www.nfe.fazenda.gov.br/portal/principal.aspx";
    const string CTeInicio = "https://www.cte.fazenda.gov.br/portal/principal.aspx";

    static readonly Lazy<string> ScriptDownload = new(() =>
    {
        using var stream = typeof(PortalForm).Assembly.GetManifestResourceStream("portal-download.js")
            ?? throw new InvalidOperationException("Recurso do Portal indisponível.");
        using var leitor = new StreamReader(stream);
        return leitor.ReadToEnd();
    });
    bool _tentouDownload, _iniciouDownload, _aceitouAviso;
    string? _paginaDownload;
    ulong _navegacao;
    readonly string _thumbprint;
    readonly Armazenamento _arm;
    readonly List<Empresa> _empresas;
    readonly string? _chave;
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    readonly Label lbStatus = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = Tema.PapelFixo };

    /// <summary>Cópia de conferência salva nesta janela.</summary>
    public string? Salvo { get; private set; }

    public PortalForm(string thumbprint, Armazenamento arm, List<Empresa> empresas, string? chave)
    {
        _thumbprint = thumbprint; _arm = arm; _empresas = empresas; _chave = chave;
        Text = "Portal da SEFAZ (fallback)";
        Font = Tema.Fonte;
        StartPosition = FormStartPosition.CenterParent;
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        Size = new Size(Math.Min(1200, area.Width - 60), Math.Min(820, area.Height - 60));

        var btNFe = Tema.BotaoSecundario("Consulta NF-e");
        var btNFeInicio = Tema.BotaoLink("Início NF-e");
        var btCTe = Tema.BotaoLink("Portal CT-e");
        var btCopiar = Tema.BotaoLink("Copiar chave");
        var barra = new TableLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(12, 8, 12, 6), ColumnCount = 2, Tag = Tema.PapelBarra };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var fb = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Tag = Tema.PapelBarra, Margin = new Padding(0) };
        fb.Controls.AddRange(new Control[] { btNFe, btNFeInicio, btCTe, btCopiar });
        barra.Controls.Add(fb, 0, 0);
        barra.Controls.Add(lbStatus, 1, 0);
        Controls.Add(web);
        Controls.Add(barra);

        btCopiar.Visible = chave is not null;
        btNFe.Click += (_, _) => Ir(NFeConsulta);
        btNFeInicio.Click += (_, _) => Ir(NFeInicio);
        btCTe.Click += (_, _) => Ir(CTeInicio);
        btCopiar.Click += (_, _) => { if (_chave is not null) Clipboard.SetText(_chave); Status("Chave copiada. Cole no campo da chave (Ctrl+V).", Tema.TextoSuave); };

        Tema.Aplicar(this);
        Shown += async (_, _) => await Iniciar();
    }

    void Ir(string url)
    {
        if (web.CoreWebView2 is not { } core) return;
        // WebView2 aplica esta opção ao carregar um documento; não altere só na hora do clique.
        core.Settings.AreDefaultScriptDialogsEnabled = !PortalDownload.Origem(url) ||
            _chave is not { } chave || !PortalConsulta.ChaveConfere(null, chave) || Chaves.EhCTe(chave);
        core.Navigate(url);
    }

    async Task Iniciar()
    {
        Status("Abrindo o portal...", Tema.TextoSuave);
        try
        {
            var dados = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PradoNFe", "WebView2");
            var env = await CoreWebView2Environment.CreateAsync(null, dados);
            await web.EnsureCoreWebView2Async(env);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            Status("Falta o componente WebView2 do Edge neste Windows. Instale em go.microsoft.com/fwlink/p/?LinkId=2124703 e abra de novo.", Tema.Erro);
            return;
        }
        catch (Exception ex)
        {
            Status($"Não consegui abrir o navegador embutido: {ex.GetBaseException().Message}", Tema.Erro);
            return;
        }

        var core = web.CoreWebView2;
        core.NavigationStarting += (_, e) =>
        {
            if (!PortalConsulta.EnderecoOficial(e.Uri)) { e.Cancel = true; return; }
            _navegacao = e.NavigationId;
            _paginaDownload = null;
        };
        core.ScriptDialogOpening += (_, e) =>
        {
            if (_paginaDownload is { } pagina &&
                PortalDownload.Confirma(!_aceitouAviso && !_iniciouDownload,
                    !string.IsNullOrWhiteSpace(_thumbprint),
                    e.Kind == CoreWebView2ScriptDialogKind.Confirm, pagina, e.Uri, e.Message)
                && string.Equals(core.Source, pagina, StringComparison.Ordinal))
            {
                _aceitouAviso = true;
                e.Accept();
            }
            else
            {
                _paginaDownload = null;
                if (e.Kind is CoreWebView2ScriptDialogKind.Confirm or CoreWebView2ScriptDialogKind.Alert)
                {
                    // Para qualquer caixa fora da autorização automática, a decisão é da pessoa.
                    // WebView2 requer deferral e despacho fora do callback antes de UI modal.
                    var deferral = e.GetDeferral();
                    try
                    {
                        BeginInvoke(() =>
                        {
                            try
                            {
                                if (IsDisposed || !PortalConsulta.EnderecoOficial(e.Uri)) return;
                                var confirmacao = e.Kind == CoreWebView2ScriptDialogKind.Confirm;
                                var resposta = MessageBox.Show(this, e.Message, "Portal da SEFAZ",
                                    confirmacao ? MessageBoxButtons.OKCancel : MessageBoxButtons.OK,
                                    MessageBoxIcon.Information, confirmacao ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
                                if (confirmacao && resposta == DialogResult.OK) e.Accept();
                            }
                            finally { deferral.Complete(); }
                        });
                    }
                    catch (InvalidOperationException) { deferral.Complete(); }
                }
            }
        };
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (PortalConsulta.EnderecoOficial(e.Uri)) Ir(e.Uri);
        };
        core.ClientCertificateRequested += (_, e) =>
        {
            if (!PortalConsulta.HostOficial(e.Host)) { e.Handled = true; return; }
            // Escolhe sozinho o certificado configurado no programa, só para o portal.
            var c = e.MutuallyTrustedCertificates.FirstOrDefault(x =>
            {
                try { return string.Equals(x.ToX509Certificate2().Thumbprint, _thumbprint, StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            });
            if (c is not null) { e.SelectedCertificate = c; e.Handled = true; }
        };
        core.DownloadStarting += (_, e) =>
        {
            if (PortalConsulta.EnderecoOficial(core.Source))
            {
                _iniciouDownload = true;
                CapturarDownload(e);
            }
            else { e.Cancel = true; e.Handled = true; }
        };
        core.NavigationCompleted += async (_, e) =>
        {
            if (!e.IsSuccess) { Status($"O portal não abriu ({e.WebErrorStatus}). Tente \"Início NF-e\".", Tema.Erro); return; }
            if (!PortalConsulta.EnderecoOficial(core.Source)) return;
            if (_chave is null) { Status("Digite a chave, resolva o captcha e clique em Continuar. Depois, \"Download do documento\".", Tema.TextoSuave); return; }
            // Preenche a chave quando a página tiver o campo (o captcha continua com você).
            var js = "(function(k){var c=document.querySelector(\"input[id*='txtChaveAcesso'],input[name*='txtChaveAcesso']\");if(!c)return false;if(!c.value){c.value=k;c.dispatchEvent(new Event('input',{bubbles:true}));c.dispatchEvent(new Event('change',{bubbles:true}));}return c.value===k;})(" + System.Text.Json.JsonSerializer.Serialize(_chave) + ")";
            var pagina = core.Source;
            var id = e.NavigationId;
            string ok;
            try { ok = await core.ExecuteScriptAsync(js); }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                if (!IsDisposed && id == _navegacao) Status("Siga manualmente no Portal para baixar o XML.", Tema.Alerta);
                return;
            }
            if (IsDisposed || id != _navegacao || !string.Equals(core.Source, pagina, StringComparison.Ordinal)) return;
            Status(ok == "true"
                ? "Chave preenchida. Resolva o captcha e clique em Continuar. O app tenta baixar na página da nota."
                : "Resolva o captcha e siga no portal. Ao clicar em \"Download do documento\", o XML é salvo sozinho.", Tema.TextoSuave);
            if (ok != "true") await TentarDownload(core, pagina, id);
        };
        Ir(_chave is not null && Chaves.EhCTe(_chave) ? CTeInicio : NFeConsulta);
    }

    async Task TentarDownload(CoreWebView2 core, string pagina, ulong id)
    {
        if (_chave is not { } chave || !PortalConsulta.ChaveConfere(null, chave) || Chaves.EhCTe(chave) ||
            !PortalDownload.Origem(pagina) || string.IsNullOrWhiteSpace(_thumbprint)) return;
        bool Atual() => !IsDisposed && !web.IsDisposed && id == _navegacao &&
            string.Equals(core.Source, pagina, StringComparison.Ordinal);
        string Argumentos(bool clicar) => "(" + System.Text.Json.JsonSerializer.Serialize(pagina) + "," +
            System.Text.Json.JsonSerializer.Serialize(chave) + "," + (clicar ? "true" : "false") + ")";
        try
        {
            for (int i = 0; i < 10 && !_tentouDownload && !_iniciouDownload && Atual(); i++)
            {
                if (await core.ExecuteScriptAsync(ScriptDownload.Value + Argumentos(false)) == "true" &&
                    Atual() && !_tentouDownload && !_iniciouDownload)
                {
                    _tentouDownload = true;
                    _paginaDownload = pagina;
                    try { await core.ExecuteScriptAsync(ScriptDownload.Value + Argumentos(true)); }
                    finally { _paginaDownload = null; }
                    if (Atual() && !_iniciouDownload)
                        Status("Se o Portal não iniciar o download, use o botão manualmente.", Tema.TextoSuave);
                    return;
                }
                await Task.Delay(250);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            if (!IsDisposed && id == _navegacao && !_iniciouDownload)
                Status("Download automático indisponível. Use o botão do Portal.", Tema.Alerta);
        }
    }

    void CapturarDownload(CoreWebView2DownloadStartingEventArgs e)
    {
        var dir = Path.Combine(Path.GetTempPath(), "PradoNFe", "portal");
        Directory.CreateDirectory(dir);
        var nome = Path.GetFileName(e.ResultFilePath);
        var destino = Path.Combine(dir, $"{Guid.NewGuid():N}-{(string.IsNullOrWhiteSpace(nome) ? "download" : nome)}");
        e.ResultFilePath = destino;
        e.Handled = true; // sem a barra de downloads do Edge
        Status("Baixando do portal...", Tema.TextoSuave);
        var op = e.DownloadOperation;
        op.StateChanged += (_, _) =>
        {
            if (op.State == CoreWebView2DownloadState.Interrupted) { Status($"Download interrompido ({op.InterruptReason}).", Tema.Erro); return; }
            if (op.State != CoreWebView2DownloadState.Completed) return;
            BeginInvoke(() => Guardar(destino));
        };
    }

    void Guardar(string arquivo)
    {
        try
        {
            if (new FileInfo(arquivo).Length > CopiaPortal.LimiteBytes)
                throw new InvalidDataException("Arquivo do Portal acima do limite.");
            var copia = CopiaPortal.Ler(File.ReadAllBytes(arquivo), _chave);
            var candidatas = copia.Candidatas(_empresas.Select(e => e.Cnpj));
            var empresa = candidatas.Count == 1 ? _empresas.First(e => e.Cnpj == candidatas[0]) : EscolherEmpresa(candidatas);
            if (empresa is null)
            {
                Status("Nenhuma filial confirmada. A cópia não foi importada.", Tema.Alerta);
                return;
            }

            Salvo = copia.Salvar(_arm, empresa.Cnpj);
            _arm.Log($"Portal: {copia.Info.Chave} guardada para conferência em {Salvo}");
            Status("Cópia de conferência salva. Não substitui o XML fiscal da SEFAZ.", Tema.Alerta);
        }
        catch (Exception ex) { Status($"Erro ao salvar o XML: {ex.Message}", Tema.Erro); }
        finally { try { File.Delete(arquivo); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    Empresa? EscolherEmpresa(IReadOnlyList<string> candidatas)
    {
        var permitidas = _empresas.Where(e => candidatas.Count == 0 || candidatas.Contains(e.Cnpj)).ToList();
        if (permitidas.Count == 0) return null;
        using var escolha = new Form
        {
            Text = "Escolher filial para conferência", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(470, 150), FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, Padding = new Padding(12), Font = Tema.Fonte
        };
        using var lista = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
        lista.Items.AddRange(permitidas.Select(e => (object)e.Rotulo).ToArray());
        using var aviso = new Label
        {
            Text = "O XML não identifica uma única filial. Escolha onde guardar a cópia.",
            Dock = DockStyle.Top, Height = 35
        };
        using var botoes = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft };
        using var cancelar = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        using var salvar = new Button { Text = "Guardar cópia", DialogResult = DialogResult.OK, Enabled = false, AutoSize = true };
        lista.SelectedIndexChanged += (_, _) => salvar.Enabled = lista.SelectedIndex >= 0;
        botoes.Controls.AddRange(new Control[] { cancelar, salvar });
        escolha.Controls.AddRange(new Control[] { lista, aviso, botoes });
        escolha.CancelButton = cancelar;
        return escolha.ShowDialog(this) == DialogResult.OK && lista.SelectedIndex >= 0 ? permitidas[lista.SelectedIndex] : null;
    }

    void Status(string msg, Color cor)
    {
        if (IsDisposed) return;
        lbStatus.Text = msg;
        lbStatus.ForeColor = cor;
    }
}
