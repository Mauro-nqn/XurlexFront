import { showDialog } from "./collabora-desktop.js";

export function mostrar(dialog, local) {
    if (!dialog?.isConnected || dialog.open) return;
    if (!local) {
        showDialog(dialog);
        return;
    }
    const cancel = dialog.querySelector("[data-cancel]");
    const actions = Array.from(dialog.querySelectorAll("button"));
    dialog.addEventListener("keydown", event => {
        if (event.key !== "Tab" || !actions.length) return;
        const first = actions[0];
        const last = actions[actions.length - 1];
        if (event.shiftKey && document.activeElement === first) {
            event.preventDefault();
            last.focus();
        } else if (!event.shiftKey && document.activeElement === last) {
            event.preventDefault();
            first.focus();
        }
    });
    dialog.show();
    cancel?.focus();
}
