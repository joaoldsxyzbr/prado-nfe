using PradoNFe.Core;

namespace PradoNFe.Tests;

public class ChavesAlfanumericasTests
{
    const string Alpha = "35261212ABC34501DE35550010000012341000012340";
    const string Cpf = "35261200012345678909550010000012341000012342";

    [Theory]
    [InlineData(Alpha, true)]
    [InlineData(Cpf, true)]
    [InlineData("35261212ABC34501DE35550010000012341000012341", false)]
    [InlineData("A5261212ABC34501DE35550010000012341000012340", false)]
    [InlineData("35261212ABC34501DE3A550010000012341000012340", false)]
    [InlineData("３5261212ABC34501DE35550010000012341000012340", false)]
    public void ValidaPosicoesEDigito(string chave, bool esperada)
        => Assert.Equal(esperada, Chaves.Valida(chave));

    [Fact]
    public void ExtraiChaveFormatadaECpfDeUmaPlanilhaSemDuplicar()
    {
        var formatada = string.Join(" ", Alpha.Chunk(4).Select(c => new string(c))).ToLowerInvariant();
        Assert.Equal(new[] { Alpha, Cpf }, Chaves.Extrair($"Chave: {formatada};{Cpf}\n{Alpha}"));
    }

    [Fact]
    public void ExtraiIdDoXmlComPrefixoFiscalSemAceitarPalavraMaisLonga()
    {
        Assert.Equal(new[] { Alpha, Cpf }, Chaves.Extrair($"Id=\"NFe{Alpha}\";NFe{Cpf}"));
        Assert.Empty(Chaves.Extrair($"ANFe{Alpha}"));
    }

    [Fact]
    public void NaoExtraiSubsequenciaDeTokenAlfanumericoMaior()
        => Assert.Empty(Chaves.Extrair($"Z{Alpha}X"));

    [Theory]
    [InlineData(Alpha, "CNPJ", "12ABC34501DE35")]
    [InlineData(Cpf, "CPF", "12345678909")]
    public void LeChaveEDocumentoDoEmitenteSemPerderLetrasOuCpf(string chave, string tag, string emitente)
    {
        var info = InfoXml.Ler($"<NFe><infNFe Id='NFe{chave}'><emit><{tag}>{emitente}</{tag}></emit></infNFe></NFe>");
        Assert.Equal(chave, info.Chave);
        Assert.Equal(emitente, info.CnpjEmitente);
    }
}
