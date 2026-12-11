using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PradoNFe.Core;

namespace PradoNFe.App;

/// <summary>
/// Fallback pelo portal da SEFAZ, num navegador embutido (Edge/WebView2).
/// O certificado é escolhido automaticamente no repositório do Windows (a chave nunca sai de lá).
/// O captcha é resolvido pela pessoa. Quando o portal entrega o XML ("Download do documento"),
/// o arquivo é capturado e salvo na pasta de XMLs como os demais.
/// </summary>
public sealed class PortalForm : Form
{
    // Endereços públicos do portal. Se mudarem, os botões "Início" levam à página principal.
    const string NFeConsulta = "https://www.nfe.fazenda.gov.br/portal/consultaRecaptcha.aspx?tipoConsulta=completa&tipoConteudo=XbSeqxE8pl8=";
    const string NFeInicio = "https://www.nfe.fazenda.gov.br/portal/principal.aspx";
    const string CTeInicio = "https://www.cte.fazenda.gov.br/portal/principal.aspx";

    readonly string _thumbprint;
    readonly Armazenamento _arm;
    readonly List<Empresa> _empresas;
    readonly string? _chave;
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    readonly Label lbStatus = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = Tema.PapelFixo };

    /// <summary>XML completo salvo nesta janela (para a tela principal abrir o DANFE).</summary>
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

    void Ir(string url) { if (web.CoreWebView2 is not null) web.CoreWebView2.Navigate(url); }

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
        core.NavigationStarting += (_, e) => { if (!PortalConsulta.EnderecoOficial(e.Uri)) e.Cancel = true; };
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
            if (PortalConsulta.EnderecoOficial(core.Source)) CapturarDownload(e);
            else { e.Cancel = true; e.Handled = true; }
        };
        core.NavigationCompleted += async (_, e) =>
        {
            if (!e.IsSuccess) { Status($"O portal não abriu ({e.WebErrorStatus}). Tente \"Início NF-e\".", Tema.Erro); return; }
            if (!PortalConsulta.EnderecoOficial(core.Source)) return;
            if (_chave is null) { Status("Digite a chave, resolva o captcha e clique em Continuar. Depois, \"Download do documento\".", Tema.TextoSuave); return; }
            // Preenche a chave quando a página tiver o campo (o captcha continua com você).
            var js = "(function(k){var c=document.querySelector(\"input[id*='txtChaveAcesso'],input[name*='txtChaveAcesso']\");if(!c)return false;if(!c.value){c.value=k;c.dispatchEvent(new Event('input',{bubbles:true}));c.dispatchEvent(new Event('change',{bubbles:true}));}return c.value===k;})(" + System.Text.Json.JsonSerializer.Serialize(_chave) + ")";
            var ok = await core.ExecuteScriptAsync(js);
            Status(ok == "true"
                ? "Chave preenchida. Resolva o captcha, clique em Continuar e depois em \"Download do documento\"."
                : "Resolva o captcha e siga no portal. Ao clicar em \"Download do documento\", o XML é salvo sozinho.", Tema.TextoSuave);
        };
        core.Navigate(_chave is not null && Chaves.EhCTe(_chave) ? CTeInicio : NFeConsulta);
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
            var xml = File.ReadAllText(arquivo);
            InfoXml info;
            try { info = InfoXml.Ler(xml); }
            catch
            {
                Status("O portal não entregou um XML de nota. Nada foi importado.", Tema.Alerta);
                return;
            }
            if (info.Categoria != CategoriaDoc.Completo || info.Chave is null)
            {
                Status("O arquivo baixado não é o XML completo da nota.", Tema.Alerta);
                return;
            }
            if (!PortalConsulta.ChaveConfere(_chave, info.Chave))
            {
                Status("O XML baixado não corresponde à chave selecionada. Não foi importado.", Tema.Alerta);
                return;
            }
            // Guarda na pasta da empresa que aparece no XML (destinatário, transportador...), ou na primeira.
            var emp = _empresas.FirstOrDefault(x => xml.Contains($">{x.Cnpj}<", StringComparison.Ordinal)) ?? _empresas.FirstOrDefault();
            if (emp is null) { Status("Nenhuma empresa configurada.", Tema.Erro); return; }

            var r = _arm.Salvar(emp.Cnpj, info.Tipo, new DocDistribuido(0, "portal", xml));
            Salvo = r.Caminho;
            var assinado = xml.Contains("<Signature", StringComparison.Ordinal);
            _arm.Log($"Portal: {info.Chave} salvo em {r.Caminho}{(assinado ? "" : " (sem assinatura)")}");
            if (r.Novo && !assinado) File.AppendAllText(Documentos.ArquivoPortal(_arm.Raiz), info.Chave + Environment.NewLine);
            Status(!r.Novo ? "Essa nota já estava salva (mantive o XML original). Pode fechar para ver o DANFE."
                : assinado ? "XML salvo. Pode fechar esta janela para ver o DANFE."
                : "XML salvo, mas sem a assinatura digital (versão do portal). Serve para conferir; para escriturar, prefira o XML da SEFAZ.",
                assinado || !r.Novo ? Tema.Sucesso : Tema.Alerta);
        }
        catch (Exception ex) { Status($"Erro ao salvar o XML: {ex.Message}", Tema.Erro); }
        finally { try { File.Delete(arquivo); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    void Status(string msg, Color cor)
    {
        if (IsDisposed) return;
        lbStatus.Text = msg;
        lbStatus.ForeColor = cor;
    }
}
