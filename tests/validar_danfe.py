"""Gera XML fictício comprido e confere dimensões e páginas do PDF rasterizado pelo .exe."""
from copy import deepcopy
from pathlib import Path
from xml.etree import ElementTree as ET
import sys


def preparar(origem, destino):
    doc = ET.parse(origem)
    ns = doc.getroot().tag.split("}")[0].lstrip("{")
    ET.register_namespace("", ns)
    prefixo = "{" + ns + "}"
    dados = doc.find(f".//{prefixo}infNFe")
    assert dados is not None
    dados.find(f"{prefixo}emit/{prefixo}xNome").text = (
        "FORNECEDOR DEMONSTRACAO DE HORTIFRUTI E DISTRIBUICAO LTDA"
    )
    dados.find(f"{prefixo}dest/{prefixo}xNome").text = (
        "REDE DEMONSTRACAO DE SUPERMERCADOS E DISTRIBUICAO REGIONAL LTDA"
    )
    item = dados.find(prefixo + "det")
    assert item is not None
    posicao = list(dados).index(item)
    for original in dados.findall(prefixo + "det"):
        dados.remove(original)
    for i in range(1, 36):
        novo = deepcopy(item)
        novo.set("nItem", str(i))
        produto = novo.find(prefixo + "prod")
        produto.find(prefixo + "cProd").text = f"ITEM{i:03}"
        produto.find(prefixo + "xProd").text = (
            "PRODUTO DE DEMONSTRACAO COM DESCRICAO LONGA PARA VALIDAR A QUEBRA "
            f"DE LINHA E A LEITURA NO DANFE MARCADOR{i:03}"
        )
        dados.insert(posicao + i - 1, novo)
    doc.write(destino, encoding="utf-8", xml_declaration=True)


def verificar(normal, verduras, lote):
    for caminho in (normal, verduras, lote):
        bruto = Path(caminho).read_bytes()
        if not bruto.startswith(b"%PDF-"):
            texto = bruto.decode("utf-8", "replace")
            print(f"DUMP {caminho} {len(bruto)} bytes: " + " ".join(texto.split())[:1800], flush=True)
            print(f"REPR {caminho}: {texto[:200]!r}", flush=True)
            raise SystemExit(f"{caminho} nao e um PDF")
    from pypdf import PdfReader
    for caminho in (normal, verduras, lote):
        pdf = PdfReader(caminho)
        for pagina in pdf.pages:
            assert abs(float(pagina.mediabox.width) - 595.28) < 2, caminho
            assert abs(float(pagina.mediabox.height) - 841.89) < 2, caminho
            # O exportador FastReport Simple cria uma imagem 300 dpi por página,
            # não fontes extraíveis. Verificação de texto é visual/OCR, separada.
            recursos = pagina["/Resources"].get_object()["/XObject"].get_object()
            imagens = [obj.get_object() for obj in recursos.values()
                       if obj.get_object().get("/Subtype") == "/Image"]
            assert any(im["/Width"] >= 2400 and im["/Height"] >= 3400 for im in imagens), caminho
        if caminho == lote:
            assert len(pdf.pages) > 1, "Documento comprido não paginou"
            print(f"DANFE A4: {len(pdf.pages)} páginas rasterizadas no exemplo de 35 itens.")


if __name__ == "__main__":
    modo, *args = sys.argv[1:]
    {"preparar": preparar, "verificar": verificar}[modo](*map(Path, args))
