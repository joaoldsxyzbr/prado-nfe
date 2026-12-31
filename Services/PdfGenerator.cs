using System.Text;
using PradoNFe.Models;

namespace PradoNFe.Services;

/// <summary>
/// Gerador de PDF mínimo em C# puro (PDF 1.4), sem dependências externas.
/// Renderiza o DANFE como texto monoespaçado em uma página A4.
/// </summary>
public static class PdfGenerator
{
    // A4 em pontos: 595 x 842
    private const int PageW = 595;
    private const int PageH = 842;
    private const int Margin = 40;
    private const int FontSize = 8;
    private const int LineH = 11;

    public static byte[] GenerateDanfePdf(Nfe nfe)
    {
        var lines = BuildDanfeLines(nfe);
        var content = BuildContentStream(lines);
        return BuildPdf(content);
    }

    private static List<string> BuildDanfeLines(Nfe nfe)
    {
        var l = new List<string>();
        string Line(string left, string right = "")
        {
            const int width = 95;
            if (right == "") return left;
            var spaces = Math.Max(1, width - left.Length - right.Length);
            return left + new string(' ', spaces) + right;
        }
        string Center(string s)
        {
            const int width = 95;
            var pad = Math.Max(0, (width - s.Length) / 2);
            return new string(' ', pad) + s;
        }

        l.Add(Center("D A N F E"));
        l.Add(Center("Documento Auxiliar da Nota Fiscal Eletrônica"));
        l.Add(new string('-', 95));
        l.Add(Line(nfe.Emitente.Nome, $"CNPJ: {FormatCnpj(nfe.Emitente.Cnpj)}"));
        l.Add(Line($"NFe {nfe.Numero}  Serie {nfe.Serie}", "Folha 1/1"));
        l.Add(new string('-', 95));
        l.Add("CHAVE DE ACESSO");
        l.Add(FormatChave(nfe.ChaveAcesso));
        l.Add(new string('-', 95));
        l.Add("DESTINATARIO / REMETENTE");
        l.Add(Line($"Nome: {nfe.Destinatario.Nome}", $"CNPJ: {FormatCnpj(nfe.Destinatario.Cnpj)}"));
        l.Add(new string('-', 95));
        l.Add("DADOS DO PRODUTO / SERVICO");
        l.Add(Line("CODIGO", "DESCRICAO                          NCM      CFOP   UN  QTD      V.UNIT   V.TOTAL"));
        foreach (var it in nfe.Itens)
        {
            var desc = it.Descricao.Length > 32 ? it.Descricao.Substring(0, 32) : it.Descricao.PadRight(32);
            l.Add(Line(
                $"{it.Codigo,-10}",
                $"{desc} {it.Ncm,-8} {it.Cfop,-6} {it.Unidade,-3} {it.Quantidade,-8} {it.ValorUnitario,-8} {it.ValorTotal}"));
        }
        l.Add(new string('-', 95));
        l.Add("CALCULO DO IMPOSTO");
        l.Add(Line($"Base ICMS: {nfe.Totais.ValorProdutos}", $"Valor ICMS: {nfe.Totais.ValorIcms}"));
        l.Add(Line($"Valor Produits: {nfe.Totais.ValorProdutos}", $"VALOR TOTAL DA NOTA: {nfe.Totais.ValorNf}"));
        l.Add(new string('-', 95));
        l.Add("DADOS ADICIONAIS");
        l.Add($"Data de emissao: {nfe.DataEmissao}");
        l.Add(new string('-', 95));
        l.Add(Center("DANFE gerado por Prado NFe - sem validade fiscal sem o XML autorizado"));
        return l;
    }

    private static string BuildContentStream(List<string> lines)
    {
        var sb = new StringBuilder();
        sb.Append("BT ");
        sb.Append($"/F1 {FontSize} Tf ");
        sb.Append($"{Margin} {PageH - Margin} Td ");
        sb.Append($"{LineH} TL ");
        foreach (var line in lines)
        {
            sb.Append($"({EscapePdf(line)}) Tj T* ");
        }
        sb.Append("ET");
        return sb.ToString();
    }

    private static string EscapePdf(string s)
    {
        // escapa \ ( ) e remove acentos para WinAnsi simples
        var sb = new StringBuilder();
        foreach (var c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '(': sb.Append("\\("); break;
                case ')': sb.Append("\\)"); break;
                default:
                    // translitera acentos comuns para ASCII (WinAnsi básico)
                    sb.Append(Transliterate(c));
                    break;
            }
        }
        return sb.ToString();
    }

    private static char Transliterate(char c) => c switch
    {
        'á' or 'à' or 'â' or 'ã' => 'a',
        'Á' or 'À' or 'Â' or 'Ã' => 'A',
        'é' or 'ê' => 'e',
        'É' or 'Ê' => 'E',
        'í' => 'i',
        'Í' => 'I',
        'ó' or 'ô' or 'õ' => 'o',
        'Ó' or 'Ô' or 'Õ' => 'O',
        'ú' => 'u',
        'Ú' => 'U',
        'ç' => 'c',
        'Ç' => 'C',
        _ when c < 128 => c,
        _ => '?',
    };

    private static byte[] BuildPdf(string contentStream)
    {
        var contentBytes = Encoding.ASCII.GetBytes(contentStream);
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageW} {PageH}] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>",
            $"<< /Length {contentBytes.Length} >>\nstream\n{contentStream}\nendstream",
        };

        using var ms = new MemoryStream();
        void Write(string s)
        {
            var b = Encoding.ASCII.GetBytes(s);
            ms.Write(b, 0, b.Length);
        }

        Write("%PDF-1.4\n");
        var offsets = new List<long> { 0 }; // objeto 0 = livre
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(ms.Position);
            Write($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xrefPos = ms.Position;
        Write($"xref\n0 {objects.Count + 1}\n");
        Write("0000000000 65535 f \n");
        for (int i = 1; i <= objects.Count; i++)
            Write($"{offsets[i]:D10} 00000 n \n");

        Write($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF");
        return ms.ToArray();
    }

    private static string FormatCnpj(string cnpj) =>
        cnpj.Length == 14 ? $"{cnpj[0..2]}.{cnpj[2..5]}.{cnpj[5..8]}/{cnpj[8..12]}-{cnpj[12..14]}" : cnpj;

    private static string FormatChave(string chave)
    {
        if (chave.Length != 44) return chave;
        var parts = new List<string>();
        for (int i = 0; i < 44; i += 4) parts.Add(chave.Substring(i, 4));
        return string.Join(" ", parts);
    }
}
