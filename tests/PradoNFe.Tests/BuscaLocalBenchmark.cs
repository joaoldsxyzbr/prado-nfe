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

            // Índice apenas de topologia, nunca de conteúdo/caminho ausente.
            // Implementação em testes até haver evidência de ganho defensável.
            const string ChavePortal = "35181211222333000181550010099912341000012349";
            const string ChaveMovida = "35181211222333000181550010099912351000012347";
            Directory.CreateDirectory(arm.PastaInterna);
            File.WriteAllText(Path.Combine(arm.PastaInterna, "portal.txt"), ChavePortal);
            var mesLegado = Path.Combine(raiz, empresas[0], "NFe", "2018-01");
            var cesta = Path.Combine(mesLegado, Armazenamento.PastaSefaz);
            Directory.CreateDirectory(cesta);
            var legado = Path.Combine(mesLegado, ChavePortal + ".xml");
            File.WriteAllText(legado, "cópia Portal");
            var cte = Path.Combine(raiz, empresas[0], "CTe", "deslocado", ChaveMovida + ".xml");
            File.WriteAllText(cte, "antes");
            var marcacoes = Armazenamento.LerMarcacoesPortalLegado(raiz);
            List<string?> IndiceVivo(string[] termos, CancellationToken ct = default, Action<int>? antesDaChave = null)
            {
                if (termos.Length == 1) return Original(termos, ct);
                var dirs = new Dictionary<string, (DateTime Modificacao, string[] Meses)>();
                var resultado = new List<string?>();
                foreach (var chave in termos)
                {
                    if (ct.IsCancellationRequested) break;
                    antesDaChave?.Invoke(resultado.Count);
                    string? achado = null;
                    foreach (var cnpj in empresas)
                    {
                        foreach (var tipo in tipos)
                        {
                            if (ct.IsCancellationRequested) return resultado;
                            var dir = Path.Combine(raiz, cnpj, tipo);
                            if (!Directory.Exists(dir)) continue;
                            var marcacaoAntes = Directory.GetLastWriteTimeUtc(dir);
                            if (!dirs.TryGetValue(dir, out var indice) || indice.Modificacao != marcacaoAntes)
                            {
                                indice = (marcacaoAntes, Directory.GetDirectories(dir));
                                if (Directory.GetLastWriteTimeUtc(dir) == marcacaoAntes) dirs[dir] = indice;
                                else dirs.Remove(dir);
                            }

                            foreach (var mes in indice.Meses)
                            {
                                var original = Path.Combine(mes, Armazenamento.PastaSefaz, chave + ".xml");
                                var arq = Path.Combine(mes, chave + ".xml");
                                if (File.Exists(original)) { achado = original; break; }
                                if (File.Exists(arq) && !marcacoes.Contains(chave)) { achado = arq; break; }
                            }
                            if (achado is not null) break;
                        }
                        if (achado is not null) break;
                    }
                    // No caso sem resultado, o FS pode ter ganhado um caminho de mês; recorra
                    // ao lookup fiscal vivo em vez de responder com ausência cacheada.
                    resultado.Add(achado ?? empresas.Select(e => arm.ProcurarCompleto(e, chave)).FirstOrDefault(p => p is not null));
                }
                return resultado;
            }

            var originalNovo = Path.Combine(cesta, ChavePortal + ".xml");
            var mesNovo = Path.Combine(raiz, empresas[0], "NFe", "deslocado-novo");
            var movido = Path.Combine(mesNovo, ChaveMovida + ".xml");
            DateTime antes = Directory.GetLastWriteTimeUtc(Path.GetDirectoryName(mesNovo)!);
            var resultadosVivos = IndiceVivo([ChavePortal, ChavePortal, ChaveMovida, ChaveMovida], antesDaChave: posicao =>
            {
                if (posicao == 1) File.WriteAllText(originalNovo, "original fiscal chegou");
                if (posicao == 3)
                {
                    Directory.CreateDirectory(mesNovo);
                    File.WriteAllText(movido, "caminho novo preferencial");
                }
            });
            Assert.Equal(new[] { null, originalNovo, cte, movido }, resultadosVivos);
            Assert.True(Directory.GetLastWriteTimeUtc(Path.GetDirectoryName(mesNovo)!) >= antes);
            Assert.Equal("cópia Portal", File.ReadAllText(legado));
            File.Delete(legado);
            File.Delete(originalNovo);
            File.Delete(cte);
            Directory.Delete(mesNovo, true);

            string[] pequeno = [chaves[0]];
            var grande = Enumerable.Range(0, 249).Select(i => chaves[(i * 197) % chaves.Count]).Append(new string('9', 44)).ToArray();
            var ausentes = Enumerable.Range(0, 250).Select(i => $"99{i:D42}").ToArray();
            Assert.Contains("deslocado", Original(pequeno)[0]);
            Assert.Contains(empresas[0], Original(pequeno)[0]);
            Assert.Null(Original(grande)[^1]);
            using var cancelado = new CancellationTokenSource();
            cancelado.Cancel();
            Assert.Empty(IndiceVivo(grande, cancelado.Token));
            foreach (var (nome, lote) in new[] { ("1 chave", pequeno), ("250 chaves mistas", grande), ("250 chaves ausentes", ausentes) })
            {
                Assert.Equal(Original(lote), IndiceVivo(lote));
                static double Tempo(Action busca)
                {
                    var t = Stopwatch.StartNew();
                    busca();
                    return t.Elapsed.TotalMilliseconds;
                }
                var antes = new List<double>();
                var depois = new List<double>();
                for (var n = 0; n < 7; n++)
                {
                    if (n % 2 == 0) antes.Add(Tempo(() => Original(lote)));
                    depois.Add(Tempo(() => IndiceVivo(lote)));
                    if (n % 2 != 0) antes.Add(Tempo(() => Original(lote)));
                }
                output.WriteLine($"4000 XMLs; {nome}; mediana original {antes.Order().ElementAt(3):F3} ms, índice vivo {depois.Order().ElementAt(3):F3} ms");
            }
        }
        finally { Directory.Delete(raiz, true); }
    }
}
