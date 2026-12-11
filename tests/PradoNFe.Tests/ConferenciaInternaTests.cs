using System.Xml.Linq;
using PradoNFe.Core;

namespace PradoNFe.Tests;

public class ConferenciaInternaTests
{
    static XDocument Exemplo(string nome = "nfe-exemplo.xml") =>
        XDocument.Load(Path.Combine(AppContext.BaseDirectory, "fixtures", nome));

    [Fact]
    public void Mostra_nota_e_produtos_sem_modificar_XML_com_transporte()
    {
        var xml = Exemplo();
        var transporte = xml.Descendants().Single(e => e.Name.LocalName == "transp");
        XNamespace ns = transporte.Name.Namespace;
        transporte.Add(new XElement(ns + "transporta", new XElement(ns + "xNome", "TRANSPORTADORA TESTE")));
        var antes = new XDocument(xml);
        var tela = ConferenciaInterna.Ler(xml);
        Assert.Equal("35261211222333000181550010000012341000012345", tela.Nota.Chave);
        Assert.Equal("EMPRESA DESTINATARIA LTDA", tela.Destinatario);
        var item = Assert.Single(tela.Itens);
        Assert.Equal("001", item.Codigo);
        Assert.Equal("ARROZ TIPO 1 5KG", item.Descricao);
        Assert.Equal(10m, item.Quantidade);
        Assert.Equal("UN", item.Unidade);
        Assert.Equal(25m, item.ValorUnitario);
        Assert.Equal(250m, item.ValorTotal);
        Assert.True(XNode.DeepEquals(antes, xml));
    }

    [Fact]
    public void Preserva_sequencia_e_codigo_interno_de_verduras()
    {
        var tela = ConferenciaInterna.Ler(Exemplo("nfe-verduras.xml"), Verduras.Padrao());
        Assert.Equal(4, tela.Itens.Count);
        Assert.Equal("01", tela.Itens[0].Codigo);
        Assert.Equal("104111", tela.Itens[1].CodigoInterno);
        Assert.Null(tela.Itens[^1].CodigoInterno);
    }

    [Theory]
    [InlineData("<resNFe/>")]
    [InlineData("<cteProc/>")]
    [InlineData("<NFe/>")]
    public void Rejeita_resumos_cte_e_documento_sem_itens(string xml) =>
        Assert.Throws<InvalidDataException>(() => ConferenciaInterna.Ler(XDocument.Parse(xml)));
}
