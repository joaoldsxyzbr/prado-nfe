using System.Xml.Linq;
using PradoNFe.Core;

namespace PradoNFe.Tests;

public class DanfeLayoutEmpresaTests
{
    [Fact]
    public void Reaproveita_espaco_do_emitente_sem_alterar_dados_fiscais_e_barras()
    {
        var modelo = XDocument.Parse("""
            <Report><ReportPage PaperWidth="210" PaperHeight="297" LeftMargin="6">
              <ReportTitleBand Name="Canhoto" Height="79.37">
                <TextObject Name="Memo2" Text="[Canhoto]" Height="37.8" WordWrap="false"/>
                <TextObject Name="Memo3" Top="37.8"/>
              </ReportTitleBand>
              <PictureObject Name="poEmitLogo" Width="91.25"/>
              <TextObject Name="Text1" Text="[Emitente]"/>
              <TextObject Name="TextChaveAcesso" Text="[Chave]"/>
              <BarcodeObject Name="BarcodeChave" Text="[Chave]" Width="277.07" Height="37.8"/>
              <TextObject Name="Memo80" Text="[Total]" Format.DecimalDigits="2"/>
            </ReportPage></Report>
            """);
        var original = new XElement(Objeto(modelo, "BarcodeChave"));
        DanfeLayoutEmpresa.Aplicar(modelo);
        Assert.True(XNode.DeepEquals(original, Objeto(modelo, "BarcodeChave")));
        Assert.Equal("[Chave]", (string?)Objeto(modelo, "TextChaveAcesso").Attribute("Text"));
        Assert.Equal("Times New Roman, 9pt, style=Bold", (string?)Objeto(modelo, "TextChaveAcesso").Attribute("Font"));
        Assert.Equal("true", (string?)Objeto(modelo, "Memo2").Attribute("WordWrap"));
        Assert.Equal((decimal)Objeto(modelo, "Memo2").Attribute("Height")!, (decimal)Objeto(modelo, "Memo3").Attribute("Top")!);
        Assert.Equal("[Total]", (string?)Objeto(modelo, "Memo80").Attribute("Text"));
        Assert.Equal("2", (string?)Objeto(modelo, "Memo80").Attribute("Format.DecimalDigits"));
        Assert.Equal("293", (string?)Objeto(modelo, "Text1").Attribute("Width"));
        Assert.Equal("false", (string?)Objeto(modelo, "poEmitLogo").Attribute("Visible"));
        Assert.Equal("210", (string?)modelo.Descendants("ReportPage").Single().Attribute("PaperWidth"));
    }

    [Fact]
    public void Mantem_mesmas_larguras_na_tabela_e_no_cabecalho()
    {
        var tabela = new XElement("TableObject", new XAttribute("Name", "prodTable"),
            Enumerable.Range(0, 15).Select(i => new XElement("TableColumn", new XAttribute("Name", $"c{i}"))));
        var modelo = new XDocument(new XElement("Report", tabela,
            Enumerable.Range(116, 15).Select(i => new XElement("TextObject", new XAttribute("Name", $"Memo{i}"))),
            new XElement("TableCell", new XAttribute("Name", "prodNomeCell"), new XAttribute("Text", "[Descrição]"))));
        DanfeLayoutEmpresa.Aplicar(modelo);
        var larguras = tabela.Elements("TableColumn").Select(e => (decimal)e.Attribute("Width")!).ToArray();
        Assert.Equal(744.57m, larguras.Sum());
        Assert.Equal(222m, larguras[1]);
        for (var i = 0; i < larguras.Length; i++)
        {
            Assert.Equal(larguras[i], (decimal)Objeto(modelo, $"Memo{116 + i}").Attribute("Width")!);
            Assert.Equal(larguras.Take(i).Sum(), (decimal)Objeto(modelo, $"Memo{116 + i}").Attribute("Left")!);
        }
        Assert.Equal("[Descrição]", (string?)Objeto(modelo, "prodNomeCell").Attribute("Text"));
        Assert.Equal("true", (string?)Objeto(modelo, "prodNomeCell").Attribute("WordWrap"));
    }

    static XElement Objeto(XDocument doc, string nome) =>
        doc.Descendants().Single(e => (string?)e.Attribute("Name") == nome);
}
