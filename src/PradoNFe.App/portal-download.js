(function (endereco, chave, clicar) {
    if (window.top !== window || location.href !== endereco ||
        location.origin !== "https://www.nfe.fazenda.gov.br" || !/^\d{44}$/.test(chave)) return false;
    const texto = s => String(s || "").normalize("NFD").replace(/[\u0300-\u036f]/g, "")
        .replace(/\s+/g, " ").trim().toLowerCase();
    const visivel = e => e instanceof HTMLElement && e.getClientRects().length > 0 &&
        getComputedStyle(e).visibility === "visible" && !e.closest("[hidden],[aria-hidden='true']");
    if ([...document.querySelectorAll("input[id*='txtChaveAcesso'],input[name*='txtChaveAcesso']")].some(visivel)) return false;
    const contexto = "h1,h2,h3,h4,legend,label,span,a,div,td,strong,b";
    const exatos = (seletor, filtro) => [...document.querySelectorAll(seletor)].filter(e =>
        visivel(e) && filtro(texto(e.innerText)));
    const cabecalhos = exatos(contexto, t => /^dados da nf-?e$/.test(t))
        .filter(e => ![...e.children].some(c => /^dados da nf-?e$/.test(texto(c.innerText))));
    if (cabecalhos.length !== 1) return false;
    const rotulos = exatos("label,span,td,strong,b,div,dt", t => /^chave de acesso:?$/.test(t))
        .filter(e => ![...e.children].some(c => /^chave de acesso:?$/.test(texto(c.innerText))));
    if (rotulos.length !== 1) return false;
    const lerChave = e => {
        if (!visivel(e)) return "";
        const t = (e.innerText || "").trim();
        return /^[0-9 .\u00a0\r\n\t]+$/.test(t) ? t.replace(/[^0-9]/g, "") : "";
    };
    const rotulo = rotulos[0];
    const vizinhos = new Set([rotulo.nextElementSibling, rotulo.parentElement?.nextElementSibling]);
    const chaves = [...vizinhos].filter(e => e && lerChave(e).length === 44);
    if (chaves.length !== 1 || lerChave(chaves[0]) !== chave) return false;
    const controles = nome => [...document.querySelectorAll("button,input[type=button],input[type=submit],a")]
        .filter(e => visivel(e) && !e.matches(":disabled") && e.getAttribute("aria-disabled") !== "true" &&
            texto(e instanceof HTMLInputElement ? e.value : e.innerText).replace(/\s*\*$/, "") === nome);
    const download = controles("download do documento");
    if (controles("nova consulta").length !== 1 || download.length !== 1) return false;
    const link = download[0];
    if (link instanceof HTMLAnchorElement && link.hasAttribute("href")) {
        const href = link.getAttribute("href").trim();
        if (!href.startsWith("#") && !href.startsWith("javascript:") &&
            new URL(href, location.href).origin !== location.origin) return false;
    }
    if (clicar) link.click();
    return true;
})
