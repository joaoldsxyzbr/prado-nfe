using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;

namespace PradoNFe.Services;

public static class XmlSigner
{
    /// <summary>
    /// Assina um elemento XML (ex: infNFe) com o certificado digital, gerando
    /// uma assinatura XML-DSig enveloped (enveloped-signature) com RSA-SHA1,
    /// no padrão usado pela NFe brasileira.
    /// </summary>
    public static XmlDocument SignEnveloped(
        string xmlContent,
        X509Certificate2 cert,
        string referenceUri,
        string elementLocalName)
    {
        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.LoadXml(xmlContent);

        // Localiza o elemento a assinar (ex: infNFe) pelo nome local (ignora namespace)
        XmlElement? target = null;
        foreach (XmlElement el in doc.GetElementsByTagName("*"))
        {
            if (el.LocalName == elementLocalName) { target = el; break; }
        }
        if (target == null)
            throw new InvalidOperationException($"Elemento '{elementLocalName}' nao encontrado no XML.");

        // Chave privada RSA do certificado
        using var rsa = cert.GetRSAPrivateKey()
            ?? throw new InvalidOperationException("Certificado sem chave privada RSA.");

        var signedXml = new SignedXml(doc)
        {
            SigningKey = rsa,
            SignedInfo = { SignatureMethod = SignedXml.XmlDsigRSASHA1Url }
        };

        // Reference enveloped com transform enveloped-signature + c14n
        var reference = new Reference
        {
            Uri = referenceUri, // ex: "#NFe35240..."
            DigestMethod = SignedXml.XmlDsigSHA1Url,
        };
        reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        reference.AddTransform(new XmlDsigC14NTransform());
        signedXml.AddReference(reference);

        // KeyInfo com o certificado X509
        var keyInfo = new KeyInfo();
        keyInfo.AddClause(new KeyInfoX509Data(cert));
        signedXml.KeyInfo = keyInfo;

        signedXml.ComputeSignature();
        XmlElement signature = signedXml.GetXml();

        // Importa a assinatura para o documento e anexa ao elemento alvo
        XmlElement imported = (XmlElement)doc.ImportNode(signature, true);
        target.AppendChild(imported);

        return doc;
    }

    /// <summary>Verifica se a assinatura enveloped de um XML é válida.</summary>
    public static bool Verify(string signedXmlContent)
    {
        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.LoadXml(signedXmlContent);

        var nsMgr = new XmlNamespaceManager(doc.NameTable);
        nsMgr.AddNamespace("ds", SignedXml.XmlDsigNamespaceUrl);

        var sigNode = doc.SelectSingleNode("//ds:Signature", nsMgr) as XmlElement;
        if (sigNode == null) return false;

        var signedXml = new SignedXml(doc);
        signedXml.LoadXml(sigNode);
        return signedXml.CheckSignature();
    }
}
