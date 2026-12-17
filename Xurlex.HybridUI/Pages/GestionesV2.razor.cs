using Xurlex.HybridUI.Workspace;
using IurixBlazor.Components.Gestiones;
using IurixBlazor.Presentation.Gestiones;
using IurixBlazor.Services;
using IurixBlazor.Shared.Dtos;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Net;
using Microsoft.Extensions.Logging;

namespace IurixBlazor.Pages;

public partial class GestionesV2 : IDisposable
{
    [Inject] private WorkspaceWindowService WorkspaceAvisos { get; set; } = default!;
    [CascadingParameter] private WorkspaceWindowState? OrigenAviso { get; set; }
    [Inject] private GestionService GestionService { get; set; } = default!;
    [Inject] private PersonaService PersonaService { get; set; } = default!;
    [Inject] private GestionCatalogos Catalogos { get; set; } = default!;
    [Inject] private TipoEstadoProcesoService EstadoService { get; set; } = default!;
    [Inject] private SecretariaService SecretariaService { get; set; } = default!;
    [Inject] private JuzgadoService JuzgadoService { get; set; } = default!;
    [Inject] private GestionesWorkspace Ventanas { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ILogger<GestionesV2> Logger { get; set; } = default!;

    private readonly GestionesViewState State = new();
    private List<PersonaDto> Personas = new();
    private List<UsuarioDto> Responsables = new();
    private List<TipoEstadoProcesoDto> Estados = new();
    private bool CatalogsLoading = true;
    private string? CatalogsError;
    private GestionDto? Selected;
    private bool DetailLoading;
    private bool Deleting;
    private string? DetailError;
    private string? SecretariaNombre;
    private string? JuzgadoNombre;
    private GestionesList? List;
    private int ListRequest;
    private int DetailRequest;
    private bool Disposed;

    [Parameter] public int? PersonaInicial { get; set; }
    protected override Task OnInitializedAsync()
    {
        if (PersonaInicial is { } id)
        {
            State.Applied.PersonaId = id;
            State.Draft.PersonaId = id;
        }
        Ventanas.Guardada += RefreshAfterSave;
        return Task.WhenAll(LoadPage(), LoadCatalogs());
    }

    private void RefreshAfterSave(int? id) => _ = InvokeAsync(async () =>
    {
        var selected = Selected;
        await LoadPage();
        if (!Disposed && selected is not null && Selected is null)
        {
            var item = State.Items.FirstOrDefault(item => item.Id == selected.Id);
            if (item is not null)
                await SelectGestion(item);
        }
        if (!Disposed)
            StateHasChanged();
    });

    private async Task LoadCatalogs()
    {
        CatalogsLoading = true;
        CatalogsError = null;
        try
        {
            var personas = PersonaService.ObtenerPersonasAsync();
            var responsables = Catalogos.ObtenerUsuariosAsync();
            var estados = EstadoService.ObtenerTodosAsync();
            await Task.WhenAll(personas, responsables, estados);
            if (Disposed) return;
            Personas = (await personas).OrderBy(GestionesFilters.PersonName).ToList();
            Responsables = (await responsables).OrderBy(r => r.Apellido).ThenBy(r => r.Nombre).ToList();
            Estados = (await estados).OrderBy(e => e.Nombre).ThenBy(e => e.TipoProceso).ToList();
        }
        catch (Exception ex)
        {
            if (!Disposed)
            {
                Logger.LogWarning(ex, "No se pudieron cargar los catálogos de Gestiones V2");
                CatalogsError = ErrorMessage(ex, "No se pudieron cargar los filtros de cliente, responsable y estado.");
            }
        }
        finally { if (!Disposed) CatalogsLoading = false; }
    }

    private async Task LoadPage()
    {
        var request = ++ListRequest;
        var filters = State.Applied with { };
        var page = State.Page;
        var pageSize = State.PageSize;
        State.Loading = true;
        State.Error = null;
        State.Items = new();
        Selected = null;
        ++DetailRequest;
        try
        {
            var result = await GestionService.ObtenerGestionesPaginadasAsync(page, pageSize,
                filters.ResponsableId, filters.Tipo, filters.NombreProceso, filters.PersonaId, filters.EstadoId);
            if (Disposed || request != ListRequest) return;
            State.Items = result.Items;
            State.Total = result.Total;
            State.Page = result.Page;
            State.PageSize = result.PageSize;
            // Un registro puede desaparecer desde otra sesión entre dos consultas.
            if (State.Page > State.Pages)
            {
                State.Page = State.Pages;
                await LoadPage();
            }
        }
        catch (Exception ex)
        {
            if (!Disposed && request == ListRequest)
            {
                Logger.LogWarning(ex, "No se pudo consultar Gestiones V2");
                State.Error = ErrorMessage(ex, "No se pudieron cargar las gestiones. Volvé a intentarlo.");
            }
        }
        finally { if (!Disposed && request == ListRequest) State.Loading = false; }
    }

    private Task Search()
    {
        State.Draft.NombreProceso = string.IsNullOrWhiteSpace(State.Draft.NombreProceso) ? null : State.Draft.NombreProceso.Trim();
        State.Applied = State.Draft with { };
        State.Page = 1;
        return LoadPage();
    }

    private Task ClearFilters()
    {
        State.Draft = new();
        return Search();
    }

    private Task RemoveFilter(string key)
    {
        // Quitar un chip opera sobre la consulta aplicada, no activa cambios pendientes.
        var filters = State.Applied with { };
        switch (key)
        {
            case "search": filters.NombreProceso = null; break;
            case "client": filters.PersonaId = null; break;
            case "owner": filters.ResponsableId = null; break;
            case "type": filters.Tipo = null; break;
            case "state": filters.EstadoId = null; break;
        }
        State.Draft = filters;
        return Search();
    }

    private IReadOnlyList<GestionFilterChip> ActiveChips
    {
        get
        {
            var f = State.Applied;
            var chips = new List<GestionFilterChip>();
            if (!string.IsNullOrWhiteSpace(f.NombreProceso)) chips.Add(new("search", $"Búsqueda: {f.NombreProceso}"));
            if (f.PersonaId.HasValue)
            {
                var persona = Personas.FirstOrDefault(p => p.Id == f.PersonaId);
                chips.Add(new("client", persona == null ? $"Cliente #{f.PersonaId}" : GestionesFilters.PersonName(persona)));
            }
            if (f.ResponsableId.HasValue)
            {
                var owner = Responsables.FirstOrDefault(r => r.Id == f.ResponsableId);
                chips.Add(new("owner", owner == null ? $"Responsable #{f.ResponsableId}" : $"{owner.Apellido} {owner.Nombre}".Trim()));
            }
            if (!string.IsNullOrWhiteSpace(f.Tipo)) chips.Add(new("type", f.Tipo));
            if (f.EstadoId.HasValue)
            {
                var state = Estados.FirstOrDefault(e => e.Id == f.EstadoId);
                chips.Add(new("state", state == null ? $"Estado #{f.EstadoId}" : $"{state.Nombre} · {state.TipoProceso}"));
            }
            return chips;
        }
    }

    private Task ChangePage(int page)
    {
        if (State.Loading || page < 1 || page > State.Pages) return Task.CompletedTask;
        State.Page = page;
        return LoadPage();
    }

    private Task ChangePageSize(int size)
    {
        if (State.Loading || size is not (25 or 50 or 100)) return Task.CompletedTask;
        State.PageSize = size;
        State.Page = 1;
        return LoadPage();
    }

    private async Task SelectGestion(GestionDto item)
    {
        var request = ++DetailRequest;
        Selected = item;
        DetailLoading = true;
        DetailError = null;
        SecretariaNombre = JuzgadoNombre = null;
        try
        {
            var detail = await GestionService.ObtenerPorIdAsync(item.Id);
            if (Disposed || request != DetailRequest) return;
            if (detail == null)
            {
                DetailError = "La gestión ya no está disponible. Actualizá el listado.";
                return;
            }
            Selected = detail;
            if (detail.TipoGestion == "Judicial" && detail.ProcesoJudicial is { } judicial)
            {
                int? juzgadoId = judicial.JuzgadoId;
                if (judicial.SecretariaId.HasValue)
                {
                    var secretaria = await SecretariaService.ObtenerPorIdAsync(judicial.SecretariaId.Value);
                    if (Disposed || request != DetailRequest) return;
                    SecretariaNombre = secretaria?.Nombre;
                    JuzgadoNombre = secretaria?.JuzgadoNombre;
                    juzgadoId ??= secretaria?.JuzgadoId;
                }
                if (juzgadoId.HasValue && string.IsNullOrWhiteSpace(JuzgadoNombre))
                {
                    var juzgado = await JuzgadoService.ObtenerPorIdAsync(juzgadoId.Value);
                    if (Disposed || request != DetailRequest) return;
                    JuzgadoNombre = juzgado?.Nombre;
                }
            }
        }
        catch (Exception ex)
        {
            if (!Disposed && request == DetailRequest)
            {
                Logger.LogWarning(ex, "No se pudo cargar el detalle de gestión {GestionId}", item.Id);
                DetailError = ErrorMessage(ex, "No se pudo completar el detalle de la gestión.");
            }
        }
        finally { if (!Disposed && request == DetailRequest) DetailLoading = false; }
    }

    private Task RetryDetail() => Selected == null ? Task.CompletedTask : SelectGestion(Selected);
    private async Task CloseDetail()
    {
        var id = Selected?.Id;
        ++DetailRequest;
        Selected = null;
        if (id.HasValue && List != null) await List.FocusRow(id.Value);
    }

    private Task GoToMovements(GestionDto g)
    {
        int? processId = g.TipoGestion == "Judicial" ? g.ProcesoJudicial?.Id : g.ProcesoExtrajudicial?.Id;
        if (processId.HasValue) Ventanas.Expediente(g.Id, "movimientos", GestionDisplay.Title(g));
        return Task.CompletedTask;
    }

    private void Create() => Ventanas.Editor();
    private void OpenExpediente(GestionDto item) => Ventanas.Expediente(item.Id, titulo: GestionDisplay.Title(item));
    private void EditGestion(GestionDto item) => Ventanas.Editor(item.Id);
    private async Task DeleteGestion(GestionDto item)
    {
        if (Deleting) return;
        if (!await WorkspaceAvisos.ConfirmAsync("Confirmar eliminación", $"¿Eliminar la gestión «{GestionDisplay.Title(item)}»? Esta acción utiliza la eliminación existente.", "Confirmar", origin: OrigenAviso, destructive: true)) return;
        Deleting = true;
        try
        {
            await GestionService.EliminarAsync(item.Id, verificarRespuesta: true);
            await LoadPage();
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "No se pudo eliminar la gestión {GestionId}", item.Id);
            if (Selected?.Id == item.Id)
                DetailError = ErrorMessage(ex, "No se pudo eliminar la gestión. Puede tener información relacionada que impide su eliminación.");
        }
        finally { Deleting = false; }
    }
    private static string ErrorMessage(Exception ex, string fallback) => ex is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden }
        ? "La sesión venció o no tenés autorización para consultar estos datos. Volvé a iniciar sesión si corresponde."
        : fallback;

    public void Dispose()
    {
        Ventanas.Guardada -= RefreshAfterSave;
        Disposed = true;
        ++ListRequest;
        ++DetailRequest;
    }
}
