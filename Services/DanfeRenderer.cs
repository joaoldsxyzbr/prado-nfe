using System.Text;
using PradoNFe.Models;

namespace PradoNFe.Services;

public static class DanfeRenderer
{
    private static string Esc(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static string FormatCnpj(string cnpj)
    {
        if (cnpj.Length == 14)
            return $"{cnpj[0..2]}.{cnpj[2..5]}.{cnpj[5..8]}/{cnpj[8..12]}-{cnpj[12..14]}";
        return cnpj;
    }

    private static string FormatChave(string chave)
    {
        if (chave.Length == 44)
        {
            var parts = new List<string>();
            for (int i = 0; i < 44; i += 4)
                parts.Add(chave.Substring(i, 4));
            return string.Join(" ", parts);
        }
        return chave;
    }

    public static string Render(Nfe nfe)
    {
        var h = new StringBuilder();
        h.Append("<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"UTF-8\">");
        h.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        h.Append($"<title>DANFE - NFe {Esc(nfe.Numero)}</title>");
        h.Append("<style>");
        h.Append("* { margin:0; padding:0; box-sizing:border-box; }");
        h.Append("body { font-family: Arial, sans-serif; background:#f0f0f0; padding:20px; color:#000; }");
        h.Append(".danfe { max-width:800px; margin:0 auto; background:#fff; border:1px solid #000; }");
        h.Append(".header { display:flex; border-bottom:2px solid #000; }");
        h.Append(".header-left { flex:1; padding:10px; border-right:1px solid #000; }");
        h.Append(".header-right { width:280px; padding:10px; text-align:center; }");
        h.Append(".danfe-title { font-size:24px; font-weight:bold; letter-spacing:4px; }");
        h.Append(".danfe-sub { font-size:10px; margin-top:4px; }");
        h.Append(".emit-name { font-size:14px; font-weight:bold; }");
        h.Append(".emit-info { font-size:11px; margin-top:4px; line-height:1.5; }");
        h.Append(".chave-box { border:1px solid #000; padding:8px; margin:8px; }");
        h.Append(".chave-label { font-size:9px; font-weight:bold; }");
        h.Append(".chave-value { font-family:monospace; font-size:11px; margin-top:4px; word-break:break-all; }");
        h.Append(".barcode { font-family:monospace; font-size:28px; letter-spacing:2px; margin-top:8px; text-align:center; }");
        h.Append(".section { border-bottom:1px solid #000; }");
        h.Append(".section-title { background:#e0e0e0; font-size:10px; font-weight:bold; padding:3px 8px; border-bottom:1px solid #000; }");
        h.Append(".section-body { padding:8px; font-size:11px; }");
        h.Append(".row { display:flex; gap:16px; }");
        h.Append(".col { flex:1; }");
        h.Append(".label { font-size:9px; color:#444; font-weight:bold; }");
        h.Append(".value { font-size:12px; margin-top:2px; }");
        h.Append("table { width:100%; border-collapse:collapse; font-size:10px; }");
        h.Append("th { background:#e0e0e0; border:1px solid #000; padding:4px; text-align:left; font-size:9px; }");
        h.Append("td { border:1px solid #000; padding:4px; }");
        h.Append(".totals { display:flex; }");
        h.Append(".total-box { flex:1; border-right:1px solid #000; padding:6px 8px; }");
        h.Append(".total-box:last-child { border-right:none; }");
        h.Append(".total-label { font-size:9px; font-weight:bold; }");
        h.Append(".total-value { font-size:13px; font-weight:bold; margin-top:2px; }");
        h.Append(".footer { padding:8px; font-size:9px; text-align:center; color:#444; }");
        h.Append("</style></head><body>");
        h.Append("<div class=\"danfe\">");

        // Header
        h.Append("<div class=\"header\">");
        h.Append("<div class=\"header-left\">");
        h.Append($"<div class=\"emit-name\">{Esc(nfe.Emitente.Nome)}</div>");
        h.Append($"<div class=\"emit-info\">CNPJ: {Esc(FormatCnpj(nfe.Emitente.Cnpj))}</div>");
        h.Append("<div class=\"emit-info\">Documento Auxiliar da Nota Fiscal Eletrônica</div>");
        h.Append("</div>");
        h.Append("<div class=\"header-right\">");
        h.Append("<div class=\"danfe-title\">DANFE</div>");
        h.Append("<div class=\"danfe-sub\">Documento Auxiliar da Nota Fiscal Eletrônica</div>");
        h.Append($"<div style=\"font-size:16px; font-weight:bold; margin-top:4px;\">{Esc(nfe.Numero)} - {Esc(nfe.Serie)}</div>");
        h.Append("<div>Folha 1/1</div>");
        h.Append("</div></div>");

        // Chave de acesso
        h.Append("<div class=\"section\"><div class=\"chave-box\">");
        h.Append("<div class=\"chave-label\">CHAVE DE ACESSO</div>");
        h.Append($"<div class=\"chave-value\">{Esc(FormatChave(nfe.ChaveAcesso))}</div>");
        h.Append($"<div class=\"barcode\">*{Esc(nfe.ChaveAcesso)}*</div>");
        h.Append("</div></div>");

        // Destinatário
        h.Append("<div class=\"section\">");
        h.Append("<div class=\"section-title\">DESTINATÁRIO / REMETENTE</div>");
        h.Append("<div class=\"section-body\"><div class=\"row\">");
        h.Append($"<div class=\"col\"><div class=\"label\">NOME / RAZÃO SOCIAL</div><div class=\"value\">{Esc(nfe.Destinatario.Nome)}</div></div>");
        h.Append($"<div class=\"col\"><div class=\"label\">CNPJ</div><div class=\"value\">{Esc(FormatCnpj(nfe.Destinatario.Cnpj))}</div></div>");
        h.Append("</div></div></div>");

        // Produtos
        h.Append("<div class=\"section\">");
        h.Append("<div class=\"section-title\">DADOS DO PRODUTO / SERVIÇO</div>");
        h.Append("<table><thead><tr><th>CÓDIGO</th><th>DESCRIÇÃO</th><th>NCM</th><th>CFOP</th><th>UN</th><th>QTD</th><th>V. UNIT</th><th>V. TOTAL</th></tr></thead><tbody>");
        foreach (var item in nfe.Itens)
        {
            h.Append("<tr>");
            h.Append($"<td>{Esc(item.Codigo)}</td>");
            h.Append($"<td>{Esc(item.Descricao)}</td>");
            h.Append($"<td>{Esc(item.Ncm)}</td>");
            h.Append($"<td>{Esc(item.Cfop)}</td>");
            h.Append($"<td>{Esc(item.Unidade)}</td>");
            h.Append($"<td>{Esc(item.Quantidade)}</td>");
            h.Append($"<td>{Esc(item.ValorUnitario)}</td>");
            h.Append($"<td>{Esc(item.ValorTotal)}</td>");
            h.Append("</tr>");
        }
        h.Append("</tbody></table></div>");

        // Totais
        h.Append("<div class=\"section\">");
        h.Append("<div class=\"section-title\">CÁLCULO DO IMPOSTO</div>");
        h.Append("<div class=\"totals\">");
        h.Append($"<div class=\"total-box\"><div class=\"total-label\">BASE CÁLC. ICMS</div><div class=\"total-value\">{Esc(nfe.Totais.ValorProdutos)}</div></div>");
        h.Append($"<div class=\"total-box\"><div class=\"total-label\">VALOR ICMS</div><div class=\"total-value\">{Esc(nfe.Totais.ValorIcms)}</div></div>");
        h.Append($"<div class=\"total-box\"><div class=\"total-label\">VALOR PRODUTOS</div><div class=\"total-value\">{Esc(nfe.Totais.ValorProdutos)}</div></div>");
        h.Append($"<div class=\"total-box\"><div class=\"total-label\">VALOR TOTAL DA NOTA</div><div class=\"total-value\">{Esc(nfe.Totais.ValorNf)}</div></div>");
        h.Append("</div></div>");

        // Dados adicionais
        h.Append("<div class=\"section\">");
        h.Append("<div class=\"section-title\">DADOS ADICIONAIS</div>");
        h.Append("<div class=\"section-body\">");
        h.Append($"<div class=\"label\">DATA DE EMISSÃO</div><div class=\"value\">{Esc(nfe.DataEmissao)}</div>");
        h.Append("</div></div>");

        h.Append("<div class=\"footer\">DANFE gerado por Prado NFe - Documento de navegação, não tem validade fiscal sem o XML autorizado</div>");
        h.Append("</div></body></html>");
        return h.ToString();
    }
}
