namespace PradoNFe.App;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var unico = new Mutex(true, "PradoNFe-instancia-unica", out var primeiro);
        if (!primeiro)
        {
            MessageBox.Show("O Prado NF-e já está aberto.", "Prado NF-e");
            return;
        }

        var a = Environment.GetCommandLineArgs();
        if (a.Length >= 4 && a[1] == "--danfe-teste")
        {
            // Usado no CI para garantir que o DANFE funciona dentro do .exe único.
            try
            {
                Documentos.GerarPdf(a[2], a[3], PradoNFe.Core.Verduras.Padrao(), previaInternaNfe: a.Length >= 5 && a[4] == "--previa-interna");
            }
            catch (Exception ex)
            {
                // DIAGNÓSTICO TEMPORÁRIO: despeja o erro no arquivo de destino para o CI imprimir no log.
                File.WriteAllText(a[3], ex.ToString() + new string('\n', 6000));
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => MessageBox.Show(e.Exception.Message, "Prado NF-e - erro");
        var args = Environment.GetCommandLineArgs();
        var demo = args.Length >= 4 && args[1] == "--demo" ? (args[2], args[3]) : ((string, string)?)null;
        Application.Run(new MainForm
        {
            Demo = demo,
            DemoEscuro = args.Length >= 5 && args[4] == "escuro",
            SaidaTesteResponsividade = demo is not null && args.Length >= 7 && args[5] == "--teste-responsividade"
                ? args[6] : null,
            SaidaTesteConsulta = demo is not null && args.Length >= 7 && args[5] == "--teste-consulta"
                ? args[6] : null,
        });
    }
}
