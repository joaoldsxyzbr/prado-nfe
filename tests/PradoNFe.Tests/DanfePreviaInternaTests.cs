using System.Xml.Linq;
using PradoNFe.Core;

namespace PradoNFe.Tests;

public class DanfePreviaInternaTests
{
    const string Modelo = """
        <Report>
          <ReportPage>
            <DataBand Name="TransportadorVolumes" Height="96.38"><TextObject Name="Memo92" /></DataBand>
            <DataHeaderBand Name="DadosProdutosHeader"><TextObject Name="Memo115" Text="DADOS DOS PRODUTOS / SERVIÇOS" /></DataHeaderBand>
            <DataBand Name="DadosProdutos"><TextObject Name="prodNomeCell" Text="[det.prod.xProd]" /></DataBand>
            <DataBand Name="Emitente"><BarcodeObject Name="Chave" /></DataBand>
          </ReportPage>
        </Report>
        """;

    static XElement Objeto(XDocument doc, string id) =>
        doc.Descendants().Single(x => (string?)x.Attribute("Name") == id);

    [Fact]
    public void Previa_oculta_a_faixa_mas_preserva_itens_e_codigo_de_barras()
    {
        var doc = XDocument.Parse(Modelo);
        DanfeLayoutEmpresa.Aplicar(doc);
        var anterior = new XDocument(doc);
        DanfeLayoutEmpresa.AplicarPreviaInterna(doc);
        Assert.False((bool?)Objeto(doc, "TransportadorVolumes").Attribute("Visible"));
        Assert.Contains("PRÉVIA INTERNA", (string?)Objeto(doc, "Memo115").Attribute("Text"));
        Assert.Equal((bool?)true, (bool?)Objeto(doc, "DadosProdutosHeader").Attribute("RepeatOnEveryPage"));
        Assert.True(XNode.DeepEquals(Objeto(doc, "DadosProdutos"), Objeto(anterior, "DadosProdutos")));
        Assert.True(XNode.DeepEquals(Objeto(doc, "Emitente"), Objeto(anterior, "Emitente")));
        Assert.NotNull(Objeto(doc, "Memo92")); // o script do modelo ainda faz referência a esse objeto
    }

    [Fact]
    public void Layout_completo_continua_exibindo_o_transporte()
    {
        var doc = XDocument.Parse(Modelo);
        DanfeLayoutEmpresa.Aplicar(doc);
        Assert.Null(Objeto(doc, "TransportadorVolumes").Attribute("Visible"));
        Assert.Equal("DADOS DOS PRODUTOS / SERVIÇOS", (string?)Objeto(doc, "Memo115").Attribute("Text"));
    }
}
