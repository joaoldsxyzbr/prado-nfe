# build.yml para .NET 10

Arquivo completo de `.github/workflows/build.yml` já ajustado para `net10.0`.

> **Não subir este conteúdo sozinho para a `main`.** O workflow novo exige `runtimepack.../*/10.*` no manifesto e o código da `main` ainda é `net8`. Subindo isolado, o build da `main` fica vermelho no passo "Conferir executável portátil e grafo publicado".
>
> Ordem correta: aplicar junto com a migração (PR #4) ou depois dela.

Este `.md` em si não dispara nada: só `.github/workflows/*.yml` é executado pelo GitHub.

## O que mudou em relação ao arquivo atual (7 pontos)

1. `dotnet-version` sem `8.0.x`, só `10.0.x`.
2. Passo de criptografia: a exigência de presença de `Microsoft.Bcl.Cryptography` no grafo virou log informativo, porque no `net10` essas bibliotecas vêm do runtime pack.
3. Faixa do advisory nos pacotes: rejeita `10.x < 10.0.16` e `11.x < 11.0.1` (antes só `11.0.0`).
4. Faixa do advisory no runtime pack: mesma regra.
5. Manifesto publicado: `runtimepack.../*/8.*` virou `*/10.*`, com mensagem `net10`.
6. Manifesto: exigência de `Microsoft.Bcl.Cryptography` virou log informativo.
7. Faixa do advisory no payload do exe: mesma regra.

`GHSA-jhxf-6qff-p2jg` (CVE-2026-128145, DoS) tem correção em `10.0.16` e `11.0.1`. As regras não foram afrouxadas, foram corrigidas: a versão anterior deixava passar `11.0.1` e qualquer `11.x` acima de `11.0.0`.

## Conteúdo

```yaml
name: build

on:
  push:
    branches: [main, fix/interface-responsiva, experiencia/consulta-unificada, fix/portal-e-danfe, design/danfe-empresa, design/danfe-previa-interna, fix/integridade-consulta-nfe, fix/cabecalho-consulta-sem-corte, experiencia/prado-consulta-integrada]
    tags: ['v*']
  pull_request:
  workflow_dispatch:
    inputs:
      versao:
        description: 'Versão da release (ex.: v0.1.0). Deixe vazio para só compilar.'
        required: false
        default: ''

permissions:
  contents: write

jobs:
  build:
    runs-on: windows-latest
    steps:
      - name: Validar versão
        if: inputs.versao != ''
        shell: bash
        env:
          VERSAO: ${{ inputs.versao }}
        run: |
          [[ "$VERSAO" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "::error::Versão inválida: '$VERSAO'. Use o formato v1.2.3 (ex.: v0.0.1)."; exit 1; }
      - uses: actions/checkout@v4
        with:
          submodules: true
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: |
            10.0.x
      - name: Ler versão do executável
        id: versao
        shell: pwsh
        run: |
          [xml]$projeto = Get-Content src/PradoNFe.App/PradoNFe.App.csproj -Raw
          $v = $projeto.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
          if ($v -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') { throw 'Versão do executável inválida.' }
          "tag=v$v" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
      - name: Testar gatilhos do Portal somente com HTML sintético
        shell: pwsh
        run: |
          npm install --prefix "$env:RUNNER_TEMP/prado-portal" --no-audit --no-fund jsdom@26.1.0
          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
          $env:NODE_PATH = "$env:RUNNER_TEMP/prado-portal/node_modules"
          node tests/portal-download.test.cjs
      - name: Testes
        run: dotnet test tests/PradoNFe.Tests -c Release
      - name: Conferir dependências de criptografia win-x64
        shell: pwsh
        run: |
          dotnet restore src/PradoNFe.App -p:NuGetAuditMode=all -r win-x64
          if ($LASTEXITCODE -ne 0) { throw 'Falha no restore auditado' }
          $a = Get-Content src/PradoNFe.App/obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable
          $target = @($a.targets.Keys | Where-Object { $_ -like '*/win-x64' })
          if ($target.Count -ne 1) { throw 'Grafo win-x64 não encontrado' }
          $libs = $a.targets[$target[0]]
          $crypto = @($libs.Keys | Where-Object { $_ -match '^(Microsoft.Bcl.Cryptography|System.Formats.Cbor|System.Text.Json)/' })
          Write-Host "Criptografia/JSON no grafo win-x64: $($crypto -join ', ')"
          foreach ($nome in 'Microsoft.Bcl.Cryptography', 'System.Formats.Cbor', 'System.Text.Json', 'System.Security.Cryptography.Xml') {
            $pacotes = @($libs.Keys | Where-Object { $_ -like "$nome/*" })
            foreach ($pacote in $pacotes) {
              Write-Host "$pacote para $($target[0])"
              $versao = [version](($pacote -split '/')[1])
              if ($nome -ne 'System.Security.Cryptography.Xml' -and (($versao.Major -eq 10 -and $versao -lt [version]'10.0.16') -or ($versao.Major -eq 11 -and $versao -lt [version]'11.0.1'))) {
                throw "Dependência afetada por GHSA-jhxf-6qff-p2jg: $pacote"
              }
            }
          }
          $runtime = @($a.project.frameworks.Values | ForEach-Object { $_.downloadDependencies } | ForEach-Object { $_ } | Where-Object { $_.name -eq 'Microsoft.NETCore.App.Runtime.win-x64' })
          foreach ($p in $runtime) {
            Write-Host "$($p.name) $($p.version)"
            $v = [version](($p.version -replace '[\[\] ]','' -split ',')[0])
            if (($v.Major -eq 10 -and $v -lt [version]'10.0.16') -or ($v.Major -eq 11 -and $v -lt [version]'11.0.1')) { throw 'Runtime win-x64 afetado pelo advisory' }
          }
      - name: Gerar .exe portátil
        run: dotnet publish src/PradoNFe.App -c Release -o publish --no-restore
      - name: Conferir executável portátil e grafo publicado
        shell: pwsh
        run: |
          $publicados = @(Get-ChildItem publish -Recurse -File)
          Write-Host "Saída bruta do SDK: $($publicados.Name -join ', ')"
          if (-not (Test-Path publish/PradoNFe.exe -PathType Leaf)) { throw 'Executável portátil ausente' }
          # Rode os testes e entregue somente o .exe, sem sidecars disponíveis no mesmo diretório.
          Move-Item publish publish-sdk
          New-Item -ItemType Directory publish | Out-Null
          Copy-Item publish-sdk/PradoNFe.exe publish/PradoNFe.exe
          $deps = @(Get-ChildItem src/PradoNFe.App/bin/Release -Filter PradoNFe.deps.json -Recurse | Where-Object { $_.Directory.Name -eq 'win-x64' })
          if ($deps.Count -ne 1) { throw 'Manifesto de dependências win-x64 não encontrado' }
          $manifesto = Get-Content $deps[0].FullName -Raw | ConvertFrom-Json -AsHashtable
          $runtimePublicado = @($manifesto.libraries.Keys | Where-Object { $_ -like 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64/*' })
          if ($runtimePublicado.Count -ne 1 -or $runtimePublicado[0] -notlike '*/10.*') { throw 'Runtime autônomo net10 win-x64 ausente do manifesto' }
          $cryptoManifesto = @($manifesto.libraries.Keys | Where-Object { $_ -match '^(Microsoft.Bcl.Cryptography|System.Formats.Cbor|System.Text.Json)/' })
          Write-Host "Criptografia/JSON no manifesto: $($cryptoManifesto -join ', ')"
          if (@(Get-ChildItem publish -Recurse -File).Count -ne 1) { throw 'O pacote de distribuição deve conter apenas PradoNFe.exe' }
          foreach ($pacote in ($manifesto.libraries.Keys | Where-Object { $_ -match '^(Microsoft.Bcl.Cryptography|System.Text.Json|System.Formats.Cbor|runtimepack.Microsoft.NETCore.App.Runtime.win-x64)/' })) {
            Write-Host "Manifesto do executável: $pacote"
            "Manifesto do executável: $pacote" | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Append
            $v = [version](($pacote -split '/')[1])
            if (($v.Major -eq 10 -and $v -lt [version]'10.0.16') -or ($v.Major -eq 11 -and $v -lt [version]'11.0.1')) { throw "Payload afetado pelo advisory: $pacote" }
          }
      - name: Conferir DANFE e tirar print da tela (modo demonstração)
        shell: pwsh
        run: |
          $ErrorActionPreference = 'Stop'
          New-Item -ItemType Directory -Force captura | Out-Null
          # 1) DANFE dentro do .exe único (normal e verdureiro)
          foreach ($n in 'nfe-exemplo', 'nfe-verduras') {
            $p = Start-Process publish/PradoNFe.exe -ArgumentList '--danfe-teste', "$PWD/tests/fixtures/$n.xml", "$PWD/captura/danfe-$n.pdf" -PassThru -Wait
            if (-not (Test-Path "captura/danfe-$n.pdf") -or (Get-Item "captura/danfe-$n.pdf").Length -lt 5000) { throw "DANFE $n não foi gerado (exit $($p.ExitCode))" }
          }
          # PDF de regressão: descrições longas e notas de várias páginas.
          python -m pip install --disable-pip-version-check pypdf==6.4.1
          if ($LASTEXITCODE -ne 0) { throw 'Dependência de inspeção do PDF não foi instalada' }
          python tests/validar_danfe.py preparar tests/fixtures/nfe-exemplo.xml "$PWD/danfe-itens-longos.xml"
          if ($LASTEXITCODE -ne 0) { throw 'Fixture de itens longos não foi criada' }
          $render = Start-Process publish/PradoNFe.exe -ArgumentList '--danfe-teste', "$PWD/danfe-itens-longos.xml", "$PWD/captura/danfe-itens-longos.pdf" -PassThru -Wait
          if ($render.ExitCode -ne 0) { throw 'Falha na geração do DANFE de várias páginas' }
          python tests/validar_danfe.py verificar captura/danfe-nfe-exemplo.pdf captura/danfe-nfe-verduras.pdf captura/danfe-itens-longos.pdf
          if ($LASTEXITCODE -ne 0) { throw 'Layout do DANFE não passou' }
          # A mesma nota de teste, com transportador explícito, nos dois modos.
          $transportada = Get-Content tests/fixtures/nfe-exemplo.xml -Raw
          $transportada = $transportada.Replace('<transp><modFrete>9</modFrete></transp>', '<transp><modFrete>0</modFrete><transporta><CNPJ>11222333000181</CNPJ><xNome>TRANSPORTADORA TESTE</xNome></transporta><vol><qVol>2</qVol><esp>CAIXAS</esp></vol></transp>')
          $transportada | Set-Content -Encoding utf8 "$PWD/nfe-transporte.xml"
          $xmlOriginal = (Get-FileHash "$PWD/nfe-transporte.xml").Hash
          $completo = Start-Process publish/PradoNFe.exe -ArgumentList '--danfe-teste', "$PWD/nfe-transporte.xml", "$PWD/captura/danfe-completo-com-transporte.pdf" -PassThru -Wait
          $previa = Start-Process publish/PradoNFe.exe -ArgumentList '--danfe-teste', "$PWD/nfe-transporte.xml", "$PWD/captura/danfe-previa-interna.pdf", '--previa-interna' -PassThru -Wait
          $longa = Start-Process publish/PradoNFe.exe -ArgumentList '--danfe-teste', "$PWD/danfe-itens-longos.xml", "$PWD/captura/danfe-previa-interna-longa.pdf", '--previa-interna' -PassThru -Wait
          if ($completo.ExitCode -ne 0 -or $previa.ExitCode -ne 0 -or $longa.ExitCode -ne 0) { throw 'Erro ao renderizar prévia ou DANFE completo' }
          foreach ($arquivo in 'danfe-completo-com-transporte', 'danfe-previa-interna', 'danfe-previa-interna-longa') {
            if (-not (Test-Path "captura/$arquivo.pdf") -or (Get-Item "captura/$arquivo.pdf").Length -lt 5000) { throw "PDF $arquivo não foi gerado" }
          }
          if ((Get-FileHash "$PWD/nfe-transporte.xml").Hash -ne $xmlOriginal) { throw 'A geração alterou o XML' }
          # 2) Tela principal com notas de exemplo, modo claro e escuro (CNPJ fictício)
          $cnpj = '12345678000195'
          $d = "$PWD/demo/$cnpj/NFe/2026-12"; New-Item -ItemType Directory -Force $d | Out-Null
          Copy-Item tests/fixtures/nfe-exemplo.xml "$d/35261211222333000181550010000012341000012345.xml"
          $f = "$PWD/demo/12345678000276/NFe/2026-12"; New-Item -ItemType Directory -Force $f | Out-Null
          Copy-Item tests/fixtures/nfe-verduras.xml "$f/35261211222333000181550010000012351000012356.xml"
          # A leitura lenta deve deixar o Windows pintar e processar eventos.
          $saida = "$PWD/captura/responsividade.txt"
          $teste = Start-Process publish/PradoNFe.exe -ArgumentList '--demo', "$PWD/demo", $cnpj, 'claro', '--teste-responsividade', $saida -PassThru
          if (-not $teste.WaitForExit(30000)) { Stop-Process -Id $teste.Id -Force; throw 'Teste da interface expirou' }
          $res = Get-Content $saida
          Write-Host "Eventos da interface e notas listadas: $res"
          $pulsos, $notas, $pulsosPdf, $tamanhoPdf, $rebinds, $encontradas, $restauradas, $concorrentes, $pdfs = $res -split ' '
          if ([int]$pulsos -lt 2 -or [int]$notas -ne 2) { throw "A leitura bloqueou a janela ou perdeu notas: $res" }
          if ([int]$pulsosPdf -lt 2 -or [long]$tamanhoPdf -lt 5000) { throw "A geração do DANFE bloqueou a janela ou não criou PDF: $res" }
          if ([int]$rebinds -ne 1 -or [int]$encontradas -ne 0 -or [int]$restauradas -ne 2) { throw "O filtro repintou por tecla ou não restaurou a lista: $res" }
          if ([int]$concorrentes -ne 0 -or [int]$pdfs -ne 2) { throw "Operações de PDF se sobrepuseram ou faltaram arquivos: $res" }
          # Mesmo campo da interface: 2 chaves válidas, uma delas repetida, com XML local.
          $dirConsulta = "$PWD/demo-chaves/$cnpj/NFe/2026-12"
          New-Item -ItemType Directory -Force $dirConsulta | Out-Null
          $fixture = Get-Content tests/fixtures/nfe-exemplo.xml -Raw
          foreach ($chave in @('35261211222333000181550010000012341000012349', '35261211222333000181550010000012351000012354')) {
            $fixture.Replace('35261211222333000181550010000012341000012345', $chave) |
              Set-Content -Encoding utf8 "$dirConsulta/$chave.xml"
          }
          New-Item -ItemType Directory -Force "$dirConsulta/conferencia" | Out-Null
          $chavePortalTeste = '35261211222333000181550010000012361000012360'
          $fixture.Replace('35261211222333000181550010000012341000012345', $chavePortalTeste) |
            Set-Content -Encoding utf8 "$dirConsulta/conferencia/$chavePortalTeste.xml"
          $saidaConsulta = "$PWD/captura/consulta.txt"
          $consulta = Start-Process publish/PradoNFe.exe -ArgumentList '--demo', "$PWD/demo-chaves", $cnpj, 'escuro', '--teste-consulta', $saidaConsulta -PassThru
          if (-not $consulta.WaitForExit(30000)) { Stop-Process -Id $consulta.Id -Force; throw 'Consulta de XML local expirou' }
          $resConsulta = Get-Content $saidaConsulta -Raw
          Write-Host "Consulta unificada: $resConsulta"
          if ($resConsulta -notmatch '2 de 2 com XML') { throw "O mesmo campo não retornou as duas notas locais: $resConsulta" }
          if ($resConsulta -notmatch 'Início sem busca geral: True') { throw 'A busca geral ainda disputa espaço na tela de chaves' }
          if ($resConsulta -notmatch 'Notas separadas e volta: True') { throw 'Não consegui alternar entre a busca por chave e as notas salvas' }
          if ($resConsulta -notmatch 'Ações de XML visíveis por inteiro: True') { throw 'Os botões de ação do XML ficaram cortados' }
          if ($resConsulta -notmatch 'Portal usa a segunda chave selecionada: True') { throw 'O Portal não recebeu a chave da linha selecionada' }
          if ($resConsulta -notmatch 'Portal separado do XML de consulta: True') { throw 'Cópia de conferência satisfez consulta de XML ou sumiu das notas' }
          Add-Type -AssemblyName System.Windows.Forms, System.Drawing
          foreach ($modo in 'claro', 'escuro') {
            $app = Start-Process publish/PradoNFe.exe -ArgumentList '--demo', "$PWD/demo", $cnpj, $modo -PassThru
            Start-Sleep -Seconds 12
            $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
            $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
            $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
            $bmp.Save("$PWD/captura/tela-$modo.png"); Stop-Process -Id $app.Id -Force
            Start-Sleep -Seconds 2
          }
      - name: Guardar prints no branch ci-captura
        if: github.ref == 'refs/heads/main' && steps.versao.outputs.tag != 'v0.0.6'
        shell: bash
        run: |
          cd captura
          git init -q -b ci-captura
          git -c user.name=ci -c user.email=ci@users.noreply.github.com add -A
          git -c user.name=ci -c user.email=ci@users.noreply.github.com commit -q -m "captura ${GITHUB_SHA::7}"
          git push -q -f "https://x-access-token:${{ github.token }}@github.com/${{ github.repository }}" ci-captura
      - uses: actions/upload-artifact@v4
        with:
          name: PradoNFe-exe
          path: publish/PradoNFe.exe
      - uses: actions/upload-artifact@v4
        if: always()
        with:
          name: captura
          path: captura/
      - name: Verificar visibilidade do cabeçalho da consulta
        shell: pwsh
        run: |
          $visibilidade = Get-Content captura/consulta.txt | Where-Object { $_ -match 'texto .* dpi=' }
          if (@($visibilidade).Count -ne 3) { throw 'Esperava três medições de cabeçalho' }
          foreach ($medicao in $visibilidade) {
            Write-Host $medicao
            if ($medicao -notmatch 'cabeçalho=True comandos=True link=True semSobreposicao=True') { throw "Controle cortado: $medicao" }
          }
      - name: Compactar executável e calcular SHA-256
        shell: pwsh
        run: |
          Compress-Archive -Path publish/PradoNFe.exe -DestinationPath publish/PradoNFe-windows-x64.zip
          Add-Type -AssemblyName System.IO.Compression.FileSystem
          $z = [IO.Compression.ZipFile]::OpenRead((Resolve-Path publish/PradoNFe-windows-x64.zip).Path)
          try {
            if ($z.Entries.Count -ne 1 -or $z.Entries[0].FullName -ne 'PradoNFe.exe') { throw 'ZIP portátil com conteúdo inesperado.' }
          } finally { $z.Dispose() }
          $h = (Get-FileHash publish/PradoNFe-windows-x64.zip -Algorithm SHA256).Hash.ToLowerInvariant()
          "$h  PradoNFe-windows-x64.zip" | Set-Content -Encoding ascii publish/PradoNFe-windows-x64.sha256
          Get-Content publish/PradoNFe-windows-x64.sha256
      - uses: actions/upload-artifact@v4
        with:
          name: PradoNFe-windows-x64-portatil
          path: |
            publish/PradoNFe-windows-x64.zip
            publish/PradoNFe-windows-x64.sha256
          if-no-files-found: error
      - name: Publicar release
        if: startsWith(github.ref, 'refs/tags/v') || inputs.versao != '' || (github.event_name == 'push' && github.ref == 'refs/heads/main' && steps.versao.outputs.tag == 'v0.0.6' && contains(github.event.head_commit.message, '[release:prado-v0.0.6]'))
        shell: bash
        env:
          GH_TOKEN: ${{ github.token }}
          VERSAO: ${{ inputs.versao || steps.versao.outputs.tag }}
          VERSAO_PROJETO: ${{ steps.versao.outputs.tag }}
        run: |
          if ! [[ "$VERSAO" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]] || [[ "$VERSAO" != "$VERSAO_PROJETO" ]]; then
            echo "::error::Tag solicitada difere da versão compilada."
            exit 1
          fi
          if [[ "$GITHUB_REF" == refs/tags/* && "$GITHUB_REF_NAME" != "$VERSAO" ]]; then exit 1; fi
          if gh release view "$VERSAO" --json isDraft -q .isDraft >/dev/null 2>&1; then
            existente="$(gh api "repos/$GITHUB_REPOSITORY/git/ref/tags/$VERSAO" --jq .object.sha)"
            [[ "$existente" == "$GITHUB_SHA" ]] || { echo "::error::Já existe release desta versão em outro commit."; exit 1; }
            [[ "$(gh release view "$VERSAO" --json isDraft -q .isDraft)" == false ]] || exit 1
            exit 0
          fi
          alvo_tag="$(git ls-remote --tags origin "refs/tags/$VERSAO" | cut -f1)"
          [[ -z "$alvo_tag" || "$alvo_tag" == "$GITHUB_SHA" ]] || { echo "::error::Tag existente aponta para outro commit."; exit 1; }
          notas=()
          if [[ "$VERSAO" == v0.0.6 ]]; then notas=(--notes-file docs/releases/v0.0.6.md); else notas=(--generate-notes); fi
          gh release create "$VERSAO" publish/PradoNFe.exe publish/PradoNFe-windows-x64.zip publish/PradoNFe-windows-x64.sha256 \
            --target "$GITHUB_SHA" --title "$VERSAO" "${notas[@]}" --prerelease
          diretorio="$(mktemp -d)"
          gh release download "$VERSAO" --pattern 'PradoNFe-windows-x64.zip' --dir "$diretorio"
          cmp publish/PradoNFe-windows-x64.zip "$diretorio/PradoNFe-windows-x64.zip"
          sha256sum "$diretorio/PradoNFe-windows-x64.zip"
```
