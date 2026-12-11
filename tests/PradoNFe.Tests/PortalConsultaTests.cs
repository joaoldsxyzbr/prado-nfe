using PradoNFe.Core;

namespace PradoNFe.Tests;

public class PortalConsultaTests
{
    const string Primeira = "35261211222333000181550010000012341000012349";
    const string Segunda = "35261211222333000181550010000012351000012354";

    [Fact]
    public void Aceita_chave_unica_ou_a_linha_certa_no_lote()
    {
        Assert.Equal(Primeira, PortalConsulta.EscolherChave(new[] { Primeira }, Array.Empty<string>()));
        Assert.Equal(Segunda, PortalConsulta.EscolherChave(new[] { Primeira, Segunda }, new[] { Segunda }));
        Assert.Null(PortalConsulta.EscolherChave(new[] { Primeira, Segunda }, new[] { Primeira, Segunda }));
        Assert.Null(PortalConsulta.EscolherChave(new[] { Primeira, Segunda }, new[] { new string('0', 44) }));
    }

    [Fact]
    public void Nao_vincula_xml_de_outra_chave()
    {
        Assert.False(PortalConsulta.ChaveConfere(Primeira, Segunda));
        Assert.False(PortalConsulta.ChaveConfere(Primeira, new string('a', 44)));
        Assert.True(PortalConsulta.ChaveConfere(Primeira, Primeira));
    }

    [Theory]
    [InlineData("https://www.nfe.fazenda.gov.br/portal/consulta.aspx", true)]
    [InlineData("https://www.cte.fazenda.gov.br/portal/principal.aspx", true)]
    [InlineData("http://www.nfe.fazenda.gov.br/portal", false)]
    [InlineData("https://www.nfe.fazenda.gov.br.invalid/portal", false)]
    [InlineData("https://www.nfe.fazenda.gov.br@exemplo.invalid/portal", false)]
    public void Reconhece_apenas_o_portal_oficial(string endereco, bool esperado) =>
        Assert.Equal(esperado, PortalConsulta.EnderecoOficial(endereco));
}
