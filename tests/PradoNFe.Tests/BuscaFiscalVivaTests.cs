using PradoNFe.Core;

namespace PradoNFe.Tests;

public class BuscaFiscalVivaTests : IDisposable
{
    const string Cnpj = "12345678000195";
    const string Chave = "35261211222333000181550010000012341000012349";
    readonly string _raiz = Path.Combine(Path.GetTempPath(), "prado-fiscal-viva-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void PesquisaAnteriorSemResultadoNaoOcultaXmlCriadoNaMesmaInstancia()
    {
        var arm = new Armazenamento(_raiz);
        Assert.Null(arm.ProcurarCompleto(Cnpj, Chave));
        var arquivo = Gravar("NFe", "deslocado", "recém-criado");
        Assert.Equal(arquivo, arm.ProcurarCompleto(Cnpj, Chave));
    }

    [Fact]
    public void OriginalFiscalChegadoDepoisDaCopiaLegadaVenceSemAlterarCopia()
    {
        var arm = new Armazenamento(_raiz);
        Directory.CreateDirectory(arm.PastaInterna);
        File.WriteAllText(Path.Combine(arm.PastaInterna, "portal.txt"), Chave);
        var legado = Gravar("NFe", "2026-12", "cópia Portal");
        Assert.Null(arm.ProcurarCompleto(Cnpj, Chave));

        var xml = $"<NFe><infNFe Id='NFe{Chave}'><ide><dhEmi>2026-12-05T12:00:00-03:00</dhEmi></ide></infNFe></NFe>";
        var fiscal = arm.Salvar(Cnpj, TipoDoc.NFe, new DocDistribuido(1, "nfeProc", xml));
        Assert.Equal(Path.Combine(_raiz, Cnpj, "NFe", "2026-12", Armazenamento.PastaSefaz, Chave + ".xml"), fiscal.Caminho);
        Assert.Equal(fiscal.Caminho, arm.ProcurarCompleto(Cnpj, Chave));
        Assert.Equal(xml, File.ReadAllText(fiscal.Caminho));
        Assert.Equal("cópia Portal", File.ReadAllText(legado));
    }

    [Fact]
    public void ReleituraEncontraArquivoNovoEmTipoPrioritarioELeConteudoAtualizado()
    {
        var arm = new Armazenamento(_raiz);
        var anterior = Gravar("CTe", "2026-12", "antigo");
        Assert.Equal(anterior, arm.ProcurarCompleto(Cnpj, Chave));
        var novo = Gravar("NFe", "deslocado", "preferido");
        Assert.Equal(novo, arm.ProcurarCompleto(Cnpj, Chave));
        File.WriteAllText(novo, "conteúdo atualizado");
        Assert.Equal("conteúdo atualizado", File.ReadAllText(arm.ProcurarCompleto(Cnpj, Chave)!));
        File.Delete(novo);
        Assert.Equal(anterior, arm.ProcurarCompleto(Cnpj, Chave));
    }

    string Gravar(string tipo, string mes, string texto)
    {
        var pasta = Path.Combine(_raiz, Cnpj, tipo, mes);
        Directory.CreateDirectory(pasta);
        var caminho = Path.Combine(pasta, Chave + ".xml");
        File.WriteAllText(caminho, texto);
        return caminho;
    }

    public void Dispose() { if (Directory.Exists(_raiz)) Directory.Delete(_raiz, true); }
}
