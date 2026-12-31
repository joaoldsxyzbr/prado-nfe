using PradoNFe.Models;
using PradoNFe.Services;

namespace PradoNFe;

public class MainForm : Form
{
    private readonly XmlStorage _storage;
    private readonly XmlStorage _certStorage;
    private readonly ListBox _listBox;
    private readonly Label _statusLabel;
    private readonly string _baseDir;

    public MainForm()
    {
        _baseDir = AppDomain.CurrentDomain.BaseDirectory;
        _storage = new XmlStorage(Path.Combine(_baseDir, "data"));
        _certStorage = new XmlStorage(Path.Combine(_baseDir, "certs"));

        Text = "Prado NFe";
        Width = 720;
        Height = 520;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(15, 23, 42);
        ForeColor = Color.FromArgb(226, 232, 240);

        var titleLabel = new Label
        {
            Text = "Prado NFe",
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            AutoSize = true,
            Location = new Point(20, 15),
        };

        var subtitleLabel = new Label
        {
            Text = "Gerenciador local de XMLs de Nota Fiscal",
            Font = new Font("Segoe UI", 9),
            ForeColor = Color.FromArgb(148, 163, 184),
            AutoSize = true,
            Location = new Point(22, 52),
        };

        var btnUpload = MakeButton("Upload XML", new Point(20, 85), BtnPrimary);
        btnUpload.Click += (s, e) => UploadXml();

        var btnCert = MakeButton("Certificado", new Point(140, 85), BtnSecondary);
        btnCert.Click += (s, e) => OpenCertForm();

        _listBox = new ListBox
        {
            Location = new Point(20, 130),
            Width = 660,
            Height = 300,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 10),
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
        };
        _listBox.DoubleClick += (s, e) => OpenDanfe();

        var btnDanfe = MakeButton("Ver DANFE", new Point(20, 445), BtnPrimary);
        btnDanfe.Click += (s, e) => OpenDanfe();

        var btnPdf = MakeButton("Baixar PDF", new Point(130, 445), BtnSecondary);
        btnPdf.Click += (s, e) => DownloadPdf();

        var btnDelete = MakeButton("Excluir", new Point(240, 445), BtnDanger);
        btnDelete.Click += (s, e) => DeleteSelected();

        var btnRefresh = MakeButton("Atualizar", new Point(350, 445), BtnSecondary);
        btnRefresh.Click += (s, e) => RefreshList();

        var btnSefaz = MakeButton("SEFAZ", new Point(460, 445), BtnSecondary);
        btnSefaz.Click += (s, e) => OpenSefazForm();

        _statusLabel = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 9),
            ForeColor = Color.FromArgb(110, 231, 183),
            AutoSize = true,
            Location = new Point(20, 485),
        };

        Controls.Add(titleLabel);
        Controls.Add(subtitleLabel);
        Controls.Add(btnUpload);
        Controls.Add(btnCert);
        Controls.Add(_listBox);
        Controls.Add(btnDanfe);
        Controls.Add(btnPdf);
        Controls.Add(btnDelete);
        Controls.Add(btnRefresh);
        Controls.Add(btnSefaz);
        Controls.Add(_statusLabel);

        Height = 560;
        RefreshList();
    }

    private static readonly Color BtnPrimary = Color.FromArgb(59, 130, 246);
    private static readonly Color BtnSecondary = Color.FromArgb(51, 65, 85);
    private static readonly Color BtnDanger = Color.FromArgb(239, 68, 68);

    private Button MakeButton(string text, Point loc, Color bg)
    {
        return new Button
        {
            Text = text,
            Location = loc,
            Width = 110,
            Height = 32,
            BackColor = bg,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9),
            Cursor = Cursors.Hand,
        };
    }

    private void SetStatus(string msg, bool error = false)
    {
        _statusLabel.Text = msg;
        _statusLabel.ForeColor = error ? Color.FromArgb(252, 165, 165) : Color.FromArgb(110, 231, 183);
    }

    private void RefreshList()
    {
        _listBox.Items.Clear();
        var files = _storage.ListXmls();
        if (files.Count == 0)
        {
            _listBox.Items.Add("(nenhum XML salvo — clique em Upload XML)");
        }
        else
        {
            foreach (var f in files) _listBox.Items.Add(f);
        }
    }

    private string? SelectedXml()
    {
        if (_listBox.SelectedItem == null) return null;
        var name = _listBox.SelectedItem.ToString() ?? "";
        if (name.StartsWith("(")) return null;
        return name;
    }

    private void UploadXml()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Selecione o XML da NFe",
            Filter = "XML da NFe (*.xml)|*.xml|Todos (*.*)|*.*",
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        try
        {
            var content = File.ReadAllText(dlg.FileName);
            var name = Path.GetFileName(dlg.FileName);
            _storage.SaveXml(name, content);
            RefreshList();
            SetStatus($"XML salvo: {name}");
        }
        catch (Exception ex)
        {
            SetStatus($"Erro: {ex.Message}", true);
        }
    }

    private void OpenDanfe()
    {
        var name = SelectedXml();
        if (name == null) { SetStatus("Selecione um XML", true); return; }
        try
        {
            var content = _storage.ReadXml(name);
            var nfe = NfeParser.Parse(content);
            var html = DanfeRenderer.Render(nfe);
            new DanfeForm(name, html).Show(this);
        }
        catch (Exception ex)
        {
            SetStatus($"Erro ao abrir DANFE: {ex.Message}", true);
        }
    }

    private void DeleteSelected()
    {
        var name = SelectedXml();
        if (name == null) { SetStatus("Selecione um XML", true); return; }
        if (MessageBox.Show($"Excluir {name}?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        try
        {
            _storage.DeleteXml(name);
            RefreshList();
            SetStatus($"Excluído: {name}");
        }
        catch (Exception ex)
        {
            SetStatus($"Erro: {ex.Message}", true);
        }
    }

    private void OpenCertForm()
    {
        new CertForm(_certStorage).Show(this);
    }

    private void DownloadPdf()
    {
        var name = SelectedXml();
        if (name == null) { SetStatus("Selecione um XML", true); return; }
        try
        {
            var content = _storage.ReadXml(name);
            var nfe = NfeParser.Parse(content);
            var pdfBytes = PdfGenerator.GenerateDanfePdf(nfe);

            using var dlg = new SaveFileDialog
            {
                Title = "Salvar DANFE em PDF",
                FileName = $"DANFE_{nfe.Numero}.pdf",
                Filter = "PDF (*.pdf)|*.pdf",
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            File.WriteAllBytes(dlg.FileName, pdfBytes);
            SetStatus($"PDF salvo: {Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex)
        {
            SetStatus($"Erro ao gerar PDF: {ex.Message}", true);
        }
    }

    private void OpenSefazForm()
    {
        new SefazForm(_certStorage, _storage).Show(this);
    }
}
