using System.Text;
using PradoNFe.Core;

namespace PradoNFe.Tests;

public sealed class PortalDownloadsTests
{
    [Theory]
    [InlineData("NFe", "infNFe", "nfe", "dest")]
    [InlineData("NFe", "infNFe", "nfe", "autXML")]
    [InlineData("NFe", "infNFe", "nfe", "")]
    [InlineData("CTe", "infCte", "cte", "dest")]
    public void Baixa_em_pasta_unica_sem_classificar_filial(string nome, string inf, string ns, string papel)
    {
        var raiz = Path.Combine(Path.GetTempPath(), "prado-portal-" + Guid.NewGuid().ToString("N"));
        try
        {
            const string cnpj = "12345678000199";
            var chave = new string('1', 44);
            var dado = papel.Length == 0 ? "" : $"<{papel}><CNPJ>{cnpj}</CNPJ></{papel}>";
            var xml = $"<{nome} xmlns='http://www.portalfiscal.inf.br/{ns}'><{inf} Id='{nome}{chave}'>{dado}</{inf}></{nome}>";
            var bytes = Encoding.UTF8.GetBytes(xml);
            var arm = new Armazenamento(raiz);
            var copia = CopiaPortal.Ler(bytes, chave);
            var caminho = copia.Baixar(arm);
            Assert.Equal(Path.Combine(raiz, "Portal", chave + ".xml"), caminho);
            Assert.Equal(bytes, File.ReadAllBytes(caminho));
            Assert.True(CopiaPortal.CaminhoDeConferencia(caminho));
            Assert.Null(arm.ProcurarCompleto(cnpj, chave));
            Assert.Equal(caminho, copia.Baixar(arm));
            Assert.Single(Directory.EnumerateFiles(Path.Combine(raiz, "Portal")));
            Assert.Throws<InvalidDataException>(() => CopiaPortal.Ler(bytes, new string('9', 44)));
        }
        finally { Directory.Delete(raiz, true); }
    }
}
