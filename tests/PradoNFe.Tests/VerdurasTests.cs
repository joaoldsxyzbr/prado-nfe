using PradoNFe.Core;

namespace PradoNFe.Tests;

public class VerdurasTests
{
    readonly Verduras _v = Verduras.Padrao();

    [Theory]
    [InlineData("FERNANDO KLEIN", "fernando-klein")]
    [InlineData("Fernando Klein ME", "fernando-klein")]
    [InlineData("FERNANDO  KLEIN - EIRELI", "fernando-klein")]
    [InlineData("FERNANDO KLEIN 12345678000199", "fernando-klein")]
    [InlineData("Dionísio Koch", "dionisio")]
    [InlineData("DIONISIO", "dionisio")]
    public void Reconhece_fornecedor_pelo_nome(string nome, string id) =>
        Assert.Equal(id, _v.Fornecedor(nome, "99999999000199")?.Id);

    [Theory]
    [InlineData("FERNANDO KLEINERT")]
    [InlineData("SUPERMERCADO DIONISIO")]
    [InlineData("SOUZA CRUZ LTDA")]
    [InlineData("")]
    public void Nao_reconhece_outros_emitentes(string nome) => Assert.Null(_v.Fornecedor(nome, null));

    [Fact]
    public void Reconhece_fornecedor_pelo_documento_mesmo_com_outro_nome()
    {
        var v = new Verduras(
            new[] { new FornecedorVerdura("fk", "Fernando Klein", new[] { "FERNANDO KLEIN" }, new[] { "123.456.789-09" }) },
            Verduras.Padrao().Catalogo);
        Assert.Equal("fk", v.Fornecedor("NOME QUALQUER", "12345678909")?.Id);
    }

    [Theory]
    [InlineData("ALFACE CRESPA", "73457")]
    [InlineData("alface", "73457")]
    [InlineData("VERDURAS ALFACE AMERICANA", "30228")]
    [InlineData("ALFACE AMERICANA HIDROPONICA", "30228")]
    [InlineData("Alface Crespa Hidropônica Maço", "73457")]
    [InlineData("RÚCULA", "104111")]
    [InlineData("CEBOLINHA MC", "104106")]
    [InlineData("SALSA 200G", "104105")]
    [InlineData("COUVE FOLHA", "104107")]
    public void Mapeia_produto(string desc, string codigo) => Assert.Equal(codigo, _v.Produto(desc)?.Codigo);

    [Theory]
    [InlineData("CEBOLA ROXA")]       // começa com apelido, mas é outro produto
    [InlineData("ALFACE XYZ ESPECIAL")]
    [InlineData("TOMATE")]
    [InlineData("")]
    public void Nao_chuta_produto_duvidoso(string desc) => Assert.Null(_v.Produto(desc));

    [Fact]
    public void Resumo_conta_mapeados_e_nao_mapeados()
    {
        var r = _v.Mapear("FERNANDO KLEIN", null, new[] { ("1", "ALFACE"), ("2", "TOMATE"), ("3", "RUCULA") })!;
        Assert.Equal(3, r.Total);
        Assert.Equal(2, r.Mapeados);
        Assert.Equal(1, r.NaoMapeados);
        Assert.Null(_v.Mapear("OUTRO FORNECEDOR", null, new[] { ("1", "ALFACE") }));
    }

    [Fact]
    public void Catalogo_com_apelido_em_dois_codigos_e_recusado()
    {
        Assert.Throws<InvalidDataException>(() => new Verduras(
            Array.Empty<FornecedorVerdura>(),
            new[] { new ProdutoInterno("1", "ALFACE", new[] { "ALFACE" }), new ProdutoInterno("2", "ALFACE 2", new[] { "alface" }) }));
    }

    [Fact]
    public void Cria_arquivo_editavel_e_relê()
    {
        var dir = Path.Combine(Path.GetTempPath(), "verd-" + Guid.NewGuid().ToString("N"));
        try
        {
            var v1 = Verduras.Carregar(dir);
            Assert.True(File.Exists(Path.Combine(dir, "verduras.json")));
            var v2 = Verduras.Carregar(dir);
            Assert.Equal(v1.Catalogo.Count, v2.Catalogo.Count);
            Assert.Equal("73457", v2.Produto("ALFACE")?.Codigo);
        }
        finally { Directory.Delete(dir, true); }
    }
}
