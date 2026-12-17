const assert = require("node:assert/strict");
const { chromium } = require(process.env.PLAYWRIGHT_PACKAGE);
const path = require("node:path");

(async () => {
    const browser = await chromium.launch({ executablePath: process.env.FACTURADOR_CHROME });
    try {
        const page = await browser.newPage({viewport:{width:1366,height:768}});
        const errores = [];
        page.on("pageerror", e => errores.push(e.message));
        page.setDefaultTimeout(5000);
        await page.goto("http://127.0.0.1:55181/?view=facturador");
        await page.waitForFunction(() => performance.getEntriesByType("resource").some(r => r.name.endsWith("/facturador.js")));
        const boton = (w,name) => w.getByRole("button",{name,exact:true});
        const combo = (w,name) => w.getByRole("combobox",{name});
        const ventanas = page.locator(".window-surface").filter({has:page.locator(".facturador")});
        const hija = titulo => page.locator('.window-surface[aria-label="'+titulo+'"]');
        const datos = [["1","Estudio","0","A"],["1","Lucía","1","B"],["2","Estudio","1","C"]];
        const titulos = [];
        for(let i=0;i<3;i++){
            if(i) await boton(page,"Nuevo comprobante").click();
            const w = ventanas.nth(i);
            const [prof,cliente,pv,letra]=datos[i];
            await combo(w,"Profesional emisor").selectOption(prof);
            await combo(w,"Buscar cliente").fill(cliente);
            await w.getByRole("option",{name:new RegExp(cliente)}).click();
            await w.locator(".marca-tipo strong").getByText(letra,{exact:true}).waitFor();
            await combo(w,"Punto de venta").selectOption(pv);
            if(pv!=="0") await w.getByText(/Sin efectos económicos/).waitFor();
            await w.getByLabel("Descripción",{exact:true}).first().fill("Servicio "+i);
            await w.getByLabel("Precio neto",{exact:true}).first().fill(String((i+1)*100));
            await w.locator(".total-final").getByText(["121,00","242,00","300,00"][i]).waitFor();
            titulos.push(await w.getAttribute("aria-label"));
        }
        assert.equal(await ventanas.count(),3);
        const activar=async i=>{
            const w=ventanas.nth(i);
            await page.locator('button[title="'+titulos[i]+'"]').nth(i===2?1:0).click();
            await w.locator(".facturador").waitFor();
            return w;
        };
        for(let i=2;i>=0;i--) await boton(ventanas.nth(i),"Minimizar").click();
        await page.waitForFunction(()=>document.querySelectorAll(".window-layer[hidden]").length===3);
        for(let i=0;i<3;i++){
            const w=await activar(i);
            assert.equal(await w.getByLabel("Descripción",{exact:true}).first().inputValue(),"Servicio "+i);
            assert.equal(await w.getByLabel("Precio neto",{exact:true}).first().inputValue(),String((i+1)*100));
            assert.equal(await combo(w,"Profesional emisor").inputValue(),datos[i][0]);
            assert.equal(await combo(w,"Punto de venta").inputValue(),datos[i][2]);
            if(i===1){
                await boton(w,"Cambiar cliente (F1)").click();
                await boton(hija("Seleccionar receptor"),"Cerrar").click();
            }
            if(i===2){
                await boton(w,"Vista previa").click();
                await hija("Vista previa de factura").getByText("Servicio 2").waitFor();
                await boton(hija("Vista previa de factura"),"Cerrar").click();
            }
        }
        console.log("OK tres ventanas A B C, minimizar, restaurar, selector y vista previa");
        const w=await activar(0);
        const pagos=hija("Cobros y anticipos");
        await boton(w,"Cobros y anticipos").click();
        await pagos.getByLabel("Importe a aplicar").fill("30");
        await boton(pagos,"Cancelar").click();
        await boton(w,"Cobros y anticipos").click();
        assert.equal(await pagos.getByLabel("Importe a aplicar").inputValue(),"");
        await pagos.getByLabel("Importe a aplicar").fill("30");
        await boton(pagos,"Confirmar selección").click();
        await w.getByText(/Aplicados.*30,00/).waitFor();
        assert.equal(await ventanas.nth(1).getByText(/Aplicados.*30,00/).count(),0);
        await combo(w,"Forma de venta").selectOption("Contado");
        await boton(w,"Cobros y anticipos").click();
        assert.ok(await boton(pagos,"Confirmar selección").isDisabled());
        await boton(pagos,"Agregar pago").click();
        await combo(pagos,"Medio").selectOption("1");
        await pagos.getByLabel("Importe",{exact:true}).fill("91");
        await boton(pagos,"Confirmar selección").click();
        await pagos.waitFor({state:"hidden"});
        assert.ok(await boton(w,"Emitir comprobante interno").isEnabled());
        await boton(w,"Emitir comprobante interno").click();
        await page.locator("[data-cancel]").click();
        await boton(w,"Cobros y anticipos").click();
        assert.equal(await pagos.getByLabel("Importe a aplicar").inputValue(),"30");
        assert.equal(await pagos.getByLabel("Importe",{exact:true}).inputValue(),"91");
        await boton(pagos,"Cancelar").click();
        console.log("OK cancelación, anticipo parcial, contado exacto y aislamiento");
        await combo(w,"Tipo de operación").selectOption({label:"Nota de crédito"});
        await boton(w,"Asociar factura").click();
        await boton(hija("Asociar factura"),"Recuperar conceptos").click();
        await boton(page,"Reemplazar").click();
        await boton(w,"Origen 0000-00000023").waitFor();
        assert.equal(await w.getByLabel("Descripción",{exact:true}).first().inputValue(),"Servicio original");
        await w.getByLabel("Precio neto",{exact:true}).first().fill("50");
        await w.locator(".total-final").getByText("60,50").waitFor();
        await boton(w,"Vista previa").click();
        await hija("Vista previa de factura").getByText("Factura asociada FC 0000-00000023").waitFor();
        await boton(hija("Vista previa de factura"),"Cerrar").click();
        const segunda=await activar(1);
        await combo(segunda,"Tipo de operación").selectOption({label:"Nota de débito"});
        await segunda.getByText("WSFE 007").waitFor();
        assert.match(await segunda.getAttribute("aria-label"),/Nueva nota de débito/);
        assert.match(await w.getAttribute("aria-label"),/Nueva nota de crédito/);
        await page.screenshot({path:path.join(process.env.FACTURADOR_CAPTURAS,"multiventana.png")});
        await boton(segunda,"Cerrar").click();
        await boton(page,"Descartar").click();
        await page.waitForFunction(()=>document.querySelectorAll(".facturador").length===2);
        assert.equal(await ventanas.last().getByLabel("Descripción",{exact:true}).first().inputValue(),"Servicio 2");
        assert.equal(await w.getByLabel("Precio neto",{exact:true}).first().inputValue(),"50");
        assert.deepEqual(errores,[]);
        console.log("OK NC parcial, ND, títulos dinámicos, cierre confirmado, dos formularios intactos");
    } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1;});
