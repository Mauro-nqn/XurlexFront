export function showDialog(dialog) {
    if (dialog.open) return;
    dialog.oncancel = event => {
        event.preventDefault();
        dialog.querySelector("[data-cancel]")?.click();
    };
    dialog.showModal();
}

export function open(frame, action, token, ttl) {
    if (new URL(action).protocol !== "https:")
        throw new Error("Collabora necesita HTTPS.");
    const form = document.createElement("form");
    form.method = "post";
    form.action = action;
    form.target = frame.name;
    for (const [name, value] of Object.entries({ access_token: token, access_token_ttl: ttl })) {
        const input = document.createElement("input");
        input.type = "hidden";
        input.name = name;
        input.value = value;
        form.append(input);
    }
    document.body.append(form);
    form.submit();
    form.remove();
}
