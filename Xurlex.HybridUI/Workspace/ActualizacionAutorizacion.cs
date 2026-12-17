namespace Xurlex.HybridUI.Workspace;

public sealed class ActualizacionAutorizacion
{
    private int _pendiente;
    public void Solicitar(bool accesoRestringido = false) =>
        Interlocked.Or(ref _pendiente, accesoRestringido ? 2 : 1);

    public (bool Solicitud, bool Restringido) Consumir()
    {
        var pendiente = Interlocked.Exchange(ref _pendiente, 0);
        return (pendiente != 0, (pendiente & 2) != 0);
    }
}
