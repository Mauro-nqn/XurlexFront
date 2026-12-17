using IurixBlazor.Shared.Dtos;

namespace IurixBlazor.Presentation.Gestiones;

// Solo presentación. Los filtros se envían a la API, nunca se aplican a Items.
public sealed record GestionesFiltersState
{
    public string? NombreProceso { get; set; }
    public int? PersonaId { get; set; }
    public int? ResponsableId { get; set; }
    public string? Tipo { get; set; }
    public int? EstadoId { get; set; }
    public bool Any => !string.IsNullOrWhiteSpace(NombreProceso) || PersonaId.HasValue ||
        ResponsableId.HasValue || !string.IsNullOrWhiteSpace(Tipo) || EstadoId.HasValue;
}

public sealed record GestionFilterChip(string Key, string Label);

public sealed class GestionesViewState
{
    public GestionesFiltersState Draft { get; set; } = new();
    public GestionesFiltersState Applied { get; set; } = new();
    public List<GestionDto> Items { get; set; } = new();
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int Total { get; set; }
    public bool Loading { get; set; } = true;
    public string? Error { get; set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public static class GestionDisplay
{
    public static string Title(GestionDto g) => Text(g.TipoGestion == "Judicial"
        ? g.ProcesoJudicial?.Caratula : g.ProcesoExtrajudicial?.Tipo, $"Gestión #{g.Id}");
    public static string? Status(GestionDto g) => g.TipoGestion == "Judicial"
        ? g.ProcesoJudicial?.EstadoNombre : g.ProcesoExtrajudicial?.EstadoNombre;
    public static string Text(string? value, string fallback = "—") =>
        string.IsNullOrWhiteSpace(value) ? fallback : value;
}
