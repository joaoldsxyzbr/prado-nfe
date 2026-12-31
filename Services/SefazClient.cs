using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml.Linq;

namespace PradoNFe.Services;

/// <summary>
/// Cliente SOAP para os webservices da SEFAZ (NFeDistribuicaoDFe),
/// com autenticação mútua (mTLS) via certificado digital A1.
///
/// A estrutura é testável via HttpMessageHandler fake (mock) — a chamada
/// real à SEFAZ exige certificado de produção e acesso à rede da SEFAZ.
/// </summary>
public class SefazClient
{
    private readonly X509Certificate2 _cert;
    private readonly HttpMessageHandler _handler;

    // Ambientes NFeDistribuicaoDFe
    public const string UrlHomologacao = "https://hom1.nfe.fazenda.gov.br/NFeDistribuicaoDFe/NFeDistribuicaoDFe.asmx";
    public const string UrlProducao = "https://www1.nfe.fazenda.gov.br/NFeDistribuicaoDFe/NFeDistribuicaoDFe.asmx";

    public SefazClient(X509Certificate2 cert, HttpMessageHandler? handler = null)
    {
        _cert = cert;
        _handler = handler ?? new HttpClientHandler
        {
            ClientCertificates = { cert },
        };
    }

    /// <summary>Monta o envelope SOAP de uma consulta NFeDistribuicaoDFe.</summary>
    public static string BuildEnvelope(string cnpj, string ultNsu)
    {
        return $"<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
               $"<soap12:Envelope xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" " +
               $"xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" " +
               $"xmlns:soap12=\"http://www.w3.org/2003/05/soap-envelope\">" +
               $"<soap12:Body>" +
               $"<nfeDistDFeInteresse xmlns=\"http://www.portalfiscal.inf.br/nfe/wsdl/NFeDistribuicaoDFe\">" +
               $"<distDFeIntensao versao=\"1.00\">" +
               $"<tpAmb>2</tpAmb>" +
               $"<cUFAutor>35</cUFAutor>" +
               $"<CNPJ>{cnpj}</CNPJ>" +
               $"<distNSU><ultNSU>{ultNsu}</ultNSU></distNSU>" +
               $"</distDFeIntensao>" +
               $"</nfeDistDFeInteresse>" +
               $"</soap12:Body>" +
               $"</soap12:Envelope>";
    }

    /// <summary>
    /// Consulta a SEFAZ e retorna os XMLs de NFe encontrados (descompactados).
    /// </summary>
    public async Task<List<byte[]>> ConsultarAsync(string cnpj, string ultNsu, string url, CancellationToken ct = default)
    {
        var envelope = BuildEnvelope(cnpj, ultNsu);
        using var http = new HttpClient(_handler);
        using var content = new StringContent(envelope, Encoding.UTF8, "application/soap+xml");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/soap+xml");
        content.Headers.Add("SOAPAction", "http://www.portalfiscal.inf.br/nfe/wsdl/NFeDistribuicaoDFe/nfeDistDFeInteresse");

        using var response = await http.PostAsync(url, content, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        response.EnsureSuccessStatusCode();

        return ExtractDocuments(body);
    }

    /// <summary>
    /// Extrai os documentos (docZIP) da resposta SOAP e descompacta (gzip).
    /// </summary>
    public static List<byte[]> ExtractDocuments(string soapResponse)
    {
        var result = new List<byte[]>();
        var doc = XDocument.Parse(soapResponse);

        foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "docZip"))
        {
            var b64 = el.Value.Trim();
            if (string.IsNullOrEmpty(b64)) continue;
            try
            {
                var compressed = Convert.FromBase64String(b64);
                using var input = new MemoryStream(compressed);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();
                gzip.CopyTo(output);
                result.Add(output.ToArray());
            }
            catch
            {
                // ignora docZip inválido
            }
        }
        return result;
    }
}
