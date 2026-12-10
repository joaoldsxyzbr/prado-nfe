using DFe.Classes.Entidades;
using NFe.Classes.Servicos.Tipos;
using NFe.Utils.Enderecos;
using PradoNFe.Sefaz;

namespace PradoNFe.Tests;

/// <summary>
/// Garante que a configuração passada à biblioteca resolve os endereços certos do Ambiente Nacional.
/// (A v0.0.2 falhava com "versão . não disponível para a UF SP".)
/// </summary>
public class ConfigSefazTests
{
    [Theory]
    [InlineData(35)] [InlineData(41)] [InlineData(43)] [InlineData(31)] [InlineData(29)]
    public void NFe_distribuicao_e_manifestacao_apontam_para_o_Ambiente_Nacional(int uf)
    {
        var cfg = ZeusSefazGateway.CriarConfigNFe(uf, "00");
        Assert.Equal("https://www1.nfe.fazenda.gov.br/NFeDistribuicaoDFe/NFeDistribuicaoDFe.asmx",
            Enderecador.ObterUrlServico(ServicoNFe.NFeDistribuicaoDFe, cfg));
        Assert.Equal("https://www.nfe.fazenda.gov.br/NFeRecepcaoEvento4/NFeRecepcaoEvento4.asmx",
            Enderecador.ObterUrlServico(ServicoNFe.RecepcaoEventoManifestacaoDestinatario, cfg));
    }

    [Fact]
    public void Assinatura_continua_RSA_SHA1()
    {
        var cfg = ZeusSefazGateway.CriarConfigNFe(35, "00");
        Assert.Equal("http://www.w3.org/2000/09/xmldsig#rsa-sha1", cfg.Certificado.SignatureMethodSignedXml);
        Assert.Equal("http://www.w3.org/2000/09/xmldsig#sha1", cfg.Certificado.DigestMethodReference);
    }

    [Theory]
    [InlineData(35)] [InlineData(41)] [InlineData(43)]
    public void CTe_distribuicao_aponta_para_o_Ambiente_Nacional(int uf)
    {
        var cfg = ZeusSefazGateway.CriarConfigCTe(uf);
        var url = CTe.Servicos.Enderecos.Helpers.UrlHelper.ObterUrlServico(cfg).CTeDistribuicaoDFe;
        Assert.Equal("https://www1.cte.fazenda.gov.br/CTeDistribuicaoDFe/CTeDistribuicaoDFe.asmx", url);
    }
}
