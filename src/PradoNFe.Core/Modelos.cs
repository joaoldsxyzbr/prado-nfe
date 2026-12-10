namespace PradoNFe.Core;

public enum TipoDoc { NFe, CTe }

public enum CategoriaDoc { Completo, Resumo, Evento, Outro }

/// <summary>Um documento devolvido pela distribuição, já descompactado (XML original, intocado).</summary>
public sealed record DocDistribuido(long Nsu, string Schema, string Xml);

/// <summary>Resposta da SEFAZ a uma consulta de distribuição (distNSU ou consChNFe).</summary>
public sealed record RespostaDistribuicao(
    int CStat,
    string XMotivo,
    long UltNsu,
    long MaxNsu,
    IReadOnlyList<DocDistribuido> Documentos);

/// <summary>Resposta a um evento (ex.: Ciência da Operação). CStat é o do evento, não o do lote.</summary>
public sealed record RespostaEvento(int CStat, string XMotivo, string? XmlProcEvento);

/// <summary>
/// Fronteira com a SEFAZ. A implementação real (PradoNFe.Sefaz) usa a biblioteca ZeusFiscal
/// e o certificado do repositório do Windows; os testes usam um falso.
/// </summary>
public interface ISefazGateway
{
    RespostaDistribuicao DistribuicaoNFe(string cnpj, int codigoUf, long ultNsu);
    RespostaDistribuicao DistribuicaoCTe(string cnpj, int codigoUf, long ultNsu);
    RespostaDistribuicao ConsultaChaveNFe(string cnpj, int codigoUf, string chave);
    RespostaEvento CienciaDaOperacao(string cnpj, string chave);
}
