namespace IurixBlazor.Shared.Dtos;

public class MovimientoListadoDto
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }
    public string? Titulo { get; set; }
    public string Resumen { get; set; } = string.Empty;
    public bool TieneEscrito { get; set; }
    public int CantidadArchivos { get; set; }
    public bool TieneAgenda { get; set; }
        public int CantidadEventosAgenda { get; set; }
    public DateTime? AgendaFechaAgendadaUtc { get; set; }
}
