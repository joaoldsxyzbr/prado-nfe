using System.Runtime.InteropServices;

namespace PradoNFe.App;

/// <summary>
/// Cores, fontes e botões padronizados, com modo claro e escuro.
/// Cada controle recebe um "papel" (Tag) e <see cref="Aplicar"/> pinta tudo de acordo com o modo atual.
/// </summary>
static class Tema
{
    public static bool Escuro { get; private set; }

    sealed record Paleta(Color Fundo, Color FundoBarra, Color Campo, Color Primaria, Color PrimariaHover, Color Borda,
        Color Texto, Color TextoSuave, Color Erro, Color Sucesso, Color Alerta, Color LinhaAlternada, Color Selecao);

    static readonly Paleta Claro = new(
        Fundo: Color.White, FundoBarra: Color.FromArgb(246, 247, 249), Campo: Color.White,
        Primaria: Color.FromArgb(0, 102, 204), PrimariaHover: Color.FromArgb(0, 86, 173), Borda: Color.FromArgb(222, 226, 230),
        Texto: Color.FromArgb(33, 37, 41), TextoSuave: Color.FromArgb(108, 117, 125),
        Erro: Color.FromArgb(200, 35, 51), Sucesso: Color.FromArgb(25, 135, 84), Alerta: Color.FromArgb(176, 112, 0),
        LinhaAlternada: Color.FromArgb(250, 251, 252), Selecao: Color.FromArgb(220, 235, 252));

    static readonly Paleta Noite = new(
        Fundo: Color.FromArgb(30, 31, 34), FundoBarra: Color.FromArgb(39, 40, 44), Campo: Color.FromArgb(45, 47, 51),
        Primaria: Color.FromArgb(56, 132, 255), PrimariaHover: Color.FromArgb(86, 152, 255), Borda: Color.FromArgb(62, 64, 70),
        Texto: Color.FromArgb(230, 232, 235), TextoSuave: Color.FromArgb(155, 160, 168),
        Erro: Color.FromArgb(255, 107, 107), Sucesso: Color.FromArgb(82, 196, 130), Alerta: Color.FromArgb(240, 180, 70),
        LinhaAlternada: Color.FromArgb(34, 35, 38), Selecao: Color.FromArgb(40, 70, 110));

    static Paleta P => Escuro ? Noite : Claro;

    public static Color Fundo => P.Fundo;
    public static Color FundoBarra => P.FundoBarra;
    public static Color Campo => P.Campo;
    public static Color Primaria => P.Primaria;
    public static Color Borda => P.Borda;
    public static Color Texto => P.Texto;
    public static Color TextoSuave => P.TextoSuave;
    public static Color Erro => P.Erro;
    public static Color Sucesso => P.Sucesso;
    public static Color Alerta => P.Alerta;
    public static Color LinhaAlternada => P.LinhaAlternada;
    public static Color Selecao => P.Selecao;

    public static readonly Font Fonte = new("Segoe UI", 10F);
    public static readonly Font FonteTitulo = new("Segoe UI Semibold", 10F);
    public static readonly Font FonteGrande = new("Segoe UI", 13F);
    public static readonly Font FonteEmpresa = new("Segoe UI Semibold", 13F);

    // Papéis (Tag) usados por Aplicar
    public const string PapelPrimario = "primario", PapelSecundario = "secundario", PapelLink = "link",
        PapelBarra = "barra", PapelSuave = "suave", PapelFixo = "fixo",
        PapelSegOn = "seg-on", PapelSegOff = "seg-off";

    public static void DefinirEscuro(bool escuro) => Escuro = escuro;

    public static Button BotaoPrimario(string texto) => Base(texto, PapelPrimario, FonteTitulo);
    public static Button BotaoSecundario(string texto) => Base(texto, PapelSecundario, Fonte);
    public static Button BotaoLink(string texto)
    {
        var b = Base(texto, PapelLink, Fonte);
        b.Padding = new Padding(0);
        b.Height = 28;
        return b;
    }

    static Button Base(string texto, string papel, Font fonte)
    {
        var b = new Button
        {
            Text = texto, AutoSize = true, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Tag = papel,
            Padding = new Padding(12, 4, 12, 4), Height = 36, Font = fonte, Margin = new Padding(0, 0, 8, 0),
            UseVisualStyleBackColor = false,
        };
        PintarBotao(b);
        return b;
    }

    public static Label Titulo(string t) => new() { Text = t, AutoSize = true, Font = FonteTitulo, Margin = new Padding(0, 0, 0, 4) };
    public static Label Suave(string t = "") => new() { Text = t, AutoSize = true, Tag = PapelSuave };
    public static Control Espaco() => new Panel { Height = 12, Width = 1 };

    /// <summary>Aparência comum das grades: cabeçalho, linhas alternadas, altura das linhas e bordas.</summary>
    public static void EstiloGrid(DataGridView g)
    {
        g.ReadOnly = true;
        g.AllowUserToAddRows = g.AllowUserToDeleteRows = g.AllowUserToResizeRows = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.RowHeadersVisible = false;
        g.BorderStyle = BorderStyle.None;
        g.BackgroundColor = Fundo;
        g.GridColor = Borda;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersHeight = 36;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Fundo, ForeColor = TextoSuave, Font = FonteTitulo,
            SelectionBackColor = Fundo, Padding = new Padding(6, 0, 6, 0),
        };
        g.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Fundo, ForeColor = Texto, SelectionBackColor = Selecao,
            SelectionForeColor = Texto, Padding = new Padding(6, 0, 6, 0),
        };
        g.AlternatingRowsDefaultCellStyle.BackColor = LinhaAlternada;
        g.RowTemplate.Height = 34;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
    }

    /// <summary>Pinta a janela e todos os controles com a paleta atual (chamar ao abrir e ao trocar de modo).</summary>
    public static void Aplicar(Form f)
    {
        f.BackColor = Fundo;
        f.ForeColor = Texto;
        BarraDeTituloEscura(f);
        Pintar(f);
    }

    static void Pintar(Control c)
    {
        foreach (Control x in c.Controls)
        {
            var papel = x.Tag as string;
            switch (x)
            {
                case Button b: PintarBotao(b); break;
                case DataGridView g: PintarGrid(g); RolagemEscura(g); break;
                case TextBox t:
                    t.BackColor = t.ReadOnly && t.Multiline ? FundoBarra : Campo;
                    t.ForeColor = Texto;
                    if (t.Multiline) RolagemEscura(t);
                    break;
                case ListBox lb:
                    lb.BackColor = Campo; lb.ForeColor = Texto; lb.BorderStyle = BorderStyle.FixedSingle;
                    RolagemEscura(lb);
                    break;
                case ComboBox cb:
                    cb.FlatStyle = FlatStyle.Flat;
                    cb.BackColor = Campo;
                    cb.ForeColor = Texto;
                    break;
                case CheckBox ck:
                    ck.ForeColor = Texto;
                    ck.BackColor = Color.Transparent;
                    break;
                case Label l:
                    if (papel == PapelFixo) break;          // cor definida pelo estado (erro/sucesso)
                    l.ForeColor = papel == PapelSuave ? TextoSuave : Texto;
                    break;
                default:
                    x.BackColor = papel == PapelBarra ? FundoBarra : Fundo;
                    x.ForeColor = Texto;
                    break;
            }
            if (x is not DataGridView) Pintar(x);
        }
    }

    static void PintarBotao(Button b)
    {
        switch (b.Tag as string)
        {
            case PapelPrimario:
                b.BackColor = Primaria; b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = P.PrimariaHover;
                break;
            case PapelSegOn:
                b.BackColor = Selecao; b.ForeColor = Escuro ? Color.White : Primaria;
                b.FlatAppearance.BorderSize = 1; b.FlatAppearance.BorderColor = Primaria; b.FlatAppearance.MouseOverBackColor = Selecao;
                break;
            case PapelSegOff:
                b.BackColor = Campo; b.ForeColor = TextoSuave;
                b.FlatAppearance.BorderSize = 1; b.FlatAppearance.BorderColor = Borda; b.FlatAppearance.MouseOverBackColor = FundoBarra;
                break;
            case PapelLink:
                b.BackColor = Fundo; b.ForeColor = Primaria;
                b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = FundoBarra;
                break;
            default:
                b.BackColor = Campo; b.ForeColor = Texto;
                b.FlatAppearance.BorderSize = 1; b.FlatAppearance.BorderColor = Borda; b.FlatAppearance.MouseOverBackColor = FundoBarra;
                break;
        }
    }

    public static void PintarGrid(DataGridView g)
    {
        g.BackgroundColor = Fundo;
        g.GridColor = Borda;
        g.ColumnHeadersDefaultCellStyle.BackColor = Fundo;
        g.ColumnHeadersDefaultCellStyle.ForeColor = TextoSuave;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Fundo;
        g.DefaultCellStyle.BackColor = Fundo;
        g.DefaultCellStyle.ForeColor = Texto;
        g.DefaultCellStyle.SelectionBackColor = Selecao;
        g.DefaultCellStyle.SelectionForeColor = Texto;
        // RowsDefaultCellStyle tem prioridade sobre DefaultCellStyle: define tudo nele também.
        g.RowsDefaultCellStyle.BackColor = Fundo;
        g.RowsDefaultCellStyle.ForeColor = Texto;
        g.RowsDefaultCellStyle.SelectionBackColor = Selecao;
        g.RowsDefaultCellStyle.SelectionForeColor = Texto;
        g.AlternatingRowsDefaultCellStyle.BackColor = LinhaAlternada;
        g.AlternatingRowsDefaultCellStyle.ForeColor = Texto;
        g.AlternatingRowsDefaultCellStyle.SelectionBackColor = Selecao;
        g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Texto;
        g.BackColor = Fundo;
        g.ForeColor = Texto;
        g.Invalidate();
    }

    /// <summary>
    /// Grupo de botões exclusivos (ex.: Todas | NF-e | CT-e). Mais rápido de usar que uma lista suspensa.
    /// </summary>
    public static FlowLayoutPanel Segmentos(string[] opcoes, Action<int> mudou, out Func<int> selecionado)
    {
        var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        var atual = 0;
        var botoes = opcoes.Select((o, i) =>
        {
            var b = Base(o, i == 0 ? PapelSegOn : PapelSegOff, Fonte);
            b.Margin = new Padding(0, 0, -1, 0);
            b.Padding = new Padding(10, 2, 10, 2);
            b.Height = 32;
            return b;
        }).ToArray();
        for (var i = 0; i < botoes.Length; i++)
        {
            var idx = i;
            botoes[i].Click += (_, _) =>
            {
                if (atual == idx) return;
                atual = idx;
                for (var j = 0; j < botoes.Length; j++) { botoes[j].Tag = j == idx ? PapelSegOn : PapelSegOff; PintarBotao(botoes[j]); }
                mudou(idx);
            };
        }
        f.Controls.AddRange(botoes);
        selecionado = () => atual;
        return f;
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string? app, string? idList);

    /// <summary>Barras de rolagem escuras (tema do Explorer do Windows 10/11).</summary>
    public static void RolagemEscura(Control c)
    {
        if (!c.IsHandleCreated) { c.HandleCreated += (_, _) => RolagemEscura(c); return; }
        try { SetWindowTheme(c.Handle, Escuro ? "DarkMode_Explorer" : "Explorer", null); }
        catch { /* Windows antigo: mantém o padrão */ }
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Barra de título escura no Windows 10 (20H1+) e 11. Em versões antigas, só ignora.</summary>
    static void BarraDeTituloEscura(Form f)
    {
        if (!f.IsHandleCreated) { f.HandleCreated += (_, _) => BarraDeTituloEscura(f); return; }
        try
        {
            var v = Escuro ? 1 : 0;
            if (DwmSetWindowAttribute(f.Handle, 20, ref v, sizeof(int)) != 0)
                DwmSetWindowAttribute(f.Handle, 19, ref v, sizeof(int));
        }
        catch { /* sem DWM: mantém a barra padrão */ }
    }
}

static class Formatar
{
    public static string Cnpj(string? c) =>
        c is { Length: 14 } ? $"{c[..2]}.{c[2..5]}.{c[5..8]}/{c[8..12]}-{c[12..]}" : c ?? "";
}
