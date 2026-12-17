export async function crearPdf(referencia) {
    return URL.createObjectURL(new Blob([await referencia.arrayBuffer()], { type: "application/pdf" }));
}

export function descargarPdf(url, nombre) {
    const enlace = document.createElement("a");
    enlace.href = url;
    enlace.download = nombre;
    enlace.click();
}

export function liberarPdf(url) {
    URL.revokeObjectURL(url);
}
