using PradoNFe.Core;

namespace PradoNFe.App;

internal sealed class PortalFilialForm : Form
{
    internal readonly Label Aviso;
    internal readonly ComboBox Lista = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "Filial para conferência", TabIndex = 0 };
    internal readonly Button Cancelar = new() { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true, TabIndex = 1 };
    internal readonly Button Guardar = new() { Text = "Guardar cópia", DialogResult = DialogResult.OK, Enabled = false, AutoSize = true, TabIndex = 0 };
    internal Empresa? Selecionada => Lista.SelectedItem is Empresa empresa ? empresa : null;

    internal PortalFilialForm(IReadOnlyList<Empresa> filiais, bool multiplas, float escalaTeste = 1f)
    {
        int U(int valor) => (int)Math.Ceiling(valor * escalaTeste);
        Text = "Escolher filial para conferência";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Font;
        Font = escalaTeste == 1f ? Tema.Fonte : new Font(Tema.Fonte.FontFamily, Tema.Fonte.Size * escalaTeste);
        var corpo = new TableLayoutPanel
        {
            ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill,
            Padding = new Padding(U(16)), TabIndex = 0
        };
        corpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 3; i++) corpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Aviso = new Label
        {
            AutoSize = true, Dock = DockStyle.Fill, MaximumSize = new Size(U(430), 0),
            Margin = new Padding(0, 0, 0, U(12)),
            Text = multiplas
                ? "Mais de uma filial configurada aparece no XML. Selecione a filial para guardar a cópia de conferência."
                : "O XML não identifica uma filial configurada. Selecione onde guardar a cópia de conferência ou cancele."
        };
        Lista.DisplayMember = nameof(Empresa.Rotulo);
        Lista.Items.AddRange(filiais.Cast<object>().ToArray());
        Lista.SelectedIndex = -1;
        Lista.Margin = new Padding(0, 0, 0, U(16));
        var rodape = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
            FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = Padding.Empty,
            TabIndex = 1
        };
        Guardar.Padding = Cancelar.Padding = new Padding(U(8), U(4), U(8), U(4));
        rodape.Controls.Add(Cancelar);
        rodape.Controls.Add(Guardar);
        corpo.Controls.Add(Aviso, 0, 0);
        corpo.Controls.Add(Lista, 0, 1);
        corpo.Controls.Add(rodape, 0, 2);
        // Primeiro determine a área útil pela fonte, quebra de linha e tamanho real dos controles.
        // Não deixe o Form deduzir a altura de controles ancorados, que podem medir zero no primeiro layout.
        var texto = TextRenderer.MeasureText(Aviso.Text, Font, new Size(U(430), int.MaxValue), TextFormatFlags.WordBreak);
        var altura = texto.Height + Aviso.Margin.Vertical + Lista.PreferredHeight + Lista.Margin.Vertical
            + rodape.GetPreferredSize(new Size(U(430), 0)).Height + corpo.Padding.Vertical;
        ClientSize = new Size(U(480), Math.Max(U(180), altura + U(8)));
        Controls.Add(corpo);
        AcceptButton = Guardar;
        CancelButton = Cancelar;
        Lista.SelectedIndexChanged += (_, _) => Guardar.Enabled = Selecionada is not null;
        FormClosing += (_, e) =>
        {
            if (DialogResult == DialogResult.OK && Selecionada is null)
            {
                e.Cancel = true;
                DialogResult = DialogResult.None;
            }
        };
        Shown += (_, _) => Lista.Focus();
    }
}
