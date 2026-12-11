"""Validação do PDF auto-contido .NET 10 contra o mesmo fluxo no .NET 8."""
import re
import sys
from pathlib import Path

import pypdfium2 as pdfium
import zxingcpp
from PIL import ImageChops
from pypdf import PdfReader


def normalized(value):
    return " ".join(value.split())


def compare(ref_path, new_path, key, mode):
    baseline, candidate = PdfReader(ref_path), PdfReader(new_path)
    before_pdf, after_pdf = pdfium.PdfDocument(ref_path), pdfium.PdfDocument(new_path)
    assert len(baseline.pages) == len(candidate.pages) > 0, "Quantidade de páginas mudou"
    for i, (ref, new) in enumerate(zip(baseline.pages, candidate.pages)):
        ref_w, ref_h = float(ref.mediabox.width), float(ref.mediabox.height)
        new_w, new_h = float(new.mediabox.width), float(new.mediabox.height)
        assert abs(new_w - 595.28) < 2 and abs(new_h - 841.89) < 2, "PDF candidato não é A4"
        assert abs(ref_w - new_w) < 0.2 and abs(ref_h - new_h) < 0.2, "Página mudou de tamanho"
        ref_text, new_text = normalized(ref.extract_text()), normalized(new.extract_text())
        assert ref_text == new_text, f"Texto mudou em {mode}, página {i + 1}"
        first = before_pdf[i].render(scale=4).to_pil().convert("RGB")
        second = after_pdf[i].render(scale=4).to_pil().convert("RGB")
        assert first.size == second.size, "Mapas rasterizados de tamanhos diferentes"
        change = ImageChops.difference(first, second)
        bounds = change.getbbox()
        # A impressão real traz data e hora da execução. A única região não
        # comparada é a caixa desse valor na linha inferior, sem seu rótulo.
        if bounds:
            left, top, right, bottom = bounds
            assert (405 <= left < right <= 652 and 3236 <= top < bottom <= 3278), (
                f"Layout mudou em {mode}, página {i + 1}, fora do horário dinâmico: {bounds}"
            )
        if i == 0:
            for picture in (first, second):
                top = picture.crop((0, 0, picture.width, picture.height // 3))
                codes = zxingcpp.read_barcodes(top, formats=zxingcpp.BarcodeFormat.Code128)
                assert key in {code.text for code in codes}, f"Chave não decodificada no Code128 ({mode}): {[code.text for code in codes]}"
    print(f"{mode}: A4 e Code128 equivalentes; nenhum pixel mudou além de data/hora de impressão ({len(candidate.pages)} página(s))")


if __name__ == "__main__":
    root = Path(sys.argv[1])
    xml = Path(sys.argv[2]).read_text(encoding="utf-8-sig")
    chave = re.search(r'Id="NFe([0-9]{44})"', xml)[1]
    # PDF Simple pode renderizar tudo como imagem, sem texto extraível.
    # Garante que o arquivo em modo prévia não é inadvertidamente o DANFE completo.
    baselines = [pdfium.PdfDocument(root / f"net8-{modo}.pdf") for modo in ("completo", "previa")]
    rasterizados = [doc[0].render(scale=2).to_pil().convert("RGB") for doc in baselines]
    assert ImageChops.difference(*rasterizados).getbbox() is not None, "A prévia e o DANFE completo ficaram idênticos"
    for modo in ("completo", "previa"):
        compare(root / f"net8-{modo}.pdf", root / f"net10-{modo}.pdf", chave, modo)
