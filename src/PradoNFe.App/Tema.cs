namespace PradoNFe.App;

/// <summary>Cores, fontes e botões padronizados para um visual limpo.</summary>
static class Tema
{
    public static readonly Color Fundo = Color.White;
    public static readonly Color FundoBarra = Color.FromArgb(246, 247, 249);
    public static readonly Color Primaria = Color.FromArgb(0, 102, 204);
    public static readonly Color PrimariaHover = Color.FromArgb(0, 86, 173);
    public static readonly Color Borda = Color.FromArgb(222, 226, 230);
    public static readonly Color Texto = Color.FromArgb(33, 37, 41);
    public static readonly Color TextoSuave = Color.FromArgb(108, 117, 125);
    public static readonly Color Erro = Color.FromArgb(200, 35, 51);
    public static readonly Color Sucesso = Color.FromArgb(25, 135, 84);
    public static readonly Color Alerta = Color.FromArgb(176, 112, 0);
    public static readonly Color LinhaAlternada = Color.FromArgb(250, 251, 252);
    public static readonly Color Selecao = Color.FromArgb(220, 235, 252);

    public static readonly Font Fonte = new("Segoe UI", 10F);
    public static readonly Font FonteTitulo = new("Segoe UI Semibold", 10F);
    public static readonly Font FonteGrande = new("Segoe UI", 13F);
    public static readonly Font FonteEmpresa = new("Segoe UI Semibold", 13F);

    public static Button BotaoPrimario(string texto)
    {
        var b = Base(texto);
        b.BackColor = Primaria;
        b.ForeColor = Color.White;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = PrimariaHover;
        b.Font = FonteTitulo;
        return b;
    }

    public static Button BotaoSecundario(string texto)
    {
        var b = Base(texto);
        b.BackColor = Color.White;
        b.ForeColor = Texto;
        b.FlatAppearance.BorderColor = Borda;
        b.FlatAppearance.MouseOverBackColor = FundoBarra;
        return b;
    }

    public static Button BotaoLink(string texto)
    {
        var b = Base(texto);
        b.BackColor = Color.Transparent;
        b.ForeColor = Primaria;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = FundoBarra;
        b.Padding = new Padding(0);
        b.Height = 28;
        return b;
    }

    static Button Base(string texto) => new()
    {
        Text = texto, AutoSize = true, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
        Padding = new Padding(12, 4, 12, 4), Height = 36, Font = Fonte, Margin = new Padding(0, 0, 8, 0),
        UseVisualStyleBackColor = false,
    };

    public static Label Titulo(string t) => new() { Text = t, AutoSize = true, Font = FonteTitulo, ForeColor = Texto, Margin = new Padding(0, 0, 0, 4) };
    public static Control Espaco() => new Panel { Height = 12, Width = 1 };
}

static class Formatar
{
    public static string Cnpj(string? c) =>
        c is { Length: 14 } ? $"{c[..2]}.{c[2..5]}.{c[5..8]}/{c[8..12]}-{c[12..]}" : c ?? "";
}
