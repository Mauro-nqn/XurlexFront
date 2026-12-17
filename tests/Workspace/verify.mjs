import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { mkdtemp, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { once } from "node:events";

const [browser, url = "http://127.0.0.1:17082"] = process.argv.slice(2);
if (!browser) throw new Error("Provide the path to Chrome or Edge.");
const profile = await mkdtemp(join(tmpdir(), "workspace-chromium-"));
const child = spawn(browser, ["--headless", "--disable-gpu", "--no-first-run", "--remote-debugging-pipe",
    "--user-data-dir=" + profile], { stdio: ["ignore", "ignore", "ignore", "pipe", "pipe"] });
const pending = new Map();
let session, sequence = 0, buffer = "", dialog;
child.stdio[4].on("data", chunk => {
    buffer += chunk.toString();
    let index;
    while ((index = buffer.indexOf("\0")) >= 0) {
        const response = JSON.parse(buffer.slice(0, index));
        buffer = buffer.slice(index + 1);
        if (response.method === "Page.javascriptDialogOpening")
            dialog = response.params;
        const handler = pending.get(response.id);
        if (handler) {
            pending.delete(response.id);
            handler(response);
        }
    }
});
function send(method, params = {}) {
    const id = ++sequence;
    return new Promise((resolve, reject) => {
        const timer = setTimeout(() => {
            pending.delete(id);
            reject(new Error("CDP timeout: " + method));
        }, 8000);
        pending.set(id, response => {
            clearTimeout(timer);
            if (response.error) reject(new Error(response.error.message));
            else resolve(response.result);
        });
        child.stdio[3].write(JSON.stringify({ id, method, params, sessionId: session }) + "\0");
    });
}
async function run(expression) {
    const result = await send("Runtime.evaluate", { expression, returnByValue: true });
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description);
    return result.result.value;
}
const pane = name => 'section[aria-label="' + name + '"]';
const bar = '[aria-label="Ventanas abiertas"]';
const task = name => bar + ' button[title="' + name + '"]';
const selector = css => "document.querySelector(" + JSON.stringify(css) + ")";
async function waitFor(expression) {
    for (let i = 0; i < 80; i++) {
        if (await run("Boolean(" + expression + ")")) return;
        await new Promise(resolve => setTimeout(resolve, 60));
    }
    throw new Error("Not observed: " + expression);
}
async function click(css, label) {
    const point = await run(`(() => {
        const el = [...document.querySelectorAll(${JSON.stringify(css)})].find(e =>
            ${label === undefined ? "true" : "e.textContent.trim() === " + JSON.stringify(label)});
        if (!el) throw new Error("Missing control");
        const r = el.getBoundingClientRect();
        const x = r.x + r.width / 2, y = r.y + r.height / 2;
        return { x, y, exposed: el.contains(document.elementFromPoint(x, y)) };
    })()`);
    assert.equal(point.exposed, true, "Control is occluded: " + css);
    await mouse("mousePressed", point);
    await mouse("mouseReleased", point);
}
async function mouse(type, { x, y }) {
    await send("Input.dispatchMouseEvent", { type, x, y, button: "left", buttons: type === "mouseReleased" ? 0 : 1, clickCount: 1 });
}
async function fill(css, value, replace = false) {
    await click(css);
    if (replace) await run(selector(css) + ".select()");
    await send("Input.insertText", { text: value });
    await send("Input.dispatchKeyEvent", { type: "keyDown", key: "Tab", code: "Tab", windowsVirtualKeyCode: 9 });
    await send("Input.dispatchKeyEvent", { type: "keyUp", key: "Tab", code: "Tab", windowsVirtualKeyCode: 9 });
}
const box = css => run(`(() => {const r = ${selector(css)}.getBoundingClientRect(); return {x:r.x,y:r.y,w:r.width,h:r.height,bottom:r.bottom};})()`);
const active = name => waitFor(`${selector(task(name))}?.getAttribute("aria-pressed") === "true"`);
const rank = name => run(`Number(getComputedStyle(${selector(pane(name))}.parentElement).zIndex)`);
const command = (name, label) => click(pane(name) + ' button[aria-label="' + label + '"]');
async function gesture(css, dx, dy) {
    const rect = await box(css);
    const start = { x: rect.x + rect.w / 2, y: rect.y + rect.h / 2 };
    await mouse("mousePressed", start);
    await mouse("mouseMoved", { x: start.x + dx, y: start.y + dy });
    await mouse("mouseReleased", { x: start.x + dx, y: start.y + dy });
}
async function openEditor(container) {
    for (let i = 0; i < 15 && !await run("Boolean(" + selector(container + " .persona-editor") + ")"); i++) {
        if (await run("Boolean(" + selector(container + " .record-actions button") + ")"))
            await click(container + " .record-actions button", "Editar");
        await new Promise(resolve => setTimeout(resolve, 150));
    }
    await waitFor(selector(container + " .persona-editor input"));
}

async function closeDraft(name, accept) {
    dialog = null;
    const clicking = command(name, "Cerrar");
    for (let i = 0; i < 30 && !dialog; i++)
        await new Promise(resolve => setTimeout(resolve, 75));
    assert.match(dialog?.message ?? "", /descartar los cambios/i);
    await send("Page.handleJavaScriptDialog", { accept });
    await clicking;
}

async function verifyFicha() {
    await send("Page.enable");
    await send("Page.navigate", { url: url + "?view=ficha" });
    const detail = pane("Ficha");
    await waitFor(selector(detail + " .persona-record"));
    assert.equal(await run(selector(detail) + ".querySelectorAll('input').length"), 0);
    await openEditor(detail);
    assert.equal(await run(selector(detail + " .persona-editor h2") + ".textContent"), "Editar persona");
    await command("Ficha", "Maximizar");
    await waitFor(selector(detail) + ".classList.contains('maximized')");
    await click(detail + " .editor-actions button[type=button]", "Cancelar");
    await waitFor(selector(detail + " .persona-record"));
    await click("#nueva-ficha");
    const draft = pane("Nueva ficha");
    await waitFor(selector(draft + " .persona-editor input"));
    assert.equal(await run(selector(draft + " .persona-editor h2") + ".textContent"), "Nueva persona");
    await click(draft + " button[type=submit]", "Guardar");
    await waitFor(selector(draft + " .validation-summary li"));
    await send("Emulation.setDeviceMetricsOverride", { width: 640, height: 450, deviceScaleFactor: 1, mobile: false });
    const actions = await box(draft + " .editor-actions");
    const window = await box(draft);
    assert.ok(actions.bottom <= window.bottom + 1 && actions.y > window.y);
    const field = draft + " .persona-editor input[autocomplete='given-name']";
    await run(selector(field) + ".scrollIntoView({block:'center'})");
    await fill(field, "Borrador");
    await command("Nueva ficha", "Minimizar");
    await waitFor(selector(draft) + ".closest('[hidden]') !== null");
    await click(task("Nueva ficha"));
    await active("Nueva ficha");
    assert.equal(await run(selector(field) + ".value"), "Borrador");
    await closeDraft("Nueva ficha", false);
    assert.equal(await run(selector(field) + ".value"), "Borrador");
    await closeDraft("Nueva ficha", true);
    await waitFor("!" + selector(draft));
    await click("#edicion-directa");
    await waitFor(selector(detail + " .persona-editor input"));
    await click(detail + " .editor-actions button[type=button]", "Cancelar");
    await waitFor("!" + selector(detail));
    await click("#edicion-directa");
    const editField = detail + " .persona-editor input[autocomplete='given-name']";
    await waitFor(selector(editField));
    await run(selector(editField) + ".scrollIntoView({block:'center'})");
    await fill(editField, "Rechazo fixture");
    await click(detail + " button[type=submit]", "Guardar");
    await waitFor(selector(detail + " footer [role=alert]"));
    assert.match(await run(selector(editField) + ".value"), /Rechazo fixture/);
    await closeDraft("Ficha", true);
    await waitFor("!" + selector(detail));
    await click("#edicion-directa");
    await waitFor(selector(editField));
    // The real toast falls back to a blocking alert without jQuery in the fixture.
    await run("void(window.mostrarToast = () => {})");
    await click(detail + " button[type=submit]", "Guardar");
    await waitFor("!" + selector(detail));
    await click("#nueva-ficha");
    const cuit = draft + " .input-group input";
    await waitFor(selector(cuit));
    await run(selector(cuit) + ".scrollIntoView({block:'center'})");
    await click(draft + " .afip-action", "Consultar AFIP");
    await waitFor(selector(draft + " .validation-message") + "?.textContent.includes('CUIT válido')");
    await fill(cuit, "20123456786");
    await click(draft + " .afip-action", "Consultar AFIP");
    await waitFor(selector(field) + "?.value === 'Nombre de prueba AFIP'");
    await waitFor(selector(draft + " .afip-status") + "?.textContent.includes('información parcial')");
    await run(selector(cuit) + ".scrollIntoView({block:'center'})");
    await fill(cuit, "30123456781", true);
    await click(draft + " .afip-action", "Consultar AFIP");
    await waitFor(selector(draft + " input[autocomplete='organization']") + "?.value === 'Sociedad de prueba'");
    await waitFor(selector(draft + " .afip-action") + ".closest('fieldset').querySelector('select').value === '77'");
    await waitFor(selector(draft + " .afip-status") + "?.textContent.includes('domicilio fiscal')");
    await verifyGestiones();
    await verifyCollabora();
    await send("Emulation.setDeviceMetricsOverride", { width: 640, height: 450, deviceScaleFactor: 1, mobile: false });
    await send("Page.navigate", { url: url + "?view=direct" });
    await waitFor(selector(".persona-record"));
    await openEditor("body");
    assert.equal(await run(selector(".persona-editor h2") + ".textContent"), "Editar persona");
    assert.ok((await box(".editor-actions")).bottom <= 450);
    console.log("Ficha V2: lectura, edición, alta, validación, controles en ventana estrecha y montaje directo.");
}

async function verifyCollabora() {
    await run(`(() => {
        const submit = HTMLFormElement.prototype.submit;
        HTMLFormElement.prototype.submit = function() {
            if (!this.target.startsWith("collabora-")) return submit.call(this);
            const fields = new FormData(this);
            const frame = document.querySelector('iframe[name="' + this.target + '"]');
            frame.dataset.fixture = "persistente";
            window.fixtureCollabora = { target: this.target, action: this.action, method: this.method, token: fields.get("access_token") };
        };
    })()`);
    await click("#collabora-fixture");
    await waitFor("window.fixtureCollabora?.token === 'pase-ficticio'");
    assert.equal(await run("window.fixtureCollabora.method"), "post");
    assert.match(await run("window.fixtureCollabora.action"), /^https:\/\/collabora\.invalid\//);
    const editor = pane("Collabora fixture");
    await command("Collabora fixture", "Minimizar");
    await waitFor(selector(task("Collabora fixture")) + "?.dataset.windowStatus === 'minimized'");
    await click(task("Collabora fixture"));
    await active("Collabora fixture");
    assert.equal(await run(selector(editor + " iframe") + "?.dataset.fixture"), "persistente");
    console.log("Collabora simulado: formulario POST con pase temporal y mismo iframe tras minimizar.");
}

async function verifyGestiones() {
    await send("Emulation.setDeviceMetricsOverride", { width: 1280, height: 800, deviceScaleFactor: 1, mobile: false });
    await click("#gestiones-v2");
    const list = pane("Gestiones V2");
    const first = "Gestión de prueba 1";
    const second = "Gestión de prueba 2";
    await waitFor(selector(list + " button[title='Abrir ficha']"));
    await click(list + ' button[aria-label="Abrir ficha de ' + first + '"]');
    await waitFor(selector(pane(first) + " .expediente-header"));
    await click(task("Gestiones V2"));
    await click(list + ' button[aria-label="Abrir ficha de ' + second + '"]');
    await waitFor(selector(pane(second) + " .expediente-header"));
    await click(task("Gestiones V2"));
    await click(list + ' button[aria-label="Editar ' + first + '"]');
    const editorName = "Editar gestión #1";
    const editor = pane(editorName);
    const materia = editor + " input[id$='EX_Materia']";
    await waitFor(selector(materia));
    await fill(materia, "Rechazo fixture", true);
    await click(editor + " button[type=submit]");
    await waitFor(selector(editor + " footer [role=alert]"));
    assert.equal(await run(selector(materia) + ".value"), "Rechazo fixture");
    await fill(materia, "Materia actualizada", true);
    await click(editor + " button[type=submit]");
    await waitFor("!" + selector(editor));
    await waitFor(selector(pane(first) + " .expediente-header") + "?.textContent.includes('Materia actualizada')");
    await active("Gestiones V2");
    await click(list + " .new-action");
    await waitFor(selector(pane("Nueva gestión") + " select[id$='TipoGestion']"));
    await click(pane("Nueva gestión") + " footer button[type=button]");
    await waitFor("!" + selector(pane("Nueva gestión")));
    assert.ok(await run("Boolean(" + selector(task("Nueva ficha")) + ") && Boolean(" + selector(task(second)) + ")"));
    console.log("Gestiones V2: listado maximizado, fichas simultáneas con Personas, edición rechazada y guardada, actualización y cancelación de alta.");
    await verifyMovimientos(list, first);
}

async function verifyMovimientos(list, first) {
    await click(task(first));
    await active(first);
    const expediente = pane(first);
    await click(expediente + " .tabs button", "Movimientos");
    await waitFor(selector(expediente + " button[aria-label='Ver movimiento 7']"));
    const contentTop = (await box(expediente + " .expediente-scroll")).y;
    assert.ok((await box(expediente + " .identity-shell")).bottom <= contentTop);
    assert.equal(await run("getComputedStyle(" + selector(expediente + " .expediente-scroll") + ").overflowY"), "auto");
    await click(expediente + " button[aria-label='Ver movimiento 7']");
    const detail = pane("Movimiento #7");
    try { await waitFor(selector(detail + " .text-content") + "?.textContent === 'Detalle inicial'"); }
    catch (error) {
        console.error(await run(selector(detail) + "?.textContent"), await run(selector(bar) + "?.textContent"));
        throw error;
    }
    await click(detail + " .file button", "Ver");
    const viewer = pane("fixture.png");
    await waitFor(selector(viewer + " .document-viewer img") + "?.src.startsWith('blob:')");
    assert.ok(await run(selector(viewer) + ".classList.contains('maximized')"));
    await command("fixture.png", "Cerrar");
    await waitFor("!" + selector(viewer));
    await active("Movimiento #7");
    await click(detail + " footer button", "Editar movimiento");
    const editor = pane("Editar movimiento #7");
    const title = editor + " input[id$='-titulo']";
    await waitFor(selector(title));
    await fill(title, "Rechazo de movimiento", true);
    await click(editor + " button[type=submit]");
    await waitFor(selector(editor + " footer [role=alert]"));
    assert.equal(await run(selector(title) + ".value"), "Rechazo de movimiento");
    await fill(title, "Movimiento corregido", true);
    const agendaCheck = editor + " input[type=checkbox]";
    await run(selector(agendaCheck) + ".scrollIntoView({block:'center'})");
    await click(agendaCheck);
    await waitFor(selector(editor + " .agenda-fields input[type=number]"));
    await waitFor(selector(editor + " .agenda-fields option[value='2']"));
    const camposAgenda = editor + " .agenda-fields";
    assert.match(await run(selector(camposAgenda) + ".textContent"), /Fin calculado/);
    assert.match(await run(selector(camposAgenda) + ".textContent"), /Visibilidad/);
    assert.match(await run(selector(camposAgenda) + ".textContent"), /Sincronizar con Google/);
    const setSelect = (label, value) => run(`(() => {
        const el = [...document.querySelectorAll(${JSON.stringify(camposAgenda + " label")})]
            .find(label => label.textContent.trim().startsWith(${JSON.stringify(label)}))?.querySelector("select");
        if (!el) throw new Error("Falta el selector " + ${JSON.stringify(label)});
        el.value = ${JSON.stringify(value)};
        el.dispatchEvent(new Event("change", { bubbles: true }));
    })()`);
    const check = label => run(`[...document.querySelectorAll(${JSON.stringify(camposAgenda + " label")})]
        .find(el => el.textContent.trim() === ${JSON.stringify(label)})?.querySelector("input")?.click()`);
    await setSelect("Tipo de agendamiento", "2");
    await check("Aviso por email");
    await waitFor(selector(camposAgenda) + ".textContent.includes('Usuario notificado')");
    await setSelect("Usuario notificado", "1");
    await check("Sincronizar con Google al guardar");
    await waitFor(selector(camposAgenda) + ".textContent.includes('Cuenta Google vinculada')");
    await setSelect("Cuenta Google vinculada", "1");
    await click(editor + " button[type=submit]");
    await waitFor("!" + selector(editor));
    await click(task(first));
    await active(first);
    await waitFor(selector(expediente + " .movements") + "?.textContent.includes('Movimiento corregido')");
    await click(expediente + " .tabs button", "Agenda");
    await waitFor(selector(expediente + " .agenda-expediente article") + "?.textContent.includes('Movimiento corregido · Google simulado')");
    assert.equal(await run("Boolean(" + selector(expediente + " .movements") + ")"), false);
    await click(task("Gestiones V2"));
    await active("Gestiones V2");
    const judicial = "Judicial de prueba " + "X".repeat(180);
    await click(list + ' button[aria-label="Abrir ficha de ' + judicial + '"]');
    await waitFor(selector(pane(judicial) + " .tabs button"));
    const surface = await box(pane(judicial));
    const close = await box(pane(judicial) + " button[aria-label=Cerrar]");
    assert.ok(close.x + close.w <= surface.x + surface.w);
    assert.equal(await run(selector(pane(judicial) + " .window-title") + ".title"), judicial);
    await click(pane(judicial) + " .tabs button", "Movimientos");
    const dextra = pane(judicial) + " .movement-actions button";
    await waitFor(selector(dextra));
    dialog = null;
    const request = click(dextra, "Sincronizar Dextra");
    for (let i = 0; i < 40 && !dialog; i++)
        await new Promise(resolve => setTimeout(resolve, 60));
    assert.match(dialog?.message ?? "", /Importar 1 actuaciones/);
    await send("Page.handleJavaScriptDialog", { accept: true });
    await request;
    await waitFor(selector(pane(judicial) + " .movements") + "?.textContent.includes('Actuación importada')");
    await click(dextra, "Sincronizar Dextra");
    await waitFor(selector(pane(judicial) + " .movement-actions [role=status]") + "?.textContent.includes('No hay actuaciones nuevas')");
    console.log("Movimientos: scroll contenido, detalle, edición Hybrid rechazada y guardada. Dextra simulado: previsualización, importación y segunda consulta sin duplicado.");
}
try {
    const { targetId } = await send("Target.createTarget", { url: "about:blank" });
    ({ sessionId: session } = await send("Target.attachToTarget", { targetId, flatten: true }));
    await send("Emulation.setDeviceMetricsOverride", { width: 1280, height: 800, deviceScaleFactor: 1, mobile: false });
    if (process.argv.includes("--ficha")) {
        await verifyFicha();
    } else {
    await send("Page.navigate", { url });
    await waitFor(selector(pane("Listado")));
    // An actual circuit round trip establishes that the fixture is interactive.
    for (let attempt = 0; attempt < 15 && await run(selector("[data-page]") + ".textContent") === "1"; attempt++) {
        await click(pane("Listado") + " button", "Página siguiente");
        await new Promise(resolve => setTimeout(resolve, 150));
    }
    await waitFor(selector("[data-page]") + ".textContent === '2'");
    await fill(pane("Listado") + " input", "Filtro conservado");
    await click(pane("Listado") + " button", "Abrir A");
    await waitFor(selector(pane("A")));
    const initialList = await box(pane("Listado"));
    const initialBar = await box(bar);
    const position = await run(`getComputedStyle(${selector(bar)}).position`);
    console.log({ list: initialList, bar: initialBar, position });
    await fill(pane("A") + " input", "Borrador A");
    await command("A", "Minimizar");
    await waitFor(selector(pane("A")) + ".closest('[hidden]') !== null");
    await waitFor(`${selector(task("A"))}?.getAttribute("data-window-status") === "minimized"`);
    await click(pane("Listado") + " button", "Abrir B");
    await active("B");
    // Opening a third record without minimizing B must preserve the earlier windows.
    await click(pane("Listado") + " button", "Abrir C");
    await active("C");
    assert.equal(await run(`document.querySelectorAll('${bar} button').length`), 4);
    assert.ok(await rank("C") > await rank("B") && await rank("B") > await rank("Listado"));
    assert.equal(await run(selector(task("B")) + '.dataset.windowStatus'), "inactive");
    assert.ok(await run(selector(pane("B")) + ".closest('[hidden]') === null"));
    await click(task("A"));
    await active("A");
    assert.equal(await run(selector(pane("A") + " input") + ".value"), "Borrador A");
    await click(task("B"));
    await active("B");
    await click(task("B"));
    assert.equal(await run(`document.querySelectorAll('${bar} button').length`), 4);
    const before = await box(pane("B"));
    await gesture(pane("B") + " [data-workspace-drag]", 25, 15);
    await waitFor(`${selector(pane("B"))}.getBoundingClientRect().x > ${before.x + 10}`);
    const moved = await box(pane("B"));
    await gesture(pane("B") + " [data-workspace-resize]", -25, -20);
    await waitFor(`${selector(pane("B"))}.getBoundingClientRect().width < ${moved.w - 10}`);
    const resized = await box(pane("B"));
    await command("B", "Maximizar");
    await waitFor(`${selector(pane("B"))}.getBoundingClientRect().height > ${resized.h + 10}`);
    await command("B", "Minimizar");
    await click(task("B"));
    await active("B");
    await command("B", "Restaurar");
    await waitFor(`Math.abs(${selector(pane("B"))}.getBoundingClientRect().width - ${resized.w}) < 2`);
    const restored = await box(pane("B"));
    for (const key of ["x", "y", "w", "h"])
        assert.ok(Math.abs(restored[key] - resized[key]) < 2, "Restoration changed " + key);
    await click(task("C"));
    await command("C", "Cerrar");
    await waitFor(`!${selector(task("C"))}`);
    await click(task("Listado"));
    await active("Listado");
    assert.equal(await run(selector("[data-page]") + ".textContent"), "2");
    assert.equal(await run(selector(pane("Listado") + " input") + ".value"), "Filtro conservado");
    assert.ok(await run(selector(pane("Listado")) + ".classList.contains('maximized')"));
    assert.equal(await run(`document.querySelectorAll('${bar} button').length`), 3);
    const finalBar = await box(bar);
    assert.notEqual(position, "fixed");
    assert.ok(initialBar.y >= initialList.bottom - 1 && finalBar.bottom <= 800);
    await send("Emulation.setDeviceMetricsOverride", { width: 1024, height: 480, deviceScaleFactor: 1, mobile: false });
    await waitFor(`window.innerHeight === 480`);
    const shortBar = await box(bar);
    assert.ok(shortBar.bottom <= 480 && shortBar.y >= (await box(pane("Listado"))).bottom - 1);
    await click(task("A"));
    await active("A");
    await command("A", "Minimizar");
    await waitFor(selector(task("A")) + ".dataset.windowStatus === 'minimized'");
    await click("#test-tile");
    await waitFor("!" + selector(pane("Listado")) + ".classList.contains('maximized')");
    const tileList = await box(pane("Listado"));
    const tileB = await box(pane("B"));
    assert.ok(tileList.x + tileList.w <= tileB.x + 1 || tileB.x + tileB.w <= tileList.x + 1 ||
        tileList.bottom <= tileB.y + 1 || tileB.bottom <= tileList.y + 1);
    assert.equal(await run(selector(task("A")) + ".dataset.windowStatus"), "minimized");
    await click("#test-cascade");
    await waitFor(selector(pane("Listado")) + ".getBoundingClientRect().y > " + tileList.y);
    await click(task("A"));
    await active("A");
    assert.equal(await run(selector(pane("A") + " input") + ".value"), "Borrador A");
    assert.equal(await run(selector("[data-page]") + ".textContent"), "2");
    console.log("Workspace browser regression passed.");
    }
} finally {
    if (child.exitCode === null && child.signalCode === null) {
        const exited = once(child, "exit");
        child.kill();
        await exited;
    }
    await rm(profile, { recursive: true, force: true, maxRetries: 4 });
}

