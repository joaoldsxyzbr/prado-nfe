using PradoNFe.Services;

namespace PradoNFe;

public class CertForm : Form
{
    private readonly XmlStorage _certStorage;
    private readonly Label _resultLabel;
    private readonly TextBox _senhaBox;

    public CertForm(XmlStorage certStorage)
    {
        _certStorage = certStorage;

        Text = "Certificado Digital (A1)";
        Width = 520;
        Height = 420;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(15, 23, 42);
        ForeColor = Color.FromArgb(226, 232, 240);

        var titleLabel = new Label
        {
            Text = "Certificado Digital A1 (.pfx)",
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            AutoSize = true,
            Location = new Point(20, 15),
        };

        var btnUpload = new Button
        {
            Text = "Escolher .pfx",
            Location = new Point(20, 55),
            Width = 130,
            Height = 32,
            BackColor = Color.FromArgb(59, 130, 246),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        btnUpload.Click += (s, e) => UploadPfx();

        var senhaLabel = new Label
        {
            Text = "Senha do certificado:",
            AutoSize = true,
            Location = new Point(20, 105),
            ForeColor = Color.FromArgb(148, 163, 184),
        };

        _senhaBox = new TextBox
        {
            Location = new Point(20, 128),
            Width = 300,
            PasswordChar = '●',
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.FromArgb(226, 232, 240),
            BorderStyle = BorderStyle.FixedSingle,
        };

        var btnConsultar = new Button
        {
            Text = "Consultar",
            Location = new Point(330, 126),
            Width = 110,
            Height = 28,
            BackColor = Color.FromArgb(59, 130, 246),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        btnConsultar.Click += (s, e) => Consultar();

        _resultLabel = new Label
        {
            Text = "",
            Location = new Point(20, 175),
            Width = 460,
            Height = 200,
            Font = new Font("Consolas", 9),
            ForeColor = Color.FromArgb(110, 231, 183),
        };

        Controls.Add(titleLabel);
        Controls.Add(btnUpload);
        Controls.Add(senhaLabel);
        Controls.Add(_senhaBox);
        Controls.Add(btnConsultar);
        Controls.Add(_resultLabel);
    }

    private void UploadPfx()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Selecione o certificado .pfx",
            Filter = "Certificado (*.pfx;*.p12)|*.pfx;*.p12|Todos (*.*)|*.*",
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        try
        {
            var bytes = File.ReadAllBytes(dlg.FileName);
            _certStorage.SaveBytes("certificado.pfx", bytes);
            _resultLabel.ForeColor = Color.FromArgb(110, 231, 183);
            _resultLabel.Text = $"Certificado salvo: {Path.GetFileName(dlg.FileName)}";
        }
        catch (Exception ex)
        {
            _resultLabel.ForeColor = Color.FromArgb(252, 165, 165);
            _resultLabel.Text = $"Erro: {ex.Message}";
        }
    }

    private void Consultar()
    {
        var pfxPath = Path.Combine(_certStorage.Dir, "certificado.pfx");
        if (!File.Exists(pfxPath))
        {
            _resultLabel.ForeColor = Color.FromArgb(252, 165, 165);
            _resultLabel.Text = "Nenhum certificado carregado. Clique em 'Escolher .pfx'.";
            return;
        }
        var senha = _senhaBox.Text;
        if (string.IsNullOrEmpty(senha))
        {
            _resultLabel.ForeColor = Color.FromArgb(252, 165, 165);
            _resultLabel.Text = "Digite a senha do certificado.";
            return;
        }

        // Roda em thread separada para não travar a UI enquanto descriptografa o .pfx
        Task.Run(() =>
        {
            try
            {
                var info = CertService.ReadPfx(pfxPath, senha);
                BeginInvoke(() =>
                {
                    _resultLabel.ForeColor = Color.FromArgb(110, 231, 183);
                    _resultLabel.Text =
                        $"✓ Certificado {(info.Valid ? "VÁLIDO" : "VENCIDO")}\n\n" +
                        $"Nome:    {info.Nome}\n" +
                        $"CNPJ:    {info.Cnpj}\n" +
                        $"Válido até: {info.NotAfter:dd/MM/yyyy}\n" +
                        $"Emissor: {info.Issuer}";
                });
            }
            catch (Exception ex)
            {
                BeginInvoke(() =>
                {
                    _resultLabel.ForeColor = Color.FromArgb(252, 165, 165);
                    var msg = ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase)
                        || ex.Message.Contains("senha", StringComparison.OrdinalIgnoreCase)
                        ? "Senha incorreta ou .pfx inválido."
                        : $"Erro: {ex.Message}";
                    _resultLabel.Text = msg;
                });
            }
        });
    }
}
