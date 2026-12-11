using System.Text;
using PradoNFe.Core;

namespace PradoNFe.Tests;

public sealed class PortalIntegridadeTests : IDisposable
{
    const string Chave = "35261211222333000181550010000012341000012349";
    const string Outra = "35261211222333000181550010000012351000012354";
    const string Loja = "12345678000195";
    const string Matriz = "12345678000276";
    readonly string _dir = Path.Combine(Path.GetTempPath(), "portal-integridade-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    static string Nota(string pessoas, string chave = Chave) =>
        $"<nfeProc xmlns=\"http://www.portalfiscal.inf.br/nfe\"><NFe><infNFe Id=\"NFe{chave}\"><ide><dhEmi>2026-12-10T09:00:00-03:00</dhEmi></ide>{pessoas}</infNFe></NFe><Signature>não verificada</Signature></nfeProc>";
    static byte[] Bytes(string xml) => Encoding.UTF8.GetBytes(xml);

    [Fact]
    public void Roteia_pelo_destinatario_da_nota_e_nao_pelo_emitente_ou_texto_livre()
    {
        var doc = CopiaPortal.Ler(Bytes(Nota($"<emit><CNPJ>{Matriz}</CNPJ></emit><dest><CNPJ>{Loja}</CNPJ></dest><infAdic><CNPJ>{Matriz}</CNPJ></infAdic>")), Chave);
        Assert.Equal(new[] { Loja }, doc.Candidatas(new[] { Matriz, Loja }));
    }

    [Fact]
    public void Para_varias_ou_nenhuma_candidata_nao_adivinha_filial()
    {
        var ambigua = CopiaPortal.Ler(Bytes(Nota($"<dest><CNPJ>{Loja}</CNPJ></dest><autXML><CNPJ>{Matriz}</CNPJ></autXML>")), Chave);
        Assert.Equal(2, ambigua.Candidatas(new[] { Loja, Matriz }).Count);
        var sem = CopiaPortal.Ler(Bytes(Nota($"<emit><CNPJ>{Matriz}</CNPJ></emit>")), Chave);
        Assert.Empty(sem.Candidatas(new[] { Loja }));
    }

    [Fact]
    public void Rejeita_HTML_e_download_com_chave_diferente()
    {
        Assert.Throws<InvalidDataException>(() => CopiaPortal.Ler(Bytes("<html/>"), Chave));
        Assert.Throws<InvalidDataException>(() => CopiaPortal.Ler(Bytes(Nota("", Outra)), Chave));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Copia_e_original_coexistem_sem_liberar_a_copia_para_consulta_fiscal(bool originalPrimeiro)
    {
        var arm = new Armazenamento(_dir);
        var portal = Bytes(Nota($"<dest><CNPJ>{Loja}</CNPJ></dest>"));
        var original = Nota($"<dest><CNPJ>{Loja}</CNPJ></dest><infAdic>original</infAdic>");
        DocSalvo? fiscal = null;
        if (originalPrimeiro) fiscal = arm.Salvar(Loja, TipoDoc.NFe, new(1, "procNFe", original));
        var copia = CopiaPortal.Ler(portal, Chave).Salvar(arm, Loja);
        if (!originalPrimeiro)
        {
            Assert.Null(arm.ProcurarCompleto(Loja, Chave));
            fiscal = arm.Salvar(Loja, TipoDoc.NFe, new(1, "procNFe", original));
        }
        Assert.NotEqual(fiscal!.Caminho, copia);
        Assert.Equal(portal, File.ReadAllBytes(copia));
        Assert.Equal(original, File.ReadAllText(arm.ProcurarCompleto(Loja, Chave)!));
    }

    [Fact]
    public void Copia_legada_marcada_nao_bloqueia_original_nem_e_movida()
    {
        var arm = new Armazenamento(_dir);
        var legado = arm.Salvar(Loja, TipoDoc.NFe, new(1, "procNFe", Nota("<infAdic>legado</infAdic>")));
        Directory.CreateDirectory(arm.PastaInterna);
        File.WriteAllText(Path.Combine(arm.PastaInterna, "portal.txt"), Chave);
        var antes = File.ReadAllBytes(legado.Caminho);
        // Simula abrir a versão nova com o acervo e o marcador já gravados pela versão antiga.
        arm = new Armazenamento(_dir);
        Assert.Null(arm.ProcurarCompleto(Loja, Chave));
        var fiscal = arm.Salvar(Loja, TipoDoc.NFe, new(2, "procNFe", Nota("<infAdic>original</infAdic>")));
        Assert.NotEqual(legado.Caminho, fiscal.Caminho);
        Assert.Equal(antes, File.ReadAllBytes(legado.Caminho));
        Assert.Equal(fiscal.Caminho, arm.ProcurarCompleto(Loja, Chave));
    }
}
