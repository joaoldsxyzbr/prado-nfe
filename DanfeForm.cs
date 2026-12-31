using Microsoft.Web.WebView2.WinForms;

namespace PradoNFe;

public class DanfeForm : Form
{
    private readonly WebView2 _webView;

    public DanfeForm(string nomeXml, string html)
    {
        Text = $"DANFE — {nomeXml}";
        Width = 860;
        Height = 720;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(240, 240, 240);

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
        };
        Controls.Add(_webView);

        Shown += async (s, e) =>
        {
            try
            {
                await _webView.EnsureCoreWebView2Async();
                _webView.CoreWebView2.NavigateToString(html);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erro ao renderizar DANFE: {ex.Message}", "Erro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
    }
}
