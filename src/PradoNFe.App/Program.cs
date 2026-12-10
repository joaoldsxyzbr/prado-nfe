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

        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => MessageBox.Show(e.Exception.Message, "Prado NF-e - erro");
        Application.Run(new MainForm());
    }
}
