using System.Text.Json;

namespace PradoNFe.App;

/// <summary>Preferências do usuário, em %APPDATA%\PradoNFe\config.json (o .exe pode ficar em qualquer pasta).</summary>
public sealed class Configuracao
{
    /// <summary>Versão do formato. A v0.0.1 gravava NF-e/CT-e/ciência desmarcados por engano ao abrir.</summary>
    public int Versao { get; set; }
    public string? Pasta { get; set; }
    public string? Thumbprint { get; set; }
    public int CodigoUf { get; set; } = 35;
    public string? CnpjManual { get; set; }
    public bool BaixarNFe { get; set; } = true;
    public bool BaixarCTe { get; set; } = true;
    public bool CienciaAutomatica { get; set; } = true;
    public bool Automatico { get; set; }
    public bool ValidarCertificadoServidor { get; set; } = true;
    public bool Escuro { get; set; }

    static string Arquivo => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PradoNFe", "config.json");

    public static Configuracao Carregar()
    {
        try
        {
            if (File.Exists(Arquivo))
            {
                var c = JsonSerializer.Deserialize<Configuracao>(File.ReadAllText(Arquivo)) ?? new();
                if (c.Versao < 2)
                {
                    c.BaixarNFe = c.BaixarCTe = c.CienciaAutomatica = true;
                    c.Versao = 2;
                }
                return c;
            }
        }
        catch { /* config corrompida: começa do zero */ }
        return new();
    }

    public void Salvar()
    {
        Versao = 2;
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static readonly (int Codigo, string Sigla)[] Ufs =
    {
        (12,"AC"),(27,"AL"),(16,"AP"),(13,"AM"),(29,"BA"),(23,"CE"),(53,"DF"),(32,"ES"),(52,"GO"),
        (21,"MA"),(51,"MT"),(50,"MS"),(31,"MG"),(15,"PA"),(25,"PB"),(41,"PR"),(26,"PE"),(22,"PI"),
        (33,"RJ"),(24,"RN"),(43,"RS"),(11,"RO"),(14,"RR"),(42,"SC"),(35,"SP"),(28,"SE"),(17,"TO"),
    };
}
