using System.Globalization;
using PradoNFe.Core;

namespace PradoNFe.App;

sealed class ConferenciaInternaForm : Form
{
    static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    readonly DataGridView _itens;
    readonly Button _danfe = Tema.BotaoPrimario("Abrir DANFE completo");
    readonly TextBox _chave;

    internal ConferenciaInternaForm(ConferenciaInterna dados)
    {
        Text = "Prado NF-e | Conferência interna";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1000, 610);
        MinimumSize = new Size(770, 450);
        Font = Tema.Fonte;
        AutoScaleMode = AutoScaleMode.Dpi;
        var nota = dados.Nota;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), RowCount = 7, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        layout.Controls.Add(new Label { Text = $"Conferência da NF-e {nota.Numero ?? "—"}", Font = Tema.FonteEmpresa, AutoSize = true }, 0, 0);
        layout.Controls.Add(Tema.Suave("Uso interno. Esta tela não substitui o DANFE para salvar ou imprimir."), 0, 1);
        var resumo = new TableLayoutPanel
        {
            AutoSize = true, ColumnCount = 2, RowCount = 2, Dock = DockStyle.Top, Margin = new Padding(0, 12, 0, 8),
        };
        resumo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        resumo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        resumo.Controls.Add(Campo("Emitente", nota.Emitente), 0, 0);
        resumo.Controls.Add(Campo("Emissão", nota.Data?.ToString("dd/MM/yyyy HH:mm", PtBr)), 1, 0);
        resumo.Controls.Add(Campo("Destinatário", dados.Destinatario), 0, 1);
        resumo.Controls.Add(Campo("Total da nota", nota.Valor?.ToString("C2", PtBr)), 1, 1);
        layout.Controls.Add(resumo, 0, 2);
        layout.Controls.Add(Tema.Titulo("Chave de acesso"), 0, 3);
        _chave = new TextBox { ReadOnly = true, TabStop = true, Dock = DockStyle.Top, Text = nota.Chave ?? "", Margin = new Padding(0, 0, 0, 12), AccessibleName = "Chave de acesso" };
        layout.Controls.Add(_chave, 0, 4);

        _itens = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, RowHeadersVisible = false, MultiSelect = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            AutoGenerateColumns = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, EnableHeadersVisualStyles = false,
            BorderStyle = BorderStyle.FixedSingle, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AccessibleName = "Itens da nota",
        };
        _itens.Columns.Add(Coluna("Código", 13));
        var descricao = Coluna("Produto", 36);
        descricao.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _itens.Columns.Add(descricao);
        _itens.Columns.Add(Coluna("Un.", 7));
        _itens.Columns.Add(Coluna("Quantidade", 13, true));
        _itens.Columns.Add(Coluna("Unitário (R$)", 15, true));
        _itens.Columns.Add(Coluna("Total (R$)", 15, true));
        foreach (var x in dados.Itens)
            _itens.Rows.Add(
                x.CodigoInterno is null ? x.Codigo : $"{x.Codigo}  [{x.CodigoInterno}]",
                x.Descricao, x.Unidade, x.Quantidade?.ToString("0.####", PtBr),
                x.ValorUnitario?.ToString("0.00########", PtBr), x.ValorTotal?.ToString("N2", PtBr));
        layout.Controls.Add(_itens, 0, 5);

        var acoes = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 12, 0, 0) };
        var fechar = Tema.BotaoSecundario("Fechar");
        _danfe.DialogResult = DialogResult.Yes;
        fechar.DialogResult = DialogResult.Cancel;
        acoes.Controls.AddRange(new Control[] { _danfe, fechar });
        layout.Controls.Add(acoes, 0, 6);
        CancelButton = fechar;
        Tema.Aplicar(this);
    }

    internal bool ConferirEAcionarDanfe(string chave, string screenshot)
    {
        var ok = Visible && _chave.Text == chave && _itens.Rows.Count == 1
            && _itens.Rows[0].Cells[1].Value as string == "ARROZ TIPO 1 5KG" && _danfe.Visible;
        if (!ok) { Close(); return false; }
        try
        {
            using var bmp = new Bitmap(Width, Height);
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(Location, Point.Empty, Size);
            bmp.Save(screenshot, System.Drawing.Imaging.ImageFormat.Png);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or ArgumentException)
        {
            // O teste de fluxo continua se o runner não expuser captura de desktop.
        }
        _danfe.PerformClick();
        return true;
    }

    static Control Campo(string titulo, string? valor)
    {
        var painel = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Top, Margin = new Padding(0, 0, 10, 8) };
        painel.Controls.Add(Tema.Suave(titulo));
        painel.Controls.Add(new Label { AutoSize = true, Text = valor ?? "—", Font = Tema.Fonte, UseMnemonic = false });
        return painel;
    }

    static DataGridViewTextBoxColumn Coluna(string titulo, int peso, bool direita = false)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = titulo, FillWeight = peso, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (direita) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        return c;
    }
}
