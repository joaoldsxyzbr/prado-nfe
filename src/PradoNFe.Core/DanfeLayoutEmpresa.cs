using System.Globalization;
using System.Xml.Linq;

namespace PradoNFe.Core;

/// <summary>Apresentação impressa da NF-e. Não altera campos, cálculos, texto fiscal ou código de barras.</summary>
public static class DanfeLayoutEmpresa
{
    // Larguras do FastReport em unidades do leiaute. Somam 744,57 e são usadas
    // tanto nas células como nos títulos, eliminando desalinhamentos acumulados.
    static readonly decimal[] Larguras = { 55m, 222m, 38m, 26m, 23m, 22m, 44m, 45m, 39m, 49m, 49m, 46m, 45m, 20.78m, 20.79m };
    const string LarguraUsavel = "744.57";

    // FastReport e seu script ainda encontram o nome original da banda, mas não a imprimem.
    public static void AplicarPreviaInterna(XDocument modelo)
    {
        XElement Encontrar(string id) =>
            modelo.Descendants().FirstOrDefault(n => (string?)n.Attribute("Name") == id)
            ?? throw new InvalidDataException($"A prévia interna não é compatível com o leiaute DANFE atual ({id}).");

        Encontrar("TransportadorVolumes").SetAttributeValue("Visible", "false");
        Encontrar("Memo115").SetAttributeValue("Text",
            "DADOS DOS PRODUTOS / SERVIÇOS   |   PRÉVIA INTERNA — NÃO SUBSTITUI O DANFE COMPLETO");
    }

    public static void Aplicar(XDocument modelo)
    {
        // O script do leiaute cita System.Windows.Forms, que não é referenciável pelo compilador
        // do FastReport dentro do pacote autocontido; o DANFE não usa tipo de formulário nenhum.
        if (modelo.Descendants("ScriptText").FirstOrDefault() is { } script &&
            script.Value.Contains("using System.Windows.Forms;", StringComparison.Ordinal))
        {
            script.Value = string.Join("\n", script.Value.Split('\n')
                .Where(l => l.Trim() != "using System.Windows.Forms;"));
        }
        if (modelo.Root is { } raiz && (string?)raiz.Attribute("ReferencedAssemblies") is { } refs &&
            refs.Contains("System.Windows.Forms.dll", StringComparison.Ordinal))
        {
            raiz.SetAttributeValue("ReferencedAssemblies", string.Join("\r\n", refs.Split('\n')
                .Select(l => l.Trim('\r', ' '))
                .Where(l => l.Length > 0 && l != "System.Windows.Forms.dll")));
        }

        XElement? Objeto(string id) => modelo.Descendants().FirstOrDefault(n => (string?)n.Attribute("Name") == id);

        void Configurar(string id, params (string Nome, string Valor)[] atributos)
        {
            if (Objeto(id) is not { } objeto) return;
            foreach (var (nome, valor) in atributos) objeto.SetAttributeValue(nome, valor);
        }

        // Prado não fornece logomarca ao renderizador; aproveita toda a coluna do emitente.
        Configurar("poEmitLogo", ("Visible", "false"));
        Configurar("Text1", ("Left", "8"), ("Top", "8"), ("Width", "293"), ("Height", "36"),
            ("HorzAlign", "Left"), ("VertAlign", "Top"), ("WordWrap", "true"),
            ("Padding", "0, 0, 0, 0"), ("Font", "Times New Roman, 11pt, style=Bold"));
        Configurar("memDadosEmitente", ("Left", "8"), ("Top", "46"), ("Width", "293"), ("Height", "48"),
            ("HorzAlign", "Left"), ("VertAlign", "Top"), ("WordWrap", "true"),
            ("Padding", "0, 0, 0, 0"), ("Font", "Times New Roman, 8pt"));
        if (Objeto("memDadosEmitente") is { } endereco && (string?)endereco.Attribute("Text") is { } campos)
            endereco.SetAttributeValue("Text", campos.Replace(", [NFe.NFe.infNFe.emit.enderEmit.xMun]",
                "\n[NFe.NFe.infNFe.emit.enderEmit.xMun]", StringComparison.Ordinal));
        Configurar("Text209", ("Left", "8"), ("Top", "96"), ("Width", "293"), ("Height", "19"),
            ("HorzAlign", "Left"), ("VertAlign", "Center"),
            ("Padding", "0, 0, 0, 0"), ("Font", "Times New Roman, 8pt"));
        Configurar("Memo9", ("Font", "Times New Roman, 13pt, style=Bold"));
        Configurar("Memo6", ("Font", "Times New Roman, 6pt, style=Bold"));
        // Onze grupos de quatro dígitos precisam caber inteiros numa só linha.
        Configurar("TextChaveAcesso", ("Font", "Times New Roman, 9pt, style=Bold"), ("WordWrap", "false"),
            ("Padding", "1, 1, 1, 1"));
        // Preserva as frases do canhoto também com nomes mais longos.
        Configurar("Canhoto", ("Height", "97.57"));
        Configurar("Memo2", ("Height", "56"), ("WordWrap", "true"), ("Padding", "3, 2, 3, 2"));
        Configurar("Memo3", ("Top", "56"));
        Configurar("Memo4", ("Top", "56"));
        Configurar("Memo17", ("Height", "86.24"));
        Configurar("Line1", ("Top", "92.01"));
        Configurar("Memo79", ("Fill.Color", "WhiteSmoke"), ("Font", "Times New Roman, 6pt, style=Bold"));
        Configurar("Memo80", ("Font", "Times New Roman, 10pt, style=Bold"));
        // Abre espaço real para duas linhas, deslocando o restante do quadro.
        if (Objeto("Destinatario") is { } destinatario)
        {
            foreach (var texto in destinatario.Elements("TextObject"))
            {
                var topo = (decimal?)texto.Attribute("Top") ?? 0m;
                if (topo >= 43m) texto.SetAttributeValue("Top", (topo + 8m).ToString(CultureInfo.InvariantCulture));
            }
            foreach (var id in new[] { "Memo29", "Memo31", "Memo37" }) Configurar(id, ("Height", "34.46"));
            Configurar("Destinatario", ("Height", "104.27"));
        }
        Configurar("Memo30", ("Height", "24.5"), ("Padding", "4, 0, 4, 0"), ("WordWrap", "true"),
            ("VertAlign", "Top"), ("Font", "Times New Roman, 8pt, style=Bold"));

        foreach (var id in new[] { "Memo53", "Memo58", "Memo82", "Memo115" })
            Configurar(id, ("Width", LarguraUsavel), ("Height", "12.8"), ("Fill.Color", "WhiteSmoke"),
                ("Padding", "4, 0, 3, 0"), ("VertAlign", "Center"), ("Font", "Times New Roman, 8pt, style=Bold"));

        foreach (var id in new[] { "DadosProdutos", "prodTable", "prodRow" }) Configurar(id, ("Height", "18.5"));
        Configurar("prodTable", ("Width", LarguraUsavel));
        Configurar("prodRow", ("AutoSize", "true"));
        Configurar("DadosProdutosHeader", ("RepeatOnEveryPage", "true"));
        foreach (var id in new[] { "prodCodigoCell", "prodNomeCell" })
            Configurar(id, ("Font", "Times New Roman, 8pt"), ("Padding", "3, 2, 3, 2"),
                ("WordWrap", "true"), ("VertAlign", "Top"), ("Border.BottomLine.Style", "Solid"));
        Configurar("prodNomeCell", ("HorzAlign", "Left"));

        if (Objeto("prodTable") is not { } tabela) return;
        var colunas = tabela.Elements("TableColumn").ToArray();
        if (colunas.Length != Larguras.Length) return;  // Não assume que futuros modelos terão as mesmas colunas.
        decimal esquerda = 0;
        for (var i = 0; i < Larguras.Length; i++)
        {
            var nome = "Memo" + (116 + i).ToString(CultureInfo.InvariantCulture);
            var largura = Larguras[i].ToString(CultureInfo.InvariantCulture);
            var x = esquerda.ToString(CultureInfo.InvariantCulture);
            colunas[i].SetAttributeValue("Width", largura);
            Configurar(nome, ("Left", x), ("Width", largura), ("Fill.Color", "WhiteSmoke"));
            if (i == 13) Configurar("Memo189", ("Left", x), ("Width", (Larguras[13] + Larguras[14]).ToString(CultureInfo.InvariantCulture)),
                ("Fill.Color", "WhiteSmoke"));
            esquerda += Larguras[i];
        }
        Configurar("Memo116", ("Font", "Times New Roman, 6pt, style=Bold"));
        Configurar("Memo117", ("Font", "Times New Roman, 6pt, style=Bold"), ("HorzAlign", "Left"),
            ("Padding", "3, 2, 2, 2"));
    }
}
