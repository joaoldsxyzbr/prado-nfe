using PradoNFe.Core;

namespace PradoNFe.App;

internal static class PortalFilialSmoke
{
    public static int Executar(string relatorio)
    {
        var linhas = new List<string>();
        var filiais = new[]
        {
            new Empresa { Cnpj = "00000000000100", Apelido = "Filial sintética A", Uf = 42 },
            new Empresa { Cnpj = "00000000000200", Apelido = "Filial sintética B", Uf = 42 }
        };
        try
        {
            Legado(linhas);
            foreach (float escala in new[] { 1f, 1.25f, 1.5f })
            {
                using var form = new PortalFilialForm(filiais, true, escala);
                Exception? erro = null;
                form.Shown += (_, _) => form.BeginInvoke(() =>
                {
                    try
                    {
                        var caixas = new[] { (Control)form.Aviso, form.Lista, form.Guardar, form.Cancelar };
                        var areas = caixas.Select(c => form.RectangleToClient(c.RectangleToScreen(c.ClientRectangle))).ToArray();
                        linhas.Add($"Escala {escala:P0}: cliente={form.ClientRectangle}; " +
                            string.Join("; ", caixas.Select((c, i) => $"{c.GetType().Name}: {areas[i]} visível={c.Visible}")));
                        Conferir(caixas.All(c => c.Visible) && areas.All(form.ClientRectangle.Contains), "controles visíveis e internos");
                        for (var i = 0; i < areas.Length; i++)
                            for (var j = i + 1; j < areas.Length; j++)
                                Conferir(!areas[i].IntersectsWith(areas[j]), "controles não se sobrepõem");
                        Conferir(form.Aviso.Height >= form.Aviso.GetPreferredSize(form.Aviso.Size).Height, "texto inteiro");
                        Conferir(form.Lista.Focused && !form.Guardar.Enabled && form.Selecionada is null, "foco e nenhum destino pré-selecionado");
                        Conferir(form.AcceptButton == form.Guardar && form.CancelButton == form.Cancelar, "Enter e Esc ligados aos botões corretos");
                        form.Guardar.PerformClick();
                        Conferir(form.DialogResult != DialogResult.OK, "Guardar desabilitado");
                        form.Lista.SelectedIndex = 1;
                        Conferir(form.Guardar.Enabled && form.Selecionada == filiais[1], "seleção explícita habilita Guardar");
                        form.Guardar.PerformClick();
                    }
                    catch (Exception e) { erro = e; form.Close(); }
                });
                var resultado = form.ShowDialog();
                if (erro is not null) throw erro;
                Conferir(resultado == DialogResult.OK && form.Selecionada == filiais[1], "salvamento respeita a escolha");
                using var cancelar = new PortalFilialForm(filiais, false, escala);
                cancelar.Shown += (_, _) => cancelar.BeginInvoke(cancelar.Cancelar.PerformClick);
                Conferir(cancelar.ShowDialog() == DialogResult.Cancel && cancelar.Selecionada is null, "Cancelar não seleciona filial");
                linhas.Add($"Layout WinForms com escala sintética {escala:P0}: texto, combo, rodapé, foco, escolha e cancelamento OK.");
            }
            File.WriteAllLines(relatorio, linhas);
            return 0;
        }
        catch (Exception e)
        {
            linhas.Add(e.ToString());
            File.WriteAllLines(relatorio, linhas);
            return 1;
        }
    }

    static void Legado(List<string> linhas)
    {
        using var form = new Form { ClientSize = new Size(470, 150), FormBorderStyle = FormBorderStyle.FixedDialog,
            Padding = new Padding(12), Font = Tema.Fonte };
        var lista = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
        var aviso = new Label { Text = "O XML não identifica uma única filial. Escolha onde guardar a cópia.",
            Dock = DockStyle.Top, Height = 35 };
        var botoes = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft };
        var cancelar = new Button { Text = "Cancelar", AutoSize = true };
        var guardar = new Button { Text = "Guardar cópia", AutoSize = true };
        botoes.Controls.AddRange(new Control[] { cancelar, guardar });
        form.Controls.AddRange(new Control[] { lista, aviso, botoes });
        form.Shown += (_, _) => form.BeginInvoke(() =>
        {
            linhas.Add($"Layout legado: cliente={form.ClientRectangle}, rótulo={aviso.Bounds}, combo={lista.Bounds}, rodapé={botoes.Bounds}, altura preferida do rótulo={aviso.GetPreferredSize(aviso.Size).Height}.");
            linhas.Add($"Layout legado: rodapé invade rótulo={botoes.Bounds.IntersectsWith(aviso.Bounds)}; rodapé invade combo={botoes.Bounds.IntersectsWith(lista.Bounds)}.");
            form.Close();
        });
        form.ShowDialog();
    }

    static void Conferir(bool ok, string descricao)
    {
        if (!ok) throw new InvalidOperationException(descricao);
    }
}
