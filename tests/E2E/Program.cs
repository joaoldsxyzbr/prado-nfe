using System.IO.Compression;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using PradoNFe.Models;
using PradoNFe.Services;

// ============================================================
// Bateria de testes E2E — Prado NFe (core services)
// Autocontida: gera o certificado de teste em runtime.
// Roda multiplataforma e no CI (dotnet run).
// ============================================================

int passed = 0, failed = 0;
void Check(bool cond, string name)
{
    if (cond) { passed++; Console.WriteLine($"  PASS  {name}"); }
    else { failed++; Console.WriteLine($"  FAIL  {name}"); Environment.ExitCode = 1; }
}
void Section(string title) => Console.WriteLine($"\n── {title} ──");

// ---- Gera certificado de teste autoassinado em runtime ----
X509Certificate2 GerarCertificadoTeste(string senha)
{
    using var rsa = RSA.Create(2048);
    var req = new CertificateRequest(
        "CN=EMPRESA TESTE LTDA:12345678000190, O=EMPRESA TESTE LTDA, S=SP, C=BR",
        rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    var cert = req.CreateSelfSigned(
        DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(1));
    // exporta e reimporta com senha para ter a chave privada exportável
    var pfxBytes = cert.Export(X509ContentType.Pfx, senha);
    return new X509Certificate2(pfxBytes, senha,
        X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
}

var senha = "senha123";
var cert = GerarCertificadoTeste(senha);
var pfxPath = Path.Combine(Path.GetTempPath(), "prado_e2e_teste.pfx");
File.WriteAllBytes(pfxPath, cert.Export(X509ContentType.Pfx, senha));

var xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "nfe_exemplo.xml"));

// ------------------------------------------------------------
Section("1. Parse do XML da NFe");
var nfe = NfeParser.Parse(xml);
Check(nfe.Numero == "123", "numero");
Check(nfe.Serie == "1", "serie");
Check(nfe.ChaveAcesso == "35240512345678000190550010000001231000012345", "chave de acesso");
Check(nfe.ChaveAcesso.Length == 44, "chave tem 44 digitos");
Check(nfe.Emitente.Cnpj == "12345678000190", "CNPJ emitente");
Check(nfe.Emitente.Nome == "EMPRESA EXEMPLO LTDA", "nome emitente");
Check(nfe.Destinatario.Cnpj == "98765432000111", "CNPJ destinatario");
Check(nfe.Totais.ValorNf == "100.00", "valor total NF");
Check(nfe.Totais.ValorIcms == "18.00", "valor ICMS");
Check(nfe.Itens.Count == 1, "quantidade de itens");
Check(nfe.Itens[0].Ncm == "12345678", "NCM do item");

// ------------------------------------------------------------
Section("2. Render do DANFE em HTML");
var html = DanfeRenderer.Render(nfe);
Check(html.Contains("DANFE"), "HTML contem DANFE");
Check(html.Contains("EMPRESA EXEMPLO LTDA"), "HTML contem emitente");
Check(html.Contains("CLIENTE EXEMPLO SA"), "HTML contem destinatario");
Check(html.Contains("PRODUTO EXEMPLO"), "HTML contem produto");
Check(html.Contains("12.345.678/0001-90"), "HTML contem CNPJ formatado");

// ------------------------------------------------------------
Section("3. Geracao de PDF do DANFE");
var pdfBytes = PdfGenerator.GenerateDanfePdf(nfe);
Check(pdfBytes.Length > 500, "PDF tem tamanho razoavel");
var pdfText = Encoding.ASCII.GetString(pdfBytes);
Check(pdfText.StartsWith("%PDF-1.4"), "PDF comeca com %PDF-1.4");
Check(pdfText.Contains("%%EOF"), "PDF termina com %%EOF");
Check(pdfText.Contains("xref"), "PDF tem tabela xref");
Check(pdfText.Contains("/Type /Catalog"), "PDF tem catalogo");

// ------------------------------------------------------------
Section("4. Certificado digital (.pfx)");
var certInfo = CertService.ReadPfx(pfxPath, senha);
Check(certInfo.Cnpj == "12345678000190", "CNPJ extraido do certificado");
Check(certInfo.Nome.Contains("EMPRESA TESTE"), "nome do certificado");
Check(certInfo.Valid, "certificado dentro da validade");
Check(cert.HasPrivateKey, "certificado tem chave privada");
bool senhaErradaFalhou = false;
try { CertService.ReadPfx(pfxPath, "senhaerrada"); } catch { senhaErradaFalhou = true; }
Check(senhaErradaFalhou, "senha errada e rejeitada");

// ------------------------------------------------------------
Section("5. Assinatura XML-DSig (SignedXml)");
var xmlParaAssinar = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
    $"<NFe xmlns=\"http://www.portalfiscal.inf.br/nfe\">" +
    $"<infNFe Id=\"NFe{nfe.ChaveAcesso}\" versao=\"4.00\">" +
    $"<ide><nNF>{nfe.Numero}</nNF></ide>" +
    $"<emit><CNPJ>{nfe.Emitente.Cnpj}</CNPJ><xNome>{nfe.Emitente.Nome}</xNome></emit>" +
    $"</infNFe></NFe>";

var signedDoc = XmlSigner.SignEnveloped(xmlParaAssinar, cert, $"#NFe{nfe.ChaveAcesso}", "infNFe");
var signedXml = signedDoc.OuterXml;
Check(signedXml.Contains("Signature"), "XML assinado contem <Signature>");
Check(signedXml.Contains("SignatureValue"), "XML assinado contem SignatureValue");
Check(signedXml.Contains("X509Certificate"), "XML assinado contem o certificado (KeyInfo)");
Check(XmlSigner.Verify(signedXml), "assinatura XML-DSig verifica com sucesso");
var adulterado = signedXml.Replace("<nNF>123</nNF>", "<nNF>999</nNF>");
Check(!XmlSigner.Verify(adulterado), "XML adulterado invalida a assinatura");

// ------------------------------------------------------------
Section("6. SefazClient (SOAP + mTLS) — com mock");
var envelope = SefazClient.BuildEnvelope("12345678000190", "000000000000001");
Check(envelope.Contains("nfeDistDFeInteresse"), "envelope contem nfeDistDFeInteresse");
Check(envelope.Contains("<CNPJ>12345678000190</CNPJ>"), "envelope contem o CNPJ");
Check(envelope.Contains("soap12:Envelope"), "envelope e SOAP 1.2");

var conteudoNfe = Encoding.UTF8.GetBytes(xml);
byte[] gzipBytes;
using (var ms = new MemoryStream())
{
    using (var gz = new GZipStream(ms, CompressionMode.Compress, true))
        gz.Write(conteudoNfe, 0, conteudoNfe.Length);
    gzipBytes = ms.ToArray();
}
var b64 = Convert.ToBase64String(gzipBytes);
var soapFake = $"<soap:Envelope xmlns:soap=\"http://www.w3.org/2003/05/soap-envelope\"><soap:Body>" +
    $"<nfeResult><retDistDFeInt><docZip NSU=\"1\">{b64}</docZip></retDistDFeInt></nfeResult>" +
    $"</soap:Body></soap:Envelope>";
var docs = SefazClient.ExtractDocuments(soapFake);
Check(docs.Count == 1, "extrai 1 docZip da resposta");
Check(docs.Count == 1 && Encoding.UTF8.GetString(docs[0]) == xml, "docZip descompactado equivale ao XML original");

// ------------------------------------------------------------
Section("7. Storage local");
var storage = new XmlStorage(Path.Combine(Path.GetTempPath(), "prado_e2e_storage"));
storage.SaveXml("teste.xml", xml);
Check(storage.Exists("teste.xml"), "storage salvou");
Check(storage.ListXmls().Contains("teste.xml"), "storage lista");
Check(storage.ReadXml("teste.xml") == xml, "storage le conteudo identico");
storage.SaveXml("../../evil.xml", "x"); // path traversal
Check(!File.Exists(Path.Combine(Path.GetTempPath(), "evil.xml")), "path traversal bloqueado");
storage.DeleteXml("teste.xml");
Check(!storage.Exists("teste.xml"), "storage deleta");

// ------------------------------------------------------------
Section("8. FLUXO E2E INTEGRADO");
var nfe2 = NfeParser.Parse(xml);
var html2 = DanfeRenderer.Render(nfe2);
var pdf2 = PdfGenerator.GenerateDanfePdf(nfe2);
var signed2 = XmlSigner.SignEnveloped(xmlParaAssinar, cert, $"#NFe{nfe2.ChaveAcesso}", "infNFe").OuterXml;
Check(nfe2.Numero == "123", "E2E parse ok");
Check(html2.Length > 1000, "E2E DANFE html gerado");
Check(pdf2.Length > 500 && Encoding.ASCII.GetString(pdf2).StartsWith("%PDF"), "E2E PDF gerado");
Check(signed2.Contains("SignatureValue"), "E2E XML assinado");
Check(XmlSigner.Verify(signed2), "E2E assinatura verificada");
Check(docs.Count == 1, "E2E SEFAZ mock integra");

// ------------------------------------------------------------
Section("RESULTADO");
Console.WriteLine($"  {passed} passaram, {failed} falharam");
Console.WriteLine(failed == 0 ? "  >>> BATERIA E2E: TUDO VERDE <<<" : "  >>> BATERIA E2E: FALHAS <<<");

// limpeza
try { File.Delete(pfxPath); } catch { }
