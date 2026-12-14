using PradoNFe.Core;
namespace PradoNFe.Tests;

public sealed class PortalDownloadTests
{
    const string Pagina = "https://www.nfe.fazenda.gov.br/portal/consultaCompleta.aspx";

    [Fact]
    public void Aceita_so_aviso_exato_da_tentativa_atual()
    {
        var m = PortalDownload.Aviso;
        Assert.True(PortalDownload.Confirma(true, true, true, Pagina, Pagina, " \n" + m.Replace("Clique", "\nClique") + " "));
        Assert.False(PortalDownload.Confirma(false, true, true, Pagina, Pagina, m));
        Assert.False(PortalDownload.Confirma(true, false, true, Pagina, Pagina, m));
        Assert.False(PortalDownload.Confirma(true, true, false, Pagina, Pagina, m));
        Assert.False(PortalDownload.Confirma(true, true, true, Pagina, Pagina + "?outro=1", m));
        Assert.False(PortalDownload.Confirma(true, true, true, Pagina, "https://outro.test/portal/consulta", m));
        Assert.False(PortalDownload.Confirma(true, true, true, Pagina, Pagina, m + " Enviar evento?"));
        Assert.False(PortalDownload.Origem("https://www.cte.fazenda.gov.br/portal/consulta"));
        Assert.False(PortalDownload.Origem("https://www.nfe.fazenda.gov.br.attacker.test/portal/consulta"));
    }
}
