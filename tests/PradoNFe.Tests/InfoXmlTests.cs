using PradoNFe.Core;

namespace PradoNFe.Tests;

public class InfoXmlTests
{
    [Fact]
    public void Le_dados_do_nfeProc_de_exemplo()
    {
        var xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "nfe-exemplo.xml"));
        var i = InfoXml.Ler(xml);
        Assert.Equal(CategoriaDoc.Completo, i.Categoria);
        Assert.Equal(TipoDoc.NFe, i.Tipo);
        Assert.Equal("35261211222333000181550010000012341000012345", i.Chave);
        Assert.Equal("FORNECEDOR EXEMPLO LTDA", i.Emitente);
        Assert.Equal("11222333000181", i.CnpjEmitente);
        Assert.Equal(250.00m, i.Valor);
        Assert.Equal("1234", i.Numero);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.FromHours(-3)), i.Data);
    }

    [Theory]
    [InlineData("nfe-exemplo.xml")]
    [InlineData("nfe-verduras.xml")]
    public void Le_mesmos_dados_quando_o_documento_ja_esta_na_memoria(string arquivo)
    {
        var caminho = Path.Combine(AppContext.BaseDirectory, "fixtures", arquivo);
        var doTexto = InfoXml.Ler(File.ReadAllText(caminho));
        var doDocumento = InfoXml.Ler(System.Xml.Linq.XDocument.Load(caminho));
        Assert.Equal(doTexto, doDocumento);
    }

    [Fact]
    public void Le_data_de_cte_3_00_que_usa_dEmi()
    {
        const string chave = "35261211222333000181570010000012341000012345";
        var xml =
            "<cteProc xmlns=\"http://www.portalfiscal.inf.br/cte\" versao=\"3.00\"><CTe>" +
            $"<infCte Id=\"CTe{chave}\" versao=\"3.00\"><ide><nCT>1234</nCT><dEmi>2026-12-05</dEmi></ide>" +
            "<emit><CNPJ>11222333000181</CNPJ><xNome>TRANSPORTADORA EXEMPLO</xNome></emit>" +
            "<vPrest><vTPrest>500.00</vTPrest></vPrest></infCte></CTe></cteProc>";

        var i = InfoXml.Ler(xml);

        Assert.Equal(CategoriaDoc.Completo, i.Categoria);
        Assert.Equal(TipoDoc.CTe, i.Tipo);
        Assert.Equal(chave, i.Chave);
        Assert.Equal("1234", i.Numero);
        Assert.NotNull(i.Data);
        Assert.Equal(2026, i.Data!.Value.Year);
        Assert.Equal(12, i.Data.Value.Month);
        Assert.Equal(5, i.Data.Value.Day);
    }
}
