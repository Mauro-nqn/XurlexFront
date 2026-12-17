namespace Xurlex.HybridUI;

public interface IExpedientes
{
    Task<bool> VerificarSesionAsync();
    Task<Pagina<Gestion>> BuscarAsync(int page, int pageSize, string? tipo, string? texto);
    Task<Gestion> ObtenerAsync(int id);
    Task<Pagina<Movimiento>> MovimientosAsync(string tipo, int procesoId, int page, int pageSize);
}

public sealed record Pagina<T>(List<T> Items, int Total, int Page, int PageSize);
public sealed record Gestion(int Id, string TipoGestion, string? PersonaNombre, string? ResponsableNombre,
    Proceso? ProcesoJudicial, Proceso? ProcesoExtrajudicial)
{
    public Proceso? Proceso => TipoGestion == "Judicial" ? ProcesoJudicial : ProcesoExtrajudicial;
    public string Titulo => Proceso?.Caratula ?? Proceso?.Materia ?? PersonaNombre ?? $"Gestión {Id}";
}
public sealed record Proceso(int Id, string? Caratula, string? NumeroExpediente, string? Materia, string? EstadoNombre);
public sealed record Movimiento(int Id, DateTime Fecha, string? Titulo, string? Resumen, int CantidadArchivos);
