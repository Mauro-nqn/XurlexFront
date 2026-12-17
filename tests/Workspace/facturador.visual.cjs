const assert = require("node:assert/strict");
const fs = require("node:fs/promises");
const path = require("node:path");
const { chromium } = require(process.env.PLAYWRIGHT_PACKAGE);

const carpeta = process.env.FACTURADOR_CAPTURAS;
const url = "http://127.0.0.1:55181/?view=facturador";
const descripcionLarga = `Asesoramiento contractual y revisión de antecedentes.
Segunda línea: coordinación con el área legal y entrega del informe.`;

async function comprobarDistribucion(ventana, lineas) {
    const medidas = await ventana.locator(".facturador").evaluate((formulario) => {
        const rect = (selector) => formulario.querySelector(selector).getBoundingClientRect();
        const encabezado = formulario.querySelector(".facturador-datos");
        const contenido = formulario.querySelector(".facturador-contenido");
        const grilla = formulario.querySelector(".facturador-grilla");
        const celdas = [...grilla.querySelectorAll("tbody tr:first-child input, tbody tr:first-child textarea, tbody tr:first-child select, tbody tr:first-child button")];
        return {
            altoEncabezado: Math.round(rect(".facturador-datos").height),
            overflowEncabezado: getComputedStyle(encabezado).overflowY,
            scrollEncabezado: encabezado.scrollHeight - encabezado.clientHeight,
            scrollExterior: contenido.scrollHeight - contenido.clientHeight,
            scrollGrilla: grilla.scrollHeight - grilla.clientHeight,
            grilla: Math.round(rect(".facturador-grilla").height),
            alturaControles: celdas.map(celda => Math.round(celda.getBoundingClientRect().height)),
            accionesDentro: rect(".facturador-acciones").bottom <= Math.min(innerHeight, formulario.getBoundingClientRect().bottom) + 1,
            totalesVisibles: rect(".facturador-totales").bottom <= rect(".facturador-acciones").top
                && rect(".agregar-concepto").bottom <= rect(".facturador-pie").top + 1,
            letraCentrada: Math.abs(rect(".marca-tipo").x + rect(".marca-tipo").width / 2
                - rect(".facturador-cabecera").x - rect(".facturador-cabecera").width / 2) < 1,
            agregarCompacto: rect(".agregar-concepto").width < rect(".facturador-grilla").width / 2
        };
    });
    assert.equal(medidas.overflowEncabezado, "visible");
    assert.ok(medidas.scrollEncabezado <= 1, JSON.stringify(medidas));
    assert.ok(medidas.scrollExterior <= 1, JSON.stringify(medidas));
    assert.ok(medidas.altoEncabezado <= 230, JSON.stringify(medidas));
    assert.ok(medidas.grilla >= 90, JSON.stringify(medidas));
    assert.ok(medidas.accionesDentro && medidas.agregarCompacto);
    assert.ok(medidas.totalesVisibles && medidas.letraCentrada, JSON.stringify(medidas));
    assert.equal(new Set(medidas.alturaControles).size, 1);
    assert.ok(medidas.alturaControles.every(h => h >= 30 && h <= 34));
    assert.equal(await ventana.locator(".facturador-grilla tbody > tr").count(), lineas);
    return medidas;
}

(async () => {
    await fs.mkdir(carpeta, { recursive: true });
    const browser = await chromium.launch({ executablePath: process.env.FACTURADOR_CHROME });
    try {
        for (const [width, height] of [[1280, 720], [1366, 768], [1920, 1080]]) {
            const page = await browser.newPage({ viewport: { width, height } });
            const errores = [];
            page.on("pageerror", error => errores.push(error.message));
            const prefijo = width + "x" + height;
            page.setDefaultTimeout(6000);
            await page.goto(url);
            await page.waitForFunction(() => performance.getEntriesByType("resource").some(r => r.name.endsWith("/facturador.js")));
            const ventana = page.locator('.window-surface[aria-label^="Nueva factura"]');
            await ventana.getByRole("combobox", { name: "Profesional emisor" }).waitFor();
            await ventana.getByRole("button", { name: "Maximizar", exact: true }).click();
            await ventana.locator(".resize-grip").waitFor({ state: "hidden" });
            const inicial = await comprobarDistribucion(ventana, 1);
            if (width === 1280) await page.screenshot({ path: path.join(carpeta, prefijo + "-inicial.png") });

            await ventana.getByRole("combobox", { name: "Profesional emisor" }).selectOption("1");
            await ventana.getByRole("combobox", { name: "Buscar cliente" }).fill("Estudio");
            await ventana.getByRole("option", { name: /Estudio del Sur/ }).click();
            await ventana.getByRole("combobox", { name: "Buscar cliente" }).waitFor({ state: "detached" });
            await ventana.getByRole("combobox", { name: "Punto de venta" }).selectOption("1");
            await ventana.locator(".marca-tipo").getByText("A", { exact: true }).waitFor();
            const completo = await comprobarDistribucion(ventana, 1);
            if (width === 1366) await page.screenshot({ path: path.join(carpeta, prefijo + "-factura-A.png") });

            const grilla = ventana.locator(".facturador-grilla");
            await grilla.getByRole("button", { name: "Ampliar descripción" }).first().click();
            await grilla.getByLabel("Descripción ampliada", { exact: true }).fill(descripcionLarga);
            await grilla.getByRole("button", { name: "Cerrar descripción" }).click();
            assert.equal(await grilla.getByLabel("Descripción", { exact: true }).first().inputValue(), descripcionLarga);
            await grilla.getByLabel("Cantidad", { exact: true }).first().fill("1,5");
            await grilla.getByLabel("Precio neto", { exact: true }).first().fill("1000,50");
            await ventana.locator(".facturador-totales").getByText(/1\.815,91/).waitFor();
            for (let n = 2; n <= 10; n++) {
                await ventana.getByRole("button", { name: "Agregar concepto" }).click();
                await grilla.getByLabel("Descripción", { exact: true }).nth(n - 1).fill("Servicio de prueba " + n);
            }
            const diez = await comprobarDistribucion(ventana, 10);
            if (diez.scrollGrilla > 0) {
                await grilla.evaluate(g => g.scrollTop = g.scrollHeight);
                const posiciones = await grilla.evaluate(g => [g.getBoundingClientRect().top, g.querySelector("th").getBoundingClientRect().top]);
                assert.ok(Math.abs(posiciones[1] - posiciones[0]) < 4, JSON.stringify(posiciones));
            }
            await grilla.evaluate(g => g.scrollTop = 0);
            await ventana.getByRole("button", { name: "Cambiar cliente (F1)" }).focus();
            await page.keyboard.press("F1");
            const selector = page.locator('.window-surface[aria-label="Seleccionar receptor"]');
            await selector.getByRole("row", { name: /Lucía Álvarez/ }).getByRole("button", { name: "Seleccionar" }).click();
            await ventana.locator(".marca-tipo").getByText("B", { exact: true }).waitFor();
            await ventana.getByRole("combobox", { name: "Buscar cliente" }).waitFor({ state: "detached" });
            await comprobarDistribucion(ventana, 10);
            await page.screenshot({ path: path.join(carpeta, prefijo + "-factura-B-diez-lineas.png") });

            await ventana.getByRole("button", { name: "Vista previa", exact: true }).click();
            const vista = page.locator('.window-surface[aria-label="Vista previa de factura"]');
            await vista.getByText("Segunda línea:", { exact: false }).waitFor();
            await vista.getByRole("button", { name: "Cerrar", exact: true }).click();
            assert.equal(await grilla.getByLabel("Descripción", { exact: true }).first().inputValue(), descripcionLarga);

            await ventana.getByRole("combobox", { name: "Punto de venta" }).selectOption("0");
            await ventana.locator(".marca-tipo").getByText("INTERNO · PV 0", { exact: true }).waitFor();
            if (width === 1920) await page.screenshot({ path: path.join(carpeta, prefijo + "-interno.png") });
            await ventana.getByRole("button", { name: "Restaurar", exact: true }).click();
            await ventana.locator(".resize-grip").waitFor();
            await page.screenshot({path:path.join(carpeta,prefijo+"-restaurada.png")});
            await comprobarDistribucion(ventana, 10);
            const grip = await ventana.locator(".resize-grip").boundingBox();
            assert.ok(grip);
            const antes = await ventana.boundingBox();
            await page.mouse.move(grip.x + grip.width / 2, grip.y + grip.height / 2);
            await page.mouse.down();
            await page.mouse.move(grip.x - 90, grip.y - 65, { steps: 8 });
            await page.mouse.up();
            await page.waitForFunction(ancho => document.querySelector('.window-surface[aria-label^="Nueva factura"]').getBoundingClientRect().width < ancho, antes.width - 10);
            const reducida = await comprobarDistribucion(ventana, 10);
            await ventana.getByRole("button", { name: "Maximizar", exact: true }).click();
            await ventana.locator(".resize-grip").waitFor({ state: "hidden" });
            await comprobarDistribucion(ventana, 10);
            assert.deepEqual(errores, []);
            console.log(prefijo, JSON.stringify({ inicial, completo, diez, reducida }));
            await page.close();
        }
    } finally {
        await browser.close();
    }
})().catch(error => { console.error(error); process.exitCode = 1; });
