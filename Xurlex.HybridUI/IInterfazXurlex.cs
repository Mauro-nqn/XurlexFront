namespace Xurlex.HybridUI;

public interface IInterfazXurlex
{
    bool EsEscritorio { get; }
    ValueTask<string> ObtenerNombreAsync();
    ValueTask<int> ObtenerUsuarioIdAsync();
    Task CerrarSesionAsync();
    Task AbrirMenuNativoAsync();
    Task RefrescarAutorizacionAsync() => Task.CompletedTask;
}
