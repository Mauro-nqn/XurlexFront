namespace Xurlex.HybridUI.Economia;

public interface IDescargaFiscalNativa
{
    Task<bool> AbrirPdfAsync(string nombre, Stream contenido, CancellationToken ct);
    Task<bool> GuardarAsync(string nombre, Stream contenido, CancellationToken ct);
}
