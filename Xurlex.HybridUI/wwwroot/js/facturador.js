const shortcuts = new WeakMap();

export function attach(surface) {
    if (!surface || shortcuts.has(surface)) return;
    const handle = event => {
        if (event.key !== "F1" || event.defaultPrevented || event.repeat ||
            event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
        const button = surface.querySelector("[data-buscar-receptor]:enabled");
        if (!button) return;
        event.preventDefault();
        button.click();
    };
    shortcuts.set(surface, handle);
    surface.addEventListener("keydown", handle);
}

export function detach(surface) {
    if (!surface) return;
    const handle = shortcuts.get(surface);
    if (handle) surface.removeEventListener("keydown", handle);
    shortcuts.delete(surface);
}
