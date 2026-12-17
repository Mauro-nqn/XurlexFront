export function create(bytes, type) {
    return URL.createObjectURL(new Blob([bytes], { type }));
}

export function release(url) {
    if (url) URL.revokeObjectURL(url);
}

export function download(bytes, name) {
    const url = create(bytes, "application/octet-stream");
    const link = document.createElement("a");
    link.href = url;
    link.download = name;
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => release(url), 30000);
}
