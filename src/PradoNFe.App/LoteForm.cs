using System.Diagnostics;
using PradoNFe.Core;

namespace PradoNFe.App;

/// <summary>
/// Consulta em lote: cola várias chaves, baixa uma a uma num ritmo seguro e gera os PDFs de uma vez.
/// </summary>
public sealed class LoteForm : Form
{
    readonly Sincronizador _s;
    readonly Armazenamento _arm;
    readonly List<Empresa> _empresas;
    readonly Verduras? _verduras;
    readonly CotaChave _cota;
    readonly bool _cienciaAutomatica;
    readonly List<ItemLote> _itens = new();
    CancellationTokenSource? _cts;
    bool _gerandoPdfs;

    readonly TextBox txChaves = new()
    {
        Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 10F),
        PlaceholderText = "Cole as chaves aqui: uma por linha, separadas por vírgula ou copiadas de uma planilha.",
    };
    readonly Label lbContagem = new() { AutoSize = true, Tag = Tema.PapelFixo, Margin = new Padding(0, 6, 0, 0) };
    readonly Button btBaixar = Tema.BotaoPrimario("Baixar");
    readonly Button btParar = Tema.BotaoSecundario("Parar");
    readonly Button btPdfs = Tema.BotaoSecundario("Gerar PDFs das baixadas");
    readonly Button btCopiarFalhas = Tema.BotaoLink("Copiar chaves que faltaram");
    readonly Button btFechar = Tema.BotaoSecundario("Fechar");
    readonly DataGridView grid = new();
    readonly Label lbResumo = new() { AutoSize = true, Tag = Tema.PapelFixo, Margin = new Padding(8, 9, 0, 0) };

    public LoteForm(Sincronizador s, Armazenamento arm, List<Empresa> empresas, Verduras? verduras, string? inicial, bool cienciaAutomatica)
    {
        _s = s; _arm = arm; _empresas = empresas; _verduras = verduras;
        _cienciaAutomatica = cienciaAutomatica;
        _cota = new CotaChave(arm.PastaInterna);
        Text = "Baixar várias notas pela chave";
        Font = Tema.Fonte;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1000, 640);
        MinimumSize = new Size(760, 480);
        Padding = new Padding(16);

        var topo = new TableLayoutPanel { Dock = DockStyle.Top, Height = 190, ColumnCount = 1, RowCount = 3 };
        topo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        topo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        topo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        topo.Controls.Add(Tema.Titulo("Chaves de acesso"), 0, 0);
        topo.Controls.Add(txChaves, 0, 1);
        var linha = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 8) };
        linha.Controls.AddRange(new Control[] { btBaixar, btParar, lbContagem });
        topo.Controls.Add(linha, 0, 2);

        ConfigurarGrid();
        var rodape = new Panel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(0, 8, 0, 0) };
        var fr = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false };
        fr.Controls.AddRange(new Control[] { btPdfs, btCopiarFalhas, lbResumo });
        btFechar.Dock = DockStyle.Right;
        rodape.Controls.Add(fr);
        rodape.Controls.Add(btFechar);

        Controls.Add(grid);
        Controls.Add(rodape);
        Controls.Add(topo);

        btParar.Enabled = false;
        btPdfs.Enabled = false;
        txChaves.TextChanged += (_, _) => Contar();
        btBaixar.Click += async (_, _) => await Baixar();
        btParar.Click += (_, _) => { _cts?.Cancel(); btParar.Enabled = false; lbResumo.Text = "Parando depois da nota atual..."; };
        btPdfs.Click += async (_, _) => await GerarPdfs();
        btCopiarFalhas.Click += (_, _) =>
        {
            var falta = _itens.Where(i => i.Estado is not (EstadoItemLote.Baixado or EstadoItemLote.JaTinha)).Select(i => i.Chave).ToList();
            if (falta.Count == 0) return;
            Clipboard.SetText(string.Join(Environment.NewLine, falta));
            lbResumo.Text = $"{falta.Count} chave(s) copiada(s).";
        };
        btFechar.Click += (_, _) => Close();
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _itens.Count && _itens[e.RowIndex].Caminho is { } c)
                await DurantePdfs(async () =>
                {
                    lbResumo.Text = "Gerando PDF...";
                    var pdf = await Documentos.GerarPdfAsync(c, null, _verduras);
                    if (!IsDisposed && !Disposing)
                    {
                        Process.Start(new ProcessStartInfo(pdf) { UseShellExecute = true });
                        lbResumo.Text = "PDF aberto no leitor padrão.";
                    }
                });
        };
        FormClosing += (_, e) =>
        {
            if (_cts is { IsCancellationRequested: false } && btParar.Enabled)
            {
                if (MessageBox.Show(this, "O lote ainda está rodando. Parar e fechar?", Text, MessageBoxButtons.YesNo) == DialogResult.No) { e.Cancel = true; return; }
                _cts.Cancel();
            }
        };

        Tema.Aplicar(this);
        if (inicial is not null) txChaves.Text = inicial + Environment.NewLine;
        Contar();
    }

    void ConfigurarGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.RowHeadersVisible = false;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeight = 32;
        grid.ColumnHeadersDefaultCellStyle.Font = Tema.FonteTitulo;
        grid.RowTemplate.Height = 30;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.VirtualMode = true;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chave", FillWeight = 42, DefaultCellStyle = { Font = new Font("Consolas", 9.5F) } });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Empresa", FillWeight = 12 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Situação", FillWeight = 46 });
        grid.CellValueNeeded += (_, e) =>
        {
            if (e.RowIndex >= _itens.Count) return;
            var it = _itens[e.RowIndex];
            e.Value = e.ColumnIndex switch
            {
                0 => it.Chave,
                1 => _empresas.FirstOrDefault(x => x.Cnpj == it.Cnpj)?.Curto ?? "",
                _ => it.Mensagem,
            };
        };
        grid.CellFormatting += (_, e) =>
        {
            if (e.ColumnIndex != 2 || e.RowIndex >= _itens.Count) return;
            e.CellStyle!.ForeColor = _itens[e.RowIndex].Estado switch
            {
                EstadoItemLote.Baixado or EstadoItemLote.JaTinha => Tema.Sucesso,
                EstadoItemLote.Erro => Tema.Erro,
                EstadoItemLote.Aguardando => Tema.TextoSuave,
                _ => Tema.Alerta,
            };
        };
    }

    void Contar()
    {
        var chaves = Chaves.Extrair(txChaves.Text);
        var cte = chaves.Count(Chaves.EhCTe);
        var vagas = _empresas.Sum(e => _cota.Restantes(e.Cnpj));
        lbContagem.Text = chaves.Count == 0
            ? $"Nenhuma chave válida ainda.  ·  Vagas na SEFAZ nesta hora: {vagas}"
            : $"{chaves.Count} chave(s) válida(s){(cte > 0 ? $" ({cte} de CT-e, que a SEFAZ não libera pela chave)" : "")}  ·  vagas na SEFAZ nesta hora: {vagas}";
        lbContagem.ForeColor = chaves.Count > vagas ? Tema.Alerta : Tema.TextoSuave;
        btBaixar.Enabled = chaves.Count > 0 && !txChaves.ReadOnly && !_gerandoPdfs;
    }

    async Task Baixar()
    {
        if (_gerandoPdfs || txChaves.ReadOnly) return;
        var chaves = Chaves.Extrair(txChaves.Text);
        if (chaves.Count == 0) return;
        _itens.Clear();
        _itens.AddRange(chaves.Select(c => new ItemLote { Chave = c }));
        grid.RowCount = 0;
        grid.RowCount = _itens.Count;

        _cts = new CancellationTokenSource();
        btBaixar.Enabled = false; btParar.Enabled = true; btPdfs.Enabled = false; txChaves.ReadOnly = true;
        UseWaitCursor = true;
        var lote = new LoteChaves(_s, _arm, _empresas.Select(e => (e.Cnpj, e.Uf)).ToList(), cota: _cota, cienciaAutomatica: _cienciaAutomatica);
        var ui = SynchronizationContext.Current;
        try
        {
            await Task.Run(() => lote.Executar(_itens, it => ui?.Post(_ => Atualizar(it), null), _cts.Token));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { MessageBox.Show(this, $"Erro no lote: {ex.GetBaseException().Message}", Text); }
        finally
        {
            UseWaitCursor = false;
            btParar.Enabled = false; txChaves.ReadOnly = false;
            foreach (var it in _itens.Where(i => i.Estado == EstadoItemLote.Aguardando)) it.Mensagem = "Não consultada (parado)";
            grid.Invalidate();
            Resumo();
            Contar();
        }
    }

    void Atualizar(ItemLote it)
    {
        var i = _itens.IndexOf(it);
        if (i < 0 || IsDisposed) return;
        grid.InvalidateRow(i);
        if (grid.RowCount > i) grid.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 5);
        Resumo();
    }

    void Resumo()
    {
        int ok = _itens.Count(i => i.Estado is EstadoItemLote.Baixado or EstadoItemLote.JaTinha);
        int pend = _itens.Count(i => i.Estado == EstadoItemLote.CienciaRegistrada);
        int erro = _itens.Count(i => i.Estado is EstadoItemLote.Erro or EstadoItemLote.Interrompido);
        lbResumo.Text = $"{ok} de {_itens.Count} com XML" + (pend > 0 ? $"  ·  {pend} aguardando a SEFAZ" : "") + (erro > 0 ? $"  ·  {erro} com problema" : "");
        lbResumo.ForeColor = erro > 0 ? Tema.Alerta : Tema.Sucesso;
        btPdfs.Enabled = ok > 0 && !txChaves.ReadOnly && !_gerandoPdfs;
    }

    Task GerarPdfs() => DurantePdfs(async () =>
    {
        var prontos = _itens.Where(i => i.Caminho is not null && i.Estado is EstadoItemLote.Baixado or EstadoItemLote.JaTinha).ToArray();
        if (prontos.Length == 0) return;
        using var dlg = new FolderBrowserDialog { Description = "Onde salvar os PDFs", UseDescriptionForTitle = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var pasta = dlg.SelectedPath;
        int ok = 0, erros = 0;
        for (var i = 0; i < prontos.Length; i++)
        {
            if (IsDisposed || Disposing) return;
            var it = prontos[i];
            lbResumo.Text = $"Gerando PDF {i + 1}/{prontos.Length}...";
            try
            {
                await Documentos.GerarPdfAsync(it.Caminho!, Path.Combine(pasta, it.Chave + ".pdf"), _verduras);
                ok++;
            }
            catch (Exception ex)
            {
                it.Mensagem += $" (PDF: {ex.Message})";
                erros++;
            }
        }
        if (IsDisposed || Disposing) return;
        grid.Invalidate();
        lbResumo.Text = erros == 0 ? $"{ok} PDF(s) salvos." : $"{ok} PDF(s) salvos, {erros} com erro.";
        if (ok > 0) Process.Start("explorer.exe", $"\"{pasta}\"");
    });

    async Task DurantePdfs(Func<Task> operacao)
    {
        if (_gerandoPdfs || txChaves.ReadOnly) return;
        _gerandoPdfs = true;
        btBaixar.Enabled = btPdfs.Enabled = false;
        try { await operacao(); }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) lbResumo.Text = $"Não consegui gerar ou abrir o PDF: {ex.Message}";
        }
        finally
        {
            _gerandoPdfs = false;
            if (!IsDisposed && !Disposing)
            {
                btPdfs.Enabled = _itens.Any(i => i.Caminho is not null && i.Estado is EstadoItemLote.Baixado or EstadoItemLote.JaTinha);
                Contar();
            }
        }
    }
}
