using System.Diagnostics;
using PradoNFe.Core;
using Xunit.Abstractions;

namespace PradoNFe.Tests;

public sealed class BuscaLocalBenchmark(ITestOutputHelper output)
{
    [Fact]
    public void MedeParidadeEm4000Xmls()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "prado-bench-" + Guid.NewGuid().ToString("N"));
        string[] empresas = ["12345678000195", "12345678000276", "12345678000357", "12345678000438"];
        string[] tipos = ["NFe", "CTe"];
        var chaves = new List<string>();
        var arm = new Armazenamento(raiz);
        try
        {
            for (var i = 0; i < 3999; i++)
            {
                var ano = 18 + i / 480;
                var mes = 1 + (i / 8) % 12;
                var tipo = tipos[(i / 4) % 2];
                var mod = tipo == "CTe" ? "57" : "55";
                var chave = $"35{ano:D2}{mes:D2}11222333000181{mod}001{i:D9}100001234";
                chaves.Add(chave + (i % 10));
                var pasta = Path.Combine(raiz, empresas[i % 4], tipo, $"20{ano:D2}-{mes:D2}");
                if (i % 7 == 0) pasta = Path.Combine(raiz, empresas[i % 4], "CTe", "deslocado");
                Directory.CreateDirectory(pasta);
                File.WriteAllText(Path.Combine(pasta, chaves[^1] + ".xml"), "<teste/>");
            }
            var dup = Path.Combine(raiz, empresas[^1], "CTe", "deslocado");
            Directory.CreateDirectory(dup);
            File.WriteAllText(Path.Combine(dup, chaves[0] + ".xml"), "<duplicado/>");

            // Referência: mesma busca da tela, na ordem atual de empresas, tipos e diretórios.
            List<string?> Original(string[] termos, CancellationToken ct = default)
                => termos.TakeWhile(_ => !ct.IsCancellationRequested)
                    .Select(c => empresas.Select(e => arm.ProcurarCompleto(e, c)).FirstOrDefault(p => p is not null)).ToList();

            // Candidato: cache temporário e preguiçoso apenas dos diretórios observados.
            // Continua conferindo File.Exists e a ordem original; não lê nem modifica XMLs.
            List<string?> Candidato(string[] termos, CancellationToken ct = default)
            {
                if (termos.Length == 1) return Original(termos, ct);
                var dirs = new Dictionary<string, string[]>();
                var resultado = new List<string?>();
                foreach (var chave in termos)
                {
                    if (ct.IsCancellationRequested) break;
                    string? achado = null;
                    foreach (var cnpj in empresas)
                    {
                        foreach (var tipo in tipos)
                        {
                            if (ct.IsCancellationRequested) return resultado;
                            var dir = Path.Combine(raiz, cnpj, tipo);
                            if (!dirs.TryGetValue(dir, out var meses))
                                dirs[dir] = meses = Directory.Exists(dir) ? Directory.GetDirectories(dir) : [];
                            foreach (var mes in meses)
                            {
                                var arq = Path.Combine(mes, chave + ".xml");
                                if (File.Exists(arq)) { achado = arq; break; }
                            }
                            if (achado is not null) break;
                        }
                        if (achado is not null) break;
                    }
                    resultado.Add(achado);
                }
                return resultado;
            }
            // Candidato 2: índice pontual só das chaves pedidas, na mesma ordem de preferência.
            // Não lê XML e conserva File.Exists na grafia que a busca atual espera.
            List<string?> Indexado(string[] termos, CancellationToken ct = default)
            {
                if (termos.Length == 1) return Original(termos, ct);
                if (ct.IsCancellationRequested) return [];
                var pendentes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var chave in termos) pendentes.TryAdd(chave + ".xml", chave);
                var achados = new Dictionary<string, string>();
                foreach (var cnpj in empresas)
                    foreach (var tipo in tipos)
                    {
                        if (pendentes.Count == 0 || ct.IsCancellationRequested) break;
                        var dir = Path.Combine(raiz, cnpj, tipo);
                        if (!Directory.Exists(dir)) continue;
                        foreach (var mes in Directory.EnumerateDirectories(dir))
                        {
                            if (pendentes.Count == 0 || ct.IsCancellationRequested) break;
                            foreach (var arquivo in Directory.EnumerateFiles(mes))
                            {
                                if (ct.IsCancellationRequested) return [];
                                var nome = Path.GetFileName(arquivo);
                                if (!pendentes.TryGetValue(nome, out var chave)) continue;
                                var caminho = Path.Combine(mes, chave + ".xml");
                                if (!File.Exists(caminho)) continue;
                                achados.Add(chave, caminho);
                                pendentes.Remove(nome);
                            }
                        }
                    }
                if (ct.IsCancellationRequested) return [];
                return termos.Select(chave => achados.GetValueOrDefault(chave)).ToList();
            }

            string[] pequeno = [chaves[0]];
            var grande = Enumerable.Range(0, 249).Select(i => chaves[(i * 197) % chaves.Count]).Append(new string('9', 44)).ToArray();
            Assert.Equal(250, grande.Length);
            Assert.Contains("deslocado", Original(pequeno)[0]);
            Assert.Contains(empresas[0], Original(pequeno)[0]);
            Assert.Null(Original(grande)[^1]);
            using var cancelado = new CancellationTokenSource();
            cancelado.Cancel();
            Assert.Empty(Candidato(grande, cancelado.Token));
            Assert.Empty(Indexado(grande, cancelado.Token));
            foreach (var lote in new[] { pequeno, grande })
            {
                Assert.Equal(Original(lote), Candidato(lote));
                Assert.Equal(Original(lote), Indexado(lote));
                static double Tempo(Action busca)
                {
                    var t = Stopwatch.StartNew();
                    busca();
                    return t.Elapsed.TotalMilliseconds;
                }
                var antes = new List<double>();
                var depois = new List<double>();
                var indexado = new List<double>();
                for (var n = 0; n < 7; n++)
                {
                    if (n % 2 == 0) antes.Add(Tempo(() => Original(lote)));
                    depois.Add(Tempo(() => Candidato(lote)));
                    indexado.Add(Tempo(() => Indexado(lote)));
                    if (n % 2 != 0) antes.Add(Tempo(() => Original(lote)));
                }
                output.WriteLine($"4000 XMLs; {lote.Length} chaves; mediana original {antes.Order().ElementAt(3):F3} ms, cache {depois.Order().ElementAt(3):F3} ms, índice {indexado.Order().ElementAt(3):F3} ms");
            }
        }
        finally { Directory.Delete(raiz, true); }
    }
}
