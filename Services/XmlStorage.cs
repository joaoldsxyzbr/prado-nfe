namespace PradoNFe.Services;

public class XmlStorage
{
    private readonly string _dir;

    public XmlStorage(string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(_dir);
    }

    public string Dir => _dir;

    public List<string> ListXmls()
    {
        if (!Directory.Exists(_dir)) return new List<string>();
        return Directory.GetFiles(_dir, "*.xml")
            .Select(Path.GetFileName)
            .Where(n => n != null)
            .Cast<string>()
            .OrderBy(n => n)
            .ToList();
    }

    public string ReadXml(string name)
    {
        var path = SafePath(name);
        return File.ReadAllText(path);
    }

    public void SaveXml(string name, string content)
    {
        var path = SafePath(name);
        File.WriteAllText(path, content);
    }

    public void SaveBytes(string name, byte[] content)
    {
        var path = SafePath(name);
        File.WriteAllBytes(path, content);
    }

    public void DeleteXml(string name)
    {
        var path = SafePath(name);
        if (File.Exists(path)) File.Delete(path);
    }

    public bool Exists(string name) => File.Exists(SafePath(name));

    // Previne path traversal: só permite nome de arquivo simples dentro do dir
    private string SafePath(string name)
    {
        var safeName = Path.GetFileName(name); // remove qualquer diretório
        return Path.Combine(_dir, safeName);
    }
}
