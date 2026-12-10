using System.Net;
using System.Security.Cryptography.X509Certificates;
using DFe.Classes.Entidades;
using DFe.Classes.Flags;
using DFe.Utils;
using NFe.Classes.Servicos.Tipos;
using NFe.Servicos;
using PradoNFe.Core;
using CteConfig = CTe.Classes.ConfiguracaoServico;
using NfeConfig = NFe.Utils.ConfiguracaoServico;

namespace PradoNFe.Sefaz;

/// <summary>
/// Implementação real da comunicação com a SEFAZ (Ambiente Nacional) via biblioteca ZeusFiscal.
/// O certificado é passado já aberto a partir do repositório do Windows: a chave privada nunca
/// é lida nem exportada; o Windows faz a autenticação TLS e a assinatura.
/// </summary>
public sealed class ZeusSefazGateway : ISefazGateway
{
    readonly X509Certificate2 _cert;
    readonly bool _validarServidor;
    readonly int _timeoutMs;

    public ZeusSefazGateway(X509Certificate2 certificado, bool validarCertificadoServidor = true, int timeoutMs = 60000)
    {
        _cert = certificado;
        _validarServidor = validarCertificadoServidor;
        _timeoutMs = timeoutMs;
    }

    NfeConfig ConfigNFe(int codigoUf) => new()
    {
        cUF = (Estado)codigoUf,
        tpAmb = TipoAmbiente.Producao,
        ModeloDocumento = DFe.Classes.Flags.ModeloDocumento.NFe,
        TimeOut = _timeoutMs,
        ProtocoloDeSeguranca = SecurityProtocolType.Tls12,
        ValidarSchemas = false,
        ValidarCertificadoDoServidor = _validarServidor,
        SalvarXmlServicos = false,
        UnZip = false, // descompactamos nós mesmos para gravar o XML original sem reprocessar
        Certificado = new ConfiguracaoCertificado { TipoCertificado = TipoCertificado.A1Repositorio, Serial = _cert.SerialNumber, ManterDadosEmCache = true },
    };

    public RespostaDistribuicao DistribuicaoNFe(string cnpj, int codigoUf, long ultNsu)
    {
        using var s = new ServicosNFe(ConfigNFe(codigoUf), _cert);
        var r = s.NfeDistDFeInteresse(codigoUf.ToString(), cnpj, ultNSU: ultNsu.ToString()).Retorno;
        return new RespostaDistribuicao(r.cStat, r.xMotivo, r.ultNSU, r.maxNSU,
            (r.loteDistDFeInt ?? Array.Empty<NFe.Classes.Servicos.DistribuicaoDFe.loteDistDFeInt>())
                .Select(d => new DocDistribuido(d.NSU, d.schema, Compressao.Unzip(d.XmlNfe))).ToList());
    }

    public RespostaDistribuicao ConsultaChaveNFe(string cnpj, int codigoUf, string chave)
    {
        using var s = new ServicosNFe(ConfigNFe(codigoUf), _cert);
        var r = s.NfeDistDFeInteresse(codigoUf.ToString(), cnpj, chNFE: chave).Retorno;
        return new RespostaDistribuicao(r.cStat, r.xMotivo, r.ultNSU, r.maxNSU,
            (r.loteDistDFeInt ?? Array.Empty<NFe.Classes.Servicos.DistribuicaoDFe.loteDistDFeInt>())
                .Select(d => new DocDistribuido(d.NSU, d.schema, Compressao.Unzip(d.XmlNfe))).ToList());
    }

    public RespostaEvento CienciaDaOperacao(string cnpj, string chave)
    {
        using var s = new ServicosNFe(ConfigNFe((int)Estado.AN), _cert);
        var r = s.RecepcaoEventoManifestacaoDestinatario(
            idlote: 1, sequenciaEvento: 1, chaveNFe: chave,
            nFeTipoEventoManifestacaoDestinatario: NFeTipoEvento.TeMdCienciaDaOperacao,
            cpfcnpj: cnpj);

        var ev = r.Retorno.retEvento?.FirstOrDefault()?.infEvento;
        return ev is not null
            ? new RespostaEvento(ev.cStat, ev.xMotivo, r.ProcEventosNFe?.FirstOrDefault() is { } p ? FuncoesXml.ClasseParaXmlString(p) : null)
            : new RespostaEvento(r.Retorno.cStat, r.Retorno.xMotivo, null);
    }

    public RespostaDistribuicao DistribuicaoCTe(string cnpj, int codigoUf, long ultNsu)
    {
        var cfg = new CteConfig
        {
            cUF = (Estado)codigoUf,
            tpAmb = TipoAmbiente.Producao,
            TimeOut = _timeoutMs,
            IsSalvarXml = false,
            IsValidaSchemas = false,
            UnZip = false,
        };
        var s = new CTe.Servicos.DistribuicaoDFe.ServicoCTeDistribuicaoDFe(cfg, _cert);
        var r = s.CTeDistDFeInteresse(codigoUf.ToString(), cnpj, ultNSU: ultNsu.ToString()).Retorno;
        return new RespostaDistribuicao(r.cStat, r.xMotivo, r.ultNSU, r.maxNSU,
            (r.loteDistDFeInt ?? Array.Empty<CTe.Classes.Servicos.DistribuicaoDFe.loteDistDFeInt>())
                .Select(d => new DocDistribuido(d.NSU, d.schema, Compressao.Unzip(d.XmlNfe))).ToList());
    }
}
