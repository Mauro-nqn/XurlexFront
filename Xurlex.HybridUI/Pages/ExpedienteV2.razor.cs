using IurixBlazor.Presentation.Gestiones;
using IurixBlazor.Services;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using Microsoft.AspNetCore.Components;
using System.Net;
using Microsoft.JSInterop;
using IurixBlazor.Shared.Helpers;
using Microsoft.Extensions.Logging;
using IurixBlazor.Components.Movimientos;

namespace IurixBlazor.Pages;

public partial class ExpedienteV2 : IDisposable
{
    [Parameter] public int GestionId { get; set; }
    [Parameter] public string? Section { get; set; }
    [Parameter] public GestionesRuta? RouteRequest { get; set; }
    [Inject] private GestionService GestionService { get; set; } = default!;
    [Inject] private IApiRequestSender Sender { get; set; } = default!;
    [Inject] private JurisdiccionService Jurisdicciones { get; set; } = default!;
    [Inject] private CircunscripcionService Circunscripciones { get; set; } = default!;
    [Inject] private JuzgadoService Juzgados { get; set; } = default!;
    [Inject] private SecretariaService Secretarias { get; set; } = default!;
    [Inject] private TipoProcesoService TiposProceso { get; set; } = default!;
    [Inject] private ILogger<ExpedienteV2> Logger { get; set; } = default!;

    private GestionDto? Gestion;
    private bool Loading = true;
    private string? Error;
    private string? ProcessError;
    private Dictionary<string, string?> ProcessFields = new();
    private List<MovimientoListadoDto> Movements = new();
    private bool MovementsLoading;
    private string? MovementsError;
    private string? DraftSearch;
    private string? AppliedSearch;
    private int Page = 1;
    private int PageSize = 25;
    private int Total;
    [Inject] private DextraService Dextra { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    private bool PuedeSincronizar, Sincronizando, Eliminando;
    private string? EstadoAccion;

    private int ContextVersion;
    private int MovementsVersion;
    private int ProcessVersion;
    private bool Disposed;
    private CancellationTokenSource? QueryCancellation;
    private static readonly (string Key, string Label)[] Tabs =
        [("resumen", "Resumen"), ("movimientos", "Movimientos"), ("partes", "Partes"), ("agenda", "Agenda")];
    [Inject] private GestionesWorkspace Ventanas { get; set; } = default!;
    private string ActiveSection = "resumen";
    private string? _previousSection;
    private int _previousId;
    private GestionesRuta? _previousRouteRequest;
    private string ActivityId => $"activity-{GestionId}";
    private string MovementSearchId => $"movement-search-{GestionId}";

    protected override void OnInitialized()
    {
        Ventanas.Guardada += RefreshOnSave;
        Ventanas.MovimientosCambiados += ActualizarMovimientos;
    }

    private void ActualizarMovimientos(int gestionId)
    {
        if (gestionId != GestionId || Disposed || ActiveSection is not ("resumen" or "movimientos"))
            return;
        _ = InvokeAsync(async () =>
        {
            await LoadMovements();
            if (!Disposed) StateHasChanged();
        });
    }

    private void EditGestion() => Ventanas.Editor(GestionId);

    private void RefreshOnSave(int? id)
    {
        if (id != GestionId || Disposed)
            return;
        _ = InvokeAsync(async () =>
        {
            await ReloadCore(actualizarFicha: true);
            if (!Disposed) StateHasChanged();
        });
    }

    private Task ChangeSection(string section)
    {
        if (ActiveSection == section) return Task.CompletedTask;
        ActiveSection = section;
        Page = 1;
        DraftSearch = AppliedSearch = null;
        return Reload();
    }
    private string Title => Gestion == null ? "Expediente" : GestionDisplay.Title(Gestion);
    private int? ProcessId => Gestion?.TipoGestion == "Judicial" ? Gestion.ProcesoJudicial?.Id : Gestion?.ProcesoExtrajudicial?.Id;

    protected override Task OnParametersSetAsync()
    {
        if (GestionId == _previousId && Section == _previousSection && RouteRequest == _previousRouteRequest)
            return Task.CompletedTask;

        if (Section == "movimientos" && RouteRequest is { } route && !ReferenceEquals(_previousRouteRequest, route))
        {
            Page = route.Page;
            PageSize = route.PageSize;
            DraftSearch = AppliedSearch = route.Query;
        }

        _previousId = GestionId;
        _previousSection = Section;
        _previousRouteRequest = RouteRequest;
        ActiveSection = string.IsNullOrWhiteSpace(Section) ? "resumen" : Section.ToLowerInvariant();
        return Reload();
    }
    private Task Reload() => ReloadCore(actualizarFicha: false);

    private async Task ReloadCore(bool actualizarFicha)
    {
        var version = ++ContextVersion;
        ++MovementsVersion;
        ++ProcessVersion;
        QueryCancellation?.Cancel();
        Error = null;
        var id = GestionId;
        try
        {
            if (id <= 0) { Gestion = null; Error = "Identificador de gestión inválido."; return; }
            if (actualizarFicha || Gestion?.Id != id)
            {
                if (!actualizarFicha)
                {
                    Loading = true;
                    Gestion = null;
                    ProcessFields = new();
                }
                var item = await GestionService.ObtenerPorIdAsync(id);
                if (Disposed || version != ContextVersion) return;
                if (item == null) { Error = "La gestión no existe o ya no está disponible."; return; }
                Gestion = item;
            }
            Loading = false;
            var tasks = new List<Task>();
            if (ActiveSection == "resumen") tasks.Add(LoadProcessFields());
            if (ActiveSection is "resumen" or "movimientos") tasks.Add(LoadMovements());
            if (ActiveSection == "movimientos") tasks.Add(CargarDextra(version));
            await Task.WhenAll(tasks);
        }
        catch (Exception ex)
        {
            if (!Disposed && version == ContextVersion)
            {
                Logger.LogWarning(ex, "No se pudo cargar la ficha de gestión {GestionId}", id);
                Error = Message(ex, "No se pudo cargar la ficha del expediente.");
            }
        }
        finally { if (!Disposed && version == ContextVersion) Loading = false; }
    }

    private async Task LoadProcessFields()
    {
        var item = Gestion;
        var version = ++ProcessVersion;
        ProcessError = null;
        ProcessFields = new();
        if (item?.TipoGestion != "Judicial" || item.ProcesoJudicial is not { } judicial) return;
        try
        {
            var fields = new Dictionary<string, string?>();
            if (judicial.TipoProcesoId > 0) fields["Tipo de proceso"] = (await TiposProceso.ObtenerPorIdAsync(judicial.TipoProcesoId))?.Nombre;
            if (judicial.JurisdiccionId.HasValue) fields["Jurisdicción"] = (await Jurisdicciones.ObtenerPorIdAsync(judicial.JurisdiccionId.Value))?.Nombre;
            if (judicial.CircunscripcionId.HasValue) fields["Circunscripción"] = (await Circunscripciones.ObtenerPorIdAsync(judicial.CircunscripcionId.Value))?.Nombre;
            int? juzgadoId = judicial.JuzgadoId;
            if (judicial.SecretariaId.HasValue)
            {
                var secretaria = await Secretarias.ObtenerPorIdAsync(judicial.SecretariaId.Value);
                fields["Secretaría"] = secretaria?.Nombre;
                juzgadoId ??= secretaria?.JuzgadoId;
                if (!string.IsNullOrWhiteSpace(secretaria?.JuzgadoNombre)) fields["Juzgado"] = secretaria.JuzgadoNombre;
            }
            if (juzgadoId.HasValue && !fields.ContainsKey("Juzgado")) fields["Juzgado"] = (await Juzgados.ObtenerPorIdAsync(juzgadoId.Value))?.Nombre;
            if (!Disposed && version == ProcessVersion && Gestion?.Id == item.Id) ProcessFields = fields;
        }
        catch (Exception ex)
        {
            if (!Disposed && version == ProcessVersion)
            {
                Logger.LogWarning(ex, "No se pudieron resolver los catálogos del proceso {GestionId}", item.Id);
                ProcessError = Message(ex, "No se pudieron completar los datos del organismo. Los datos principales siguen disponibles.");
            }
        }
    }

    private async Task LoadMovements()
    {
        var version = ++MovementsVersion;
        QueryCancellation?.Cancel();
        QueryCancellation?.Dispose();
        QueryCancellation = new();
        var ct = QueryCancellation.Token;
        MovementsLoading = true;
        MovementsError = null;
        Movements = new();
        var process = ProcessId;
        var summary = ActiveSection == "resumen";
        try
        {
            if (Gestion == null || !process.HasValue)
            { MovementsError = "No hay un proceso asociado disponible para consultar movimientos."; return; }
            // Servicio sin estado: usa el sender scoped existente, sin cambiar Program ni el transporte V1.
            var result = await new ExpedienteConsultaService(Sender, Logger).ObtenerMovimientosAsync(
                Gestion.TipoGestion, process.Value, Page, summary ? 3 : PageSize, summary ? null : AppliedSearch, ct);
            if (Disposed || version != MovementsVersion) return;
            Movements = result.Items;
            Total = result.Total;
            Page = result.Page;
            if (!summary && Page > Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize)))
            {
                Page = Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
                await LoadMovements();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!Disposed && version == MovementsVersion)
            {
                Logger.LogWarning(ex, "No se pudieron consultar movimientos de la gestión {GestionId}", GestionId);
                MovementsError = Message(ex, "No se pudieron cargar los movimientos.");
            }
        }
        finally { if (!Disposed && version == MovementsVersion) MovementsLoading = false; }
    }

    private Task SearchMovements()
    {
        AppliedSearch = string.IsNullOrWhiteSpace(DraftSearch) ? null : DraftSearch.Trim();
        Page = 1;
        return NavigateList();
    }
    private Task ClearSearch() { DraftSearch = null; return SearchMovements(); }
    private Task ChangePage(int page)
    {
        if (MovementsLoading || page < 1 || page > Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize))) return Task.CompletedTask;
        Page = page; return NavigateList();
    }
    private Task ChangeSize(int size)
    {
        if (MovementsLoading || size is not (25 or 50 or 100)) return Task.CompletedTask;
        PageSize = size; Page = 1; return NavigateList();
    }
    private Task NavigateList() => LoadMovements();
    private void ViewMovement(int id) => ViewMovement(id, null);

    private void ViewMovement(int id, string? seccion)
    {
        if (Gestion is { } gestion && ProcessId is int proceso)
            Ventanas.MovimientoDetalle(gestion, proceso, id, seccion);
    }

    private void EditarMovimiento(int id)
    {
        if (Gestion is { } gestion)
            Ventanas.MovimientoEditor(gestion, id);
    }

    private void NuevoMovimiento()
    {
        if (Gestion is { } gestion)
            Ventanas.MovimientoEditor(gestion, null);
    }

    private async Task CargarDextra(int version)
    {
        PuedeSincronizar = false;
        if (Gestion?.TipoGestion != "Judicial" || ProcessId is not int proceso)
            return;
        try
        {
            var datos = await GestionService.ObtenerDatosProcesoAsync("Judicial", proceso);
            if (!Disposed && version == ContextVersion)
                PuedeSincronizar = datos is not null && ((datos.JuzgadoAplicacionDextraId ?? 0) > 0
                    || !string.IsNullOrWhiteSpace(datos.JuzgadoDextraAplicacionExacta));
        }
        catch (Exception ex)
        {
            Logger.LogWarning("No se pudo comprobar la configuración de Dextra: {Tipo}", ex.GetType().Name);
        }
    }

    private async Task SincronizarDextra()
    {
        if (Sincronizando || !PuedeSincronizar || ProcessId is not int proceso
            || !await Ventanas.PuedeAsync(Permisos.Gestiones.Editar))
            return;
        if (Sincronizando) return;
        Sincronizando = true;
        EstadoAccion = "Consultando las actuaciones de Dextra…";
        try
        {
            var preview = await Dextra.SyncUnoAsync(proceso, preview: true);
            if (Disposed) return;
            if (preview is null)
            {
                EstadoAccion = "Dextra no devolvió el resumen de la consulta.";
                return;
            }
            if (preview.Nuevos == 0)
            {
                EstadoAccion = "No hay actuaciones nuevas para importar.";
                return;
            }
            if (!await WorkspaceDialogs.ConfirmAsync("Sincronizar Dextra", $"¿Importar {preview.Nuevos} actuaciones nuevas en este expediente?", "Importar"))
            {
                EstadoAccion = "Importación cancelada.";
                return;
            }
            if (Disposed) return;
            EstadoAccion = "Importando actuaciones…";
            StateHasChanged();
            var resultado = await Dextra.SyncUnoAsync(proceso);
            EstadoAccion = resultado is null ? "Dextra no devolvió el resumen de la importación."
                : $"Importadas: {resultado.Nuevos}. Actuaciones consultadas: {resultado.Total}.";
            if (!Disposed) await LoadMovements();
        }
        catch (HttpRequestException ex) { EstadoAccion = ex.StatusCode.HasValue ? ex.Message : "No se pudo conectar con la API de Xurlex."; }
        catch (OperationCanceledException) { EstadoAccion = "Se agotó el tiempo de espera de la API de Xurlex. Revisá el listado antes de volver a importar."; }
        catch (System.Text.Json.JsonException) { EstadoAccion = "La API de Xurlex devolvió un resumen de Dextra con formato inesperado."; }
        finally { Sincronizando = false; }
    }

    private async Task VerEscritoMovimiento(int id)
    {
        try
        {
            var escrito = await new MovimientoContextoV2Service(Sender).EscritoVinculadoAsync(id, CancellationToken.None);
            if (escrito?.Formato is "rtf" or "docx")
                Ventanas.AbrirCollabora("escritos", escrito.Id, escrito.Titulo, editar: false);
            else
                ViewMovement(id);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException)
        {
            EstadoAccion = "No se pudo consultar el escrito asociado.";
        }
    }

    private async Task EliminarMovimiento(int id)
    {
        if (Eliminando || !Movements.Any(item => item.Id == id)
            || !await Ventanas.PuedeAsync(Permisos.Gestiones.Eliminar))
            return;
        if (Eliminando) return;
        if (Ventanas.MovimientoEnEdicion(id))
        {
            EstadoAccion = "Cerrá el editor de ese movimiento antes de eliminarlo.";
            return;
        }
        Eliminando = true;
        try
        {
            if (!await WorkspaceDialogs.ConfirmAsync("Eliminar movimiento", "¿Eliminar este movimiento y sus datos asociados?", "Eliminar")) return;
            using var respuesta = await Sender.SendAsync(HttpMethod.Delete, $"api/movimiento/{id}");
            respuesta.EnsureSuccessStatusCode();
            Ventanas.CerrarDetalleMovimiento(id);
            EstadoAccion = "Movimiento eliminado.";
            await LoadMovements();
        }
        catch (HttpRequestException) { EstadoAccion = "No se pudo eliminar el movimiento. Revisá la conexión y los permisos."; }
        finally { Eliminando = false; }
    }

    private static string Message(Exception ex, string fallback) => ex is HttpRequestException { StatusCode: HttpStatusCode.NotFound }
        ? "El registro no existe o ya no está disponible."
        : ex is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden }
            ? "La sesión venció o no tenés autorización para consultar estos datos."
            : fallback;
    public void Dispose()
    {
        Ventanas.Guardada -= RefreshOnSave;
        Ventanas.MovimientosCambiados -= ActualizarMovimientos;
        Disposed = true;
        ++ContextVersion; ++MovementsVersion; ++ProcessVersion;
        QueryCancellation?.Cancel(); QueryCancellation?.Dispose();
    }
}
