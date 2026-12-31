using System.Security.Cryptography.X509Certificates;
using PradoNFe.Models;
using PradoNFe.Services;

namespace PradoNFe;

public class SefazForm : Form
{
    private readonly XmlStorage _certStorage;
    private readonly XmlStorage _storage;
    private readonly TextBox _cnpjBox;
    private readonly TextBox _nsuBox;
    private readonly TextBox _senhaBox;
    private readonly ComboBox _ambienteBox;
    private readonly Label _resultLabel;

    public SefazForm(XmlStorage certStorage, XmlStorage storage)
    {
        _certStorage = certStorage;
        _storage = storage;

        Text = "Download de NFe — SEFAZ";
        Width = 560;
        Height = 460;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(15, 23, 42);
        ForeColor = Color.FromArgb(226, 232, 240);

        var titleLabel = new Label
        {
            Text = "Consultar NFe na SEFAZ (NFeDistribuicaoDFe)",
            Font = new Font("Segoe UI", 12, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            AutoSize = true,
            Location = new Point(20, 15),
        };

        Controls.Add(titleLabel);
        Controls.Add(MakeLabel("CNPJ:", 20, 55));
        _cnpjBox = MakeTextBox(20, 75, 250);
        Controls.Add(_cnpjBox);

        Controls.Add(MakeLabel("Último NSU:", 290, 55));
        _nsuBox = MakeTextBox(290, 75, 240, "000000000000000");
        Controls.Add(_nsuBox);

        Controls.Add(MakeLabel("Senha do certificado:", 20, 115));
        _senhaBox = MakeTextBox(20, 135, 250);
        _senhaBox.PasswordChar = '●';
        Controls.Add(_senhaBox);

        Controls.Add(MakeLabel("Ambiente:", 290, 115));
        _ambienteBox = new ComboBox
        {
            Location = new Point(290, 135),
            Width = 240,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.FromArgb(226, 232, 240),
        };
        _ambienteBox.Items.AddRange(new object[] { "Homologação", "Produção" });
        _ambienteBox.SelectedIndex = 0;
        Controls.Add(_ambienteBox);

        var btnConsultar = new Button
        {
            Text = "Consultar SEFAZ",
            Location = new Point(20, 180),
            Width = 150,
            Height = 34,
            BackColor = Color.FromArgb(59, 130, 246),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        btnConsultar.Click += (s, e) => Consultar();
        Controls.Add(btnConsultar);

        _resultLabel = new Label
        {
            Text = "",
            Location = new Point(20, 230),
            Width = 500,
            Height = 200,
            Font = new Font("Consolas", 9),
            ForeColor = Color.FromArgb(148, 163, 184),
        };
        Controls.Add(_resultLabel);
    }

    private Label MakeLabel(string text, int x, int y) => new()
    {
        Text = text,
        AutoSize = true,
        Location = new Point(x, y),
        ForeColor = Color.FromArgb(148, 163, 184),
    };

    private TextBox MakeTextBox(int x, int y, int w, string? text = null) => new()
    {
        Location = new Point(x, y),
        Width = w,
        Text = text ?? "",
        BackColor = Color.FromArgb(30, 41, 59),
        ForeColor = Color.FromArgb(226, 232, 240),
        BorderStyle = BorderStyle.FixedSingle,
    };

    private void SetResult(string msg, bool error = false)
    {
        _resultLabel.ForeColor = error ? Color.FromArgb(252, 165, 165) : Color.FromArgb(110, 231, 183);
        _resultLabel.Text = msg;
    }

    private void Consultar()
    {
        var cnpj = new string(_cnpjBox.Text.Where(char.IsDigit).ToArray());
        var nsu = _nsuBox.Text.Trim();
        var senha = _senhaBox.Text;
        var producao = _ambienteBox.SelectedIndex == 1;

        if (cnpj.Length != 14) { SetResult("CNPJ inválido (14 dígitos).", true); return; }
        if (string.IsNullOrEmpty(senha)) { SetResult("Digite a senha do certificado.", true); return; }

        var pfxPath = Path.Combine(_certStorage.Dir, "certificado.pfx");
        if (!File.Exists(pfxPath)) { SetResult("Carregue o certificado .pfx primeiro (aba Certificado).", true); return; }

        SetResult("Consultando SEFAZ...");
        var url = producao ? SefazClient.UrlProducao : SefazClient.UrlHomologacao;

        Task.Run(async () =>
        {
            try
            {
                var cert = new X509Certificate2(pfxPath, senha,
                    X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
                var client = new SefazClient(cert);
                var docs = await client.ConsultarAsync(cnpj, nsu, url);

                int salvos = 0;
                foreach (var doc in docs)
                {
                    try
                    {
                        var xmlContent = System.Text.Encoding.UTF8.GetString(doc);
                        var nfe = NfeParser.Parse(xmlContent);
                        var nome = $"NFe_{nfe.Numero}_{nfe.ChaveAcesso}.xml";
                        _storage.SaveXml(nome, xmlContent);
                        salvos++;
                    }
                    catch { /* ignora doc que não é NFe */ }
                }

                BeginInvoke(() => SetResult(
                    $"Consulta concluída.\n{docs.Count} documento(s) retornado(s).\n{salvos} XML(s) de NFe salvo(s)."));
            }
            catch (Exception ex)
            {
                BeginInvoke(() => SetResult(
                    $"Erro na consulta SEFAZ:\n{ex.Message}\n\n" +
                    $"Verifique: certificado válido, senha correta, acesso à rede da SEFAZ " +
                    $"e ambiente ({(producao ? "Produção" : "Homologação")}).", true));
            }
        });
    }
}
