const assert = require("node:assert/strict");
const path = require("node:path");
const { chromium } = require(process.env.PLAYWRIGHT_PACKAGE);
(async () => {
    const native = process.env.TEST_WEBVIEW;
    const browser = native ? await chromium.connectOverCDP(native) : await chromium.launch({ executablePath: process.env.FACTURADOR_CHROME });
    try {
        const page = native ? browser.contexts()[0].pages()[0] : await browser.newPage();
        page.setDefaultTimeout(6500);
        const errors = [];
        page.on("pageerror", e => errors.push(e.message));
        await page.setViewportSize({width:1280,height:720});
        if (!native) {
            await page.goto("http://127.0.0.1:55181/?view=facturador");
            await page.waitForFunction(() => performance.getEntriesByType("resource").some(r => r.name.endsWith("/facturador.js")));
        }
        const shot = name => page.screenshot({path:path.join(process.env.FACTURADOR_CAPTURAS,"e31-"+name+".png")});
        const btn = (w,name) => w.getByRole("button",{name,exact:true});
        const win = name => page.locator('.window-surface[aria-label="'+name+'"]');
        const facturas = page.locator(".window-surface").filter({has:page.locator(".facturador")});
        const w = facturas.first();
        const sel = win("Partidas facturables");
        const panel = win("Contrato de prueba");
        const cant = sel.getByLabel("Cantidad a facturar");
        const revisar = async () => {
            const valores = await w.evaluate(el=>{
                const rect = s => el.querySelector(s).getBoundingClientRect();
                const cab = el.querySelector(".facturador-datos");
                return {grilla:rect(".facturador-grilla").height,scroll:cab.scrollHeight-cab.clientHeight,
                    visible:rect(".facturador-acciones").bottom<=el.getBoundingClientRect().bottom+1 &&
                     rect(".facturador-totales").bottom<=rect(".facturador-acciones").top+1};
            });
            console.log(JSON.stringify(valores));
            assert.ok(valores.grilla>=90 && valores.scroll<=1 && valores.visible);
        };
        await w.getByRole("combobox",{name:"Profesional emisor"}).selectOption("1");
        await btn(w,"Cargar desde presupuesto").click();
        await btn(sel,"Seleccionar").waitFor();
        await shot("selector");
        await btn(sel,"Seleccionar").click();
        await cant.last().fill("8");
        await sel.getByText(/Revisá cantidades/).waitFor();
        assert.ok(await btn(sel,"Cargar selección").isDisabled());
        await cant.last().fill("1");
        await sel.getByText(/420.000,00/).waitFor();
        await shot("partidas");
        await btn(sel,"Cargar selección").click();
        await w.locator(".total-final").getByText("420.000,00").waitFor();
        await sel.waitFor({state:"hidden"});
        assert.equal(await w.getByLabel("Cantidad",{exact:true}).first().isEditable(),false);
        const observaciones = w.getByLabel("Observaciones",{exact:true});
        assert.equal(await observaciones.inputValue(),"Detalle público del encargo");
        await observaciones.fill("Observación pública ajustada");
        assert.equal(await observaciones.inputValue(),"Observación pública ajustada");
        await revisar();
        await btn(w,"Maximizar").click();
        await w.locator(".resize-grip").waitFor({state:"hidden"});
        await revisar();
        await shot("origen");
        await btn(w,"Restaurar").click();
        await w.locator(".resize-grip").waitFor();
        await btn(w,"Modificar selección").click();
        await cant.last().waitFor();
        assert.equal(await cant.last().inputValue(),"1");
        await btn(sel,"Todo el saldo").click();
        await btn(sel,"Cerrar").click();
        await btn(w,"Cobros y anticipos").click();
        await win("Cobros y anticipos").getByText(/Anticipo contractual incluido/).waitFor();
        await shot("anticipo");
        await btn(win("Cobros y anticipos"),"Cancelar").click();
        await btn(w,"Vista previa").click();
        await win("Vista previa de factura").getByText(/Presupuesto #31/).waitFor();
        await win("Vista previa de factura").getByText("Observación pública ajustada",{exact:true}).waitFor();
        await btn(win("Vista previa de factura"),"Cerrar").click();
        await page.locator("#ver-contrato").evaluate(b=>b.click());
        await panel.getByText(/Aprobado/).waitFor();
        await btn(panel,"Facturar").click();
        await cant.last().waitFor();
        assert.equal(await cant.last().inputValue(),"7");
        await btn(sel,"Cargar selección").click();
        await sel.waitFor({state:"hidden"});
        await facturas.last().locator(".total-final").getByText("1.140.000,00").waitFor();
        await btn(facturas.last(),"Minimizar").click();
        await btn(panel,"Minimizar").click();
        await btn(w,"Emitir comprobante interno").click();
        await btn(page,"Confirmar emisión").click();
        await w.getByText(/registrado.*731/).waitFor();
        await page.locator('button[title="Contrato de prueba"]').click();
        await panel.getByText(/Facturado parcial/).waitFor();
        await shot("actualizacion");
        assert.ok((await facturas.last().innerText()).includes("1.140.000,00"));
        assert.deepEqual(errors,[]);
        console.log("OK E31 selector, exceso, carga parcial, grilla, cobros, vista previa, dos ventanas, confirmación ficticia y actualización del contrato");
    } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1;});
