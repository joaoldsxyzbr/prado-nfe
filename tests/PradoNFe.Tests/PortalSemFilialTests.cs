using System.Text;
using PradoNFe.Core;

namespace PradoNFe.Tests;

public sealed class PortalSemFilialTests
{
    const string A = "12345678000199", B = "12345678000299";
    static readonly string Chave = new('1', 44);
    static byte[] NFe(string papeis) => Encoding.UTF8.GetBytes(
        $"<NFe xmlns='http://www.portalfiscal.inf.br/nfe'><infNFe Id='NFe{Chave}'>{papeis}</infNFe></NFe>");

    [Fact]
    public void Destinatario_exato_prioritario_ao_autorizado_e_emitente()
    {
        var copia = CopiaPortal.Ler(NFe($"<emit><CNPJ>{B}</CNPJ></emit><dest><CNPJ>{A}</CNPJ></dest><autXML><CNPJ>{B}</CNPJ></autXML>"), Chave);
        Assert.Equal(A, copia.FilialDestinataria(new[] { A, B }));
        Assert.Null(copia.FilialDestinataria(new[] { B }));
        Assert.Null(copia.FilialDestinataria(Array.Empty<string>()));
    }

    [Fact]
    public void Nao_deduz_filial_por_autXML_emitente_ou_destinatario_ambiguo()
    {
        var sem = CopiaPortal.Ler(NFe($"<emit><CNPJ>{A}</CNPJ></emit><autXML><CNPJ>{B}</CNPJ></autXML>"), Chave);
        var ambiguo = CopiaPortal.Ler(NFe($"<dest><CNPJ>{A}</CNPJ></dest><dest><CNPJ>{B}</CNPJ></dest>"), Chave);
        Assert.Null(sem.FilialDestinataria(new[] { A, B }));
        Assert.Null(ambiguo.FilialDestinataria(new[] { A, B }));
        Assert.Null(ambiguo.FilialDestinataria(new[] { A }));
    }

    [Fact]
    public void CTe_sem_papel_seguro_fica_neutro_e_chave_divergente_e_rejeitada()
    {
        var cte = Encoding.UTF8.GetBytes($"<CTe xmlns='http://www.portalfiscal.inf.br/cte'><infCte Id='CTe{Chave}'><dest><CNPJ>{A}</CNPJ></dest></infCte></CTe>");
        Assert.Null(CopiaPortal.Ler(cte, Chave).FilialDestinataria(new[] { A }));
        Assert.Throws<InvalidDataException>(() => CopiaPortal.Ler(NFe(""), new string('9', 44)));
    }

    [Fact]
    public void Caixa_neutra_e_separada_por_tipo_e_nunca_entrega_xml_fiscal()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "prado-caixa-" + Guid.NewGuid().ToString("N"));
        try
        {
            var arm = new Armazenamento(raiz);
            var bytes = NFe("");
            var copia = CopiaPortal.Ler(bytes, Chave);
            var neutra = copia.SalvarSemFilial(arm);
            Assert.Equal(Path.Combine(raiz, CopiaPortal.CaixaSemFilial, "NFe", "sem-data", CopiaPortal.Pasta, Chave + ".xml"), neutra);
            Assert.True(CopiaPortal.CaminhoDeConferencia(neutra));
            Assert.Equal(bytes, File.ReadAllBytes(neutra));
            Assert.Equal(neutra, copia.SalvarSemFilial(arm));
            Assert.Null(arm.ProcurarCompleto(A, Chave));
            Assert.Null(arm.ProcurarCompleto(CopiaPortal.CaixaSemFilial, Chave));
            var filial = copia.Salvar(arm, A);
            Assert.True(CopiaPortal.CaminhoDeConferencia(filial));
            Assert.Null(arm.ProcurarCompleto(A, Chave));
        }
        finally { Directory.Delete(raiz, true); }
    }
}
