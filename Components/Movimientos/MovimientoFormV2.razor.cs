using IurixBlazor.Presentation.Movimientos;
using IurixBlazor.Services;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using IurixBlazor.Shared.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Text.Json;
using Xurlex.HybridUI.Workspace;

namespace IurixBlazor.Components.Movimientos;

public class MovimientoFormV2Base : MovimientoCrearEditarBase, IDisposable
{
    [Parameter, EditorRequired] public GestionDto Context { get; set; } = new();
    [Parameter] public string ReturnPath { get; set; } = "";
    [Inject] protected IApiRequestSender Sender { get; set; } = default!;
    [Inject] private WorkspaceWindowService Workspace { get; set; } = default!;
    [Inject] private GestionesWorkspace Gestiones { get; set; } = default!;
    [CascadingParameter] protected WorkspaceWindowState? Window { get; set; }
    private string? Initial;
    protected override bool UsaAgendaLegada => false;
    protected bool Ready, SavingV2, PuedeAgendar;
    private bool AbrirAgenda;
    protected void PrepararAgendamiento() => AbrirAgenda = PuedeAgendar;
    protected void LimpiarAgendamiento() => AbrirAgenda = false;
    protected string? FormError, Notice, TemplateSearch;
    protected List<EscritoDto> Templates = new();
    protected string SavedEditUrl => $"/gestiones-v2/{Context.Id}/movimientos/{MovimientoId}/editar" + ActualNav.ToAbsoluteUri(ReturnPath).Query;
    private NavigationManager ActualNav = default!;
    private MovimientoV2Navigation Navigation = default!;
    private MovimientoV2Feedback Feedback = default!;
    private bool FeedbackError;
    private string DraftKey => $"movimiento_v2_{Context.Id}_{Id?.ToString() ?? "nuevo"}";

    protected override async Task OnInitializedAsync()
    {
        var permiso = IurixBlazor.Shared.Helpers.Permisos.Gestiones.Editar;
        if (!await Gestiones.PuedeAsync(permiso))
        {
            FormError = "No tenés permiso para editar movimientos.";
            return;
        }
        if (Window is not null)
        {
            MovimientoTemporalService = new MovimientoTemporalService();
            EditorInfoService = new EditorInfoService();
            Window.CloseGuard.HasChanges = TieneCambios;
            Window.CloseGuard.Busy = () => SavingV2;
        }
        PuedeAgendar = await Gestiones.PuedeAsync(Permisos.Agenda.Ver) &&
            await Gestiones.PuedeAsync(Permisos.Agenda.Crear);
        ActualNav = Nav;
        var processId = Context.TipoGestion == "Judicial" ? Context.ProcesoJudicial?.Id : Context.ProcesoExtrajudicial?.Id;
        if (!processId.HasValue) { FormError = "No hay proceso asociado disponible."; return; }
        Tipo = Context.TipoGestion; TipoProceso = Tipo; ProcesoId = processId; GestionId = Context.Id;
        Navigation = new(ActualNav, Tipo, processId.Value); Nav = Navigation;
        Feedback = new(JS, () => FeedbackError = true); JS = Feedback;
        try
        {
            var api = new MovimientoContextoV2Service(Sender);
            MovimientoDto? original = null;
            if (Id.HasValue)
            {
                original = await api.GetAsync<MovimientoDto>($"api/movimiento/{Id}");
                if (original == null || !MovimientoContextoV2Service.Pertenece(original, Tipo, processId.Value))
                { FormError = "El movimiento no pertenece a este expediente o ya no está disponible."; return; }
            }
            await base.OnInitializedAsync();
            Modelo.PreservarAgenda = true;
            if (original != null) { Modelo.DescripcionManual = original.DescripcionManual; Modelo.EscritoBaseId = original.EscritoBaseId; }
            var saved = Window is null ? await JS.InvokeAsync<string?>("sessionStorage.getItem", DraftKey) : null;
            if (!string.IsNullOrWhiteSpace(saved))
            {
                var draft = JsonSerializer.Deserialize<MovimientoDraft>(saved);
                if (draft != null) Restore(draft);
                await JS.InvokeVoidAsync("sessionStorage.removeItem", DraftKey);
                Notice = "Se restauraron los datos del formulario después de abrir el editor.";
            }
            if (Modelo.EscritoBaseId.HasValue)
            {
                var template = await EscritoService.ObtenerEscritoPorIdAsync(Modelo.EscritoBaseId.Value);
                if (template != null) Templates.Add(template);
            }
            Ready = true;
            Initial = EstadoActual();
        }
        catch (Exception) { FormError = "No se pudo preparar el formulario. Revisá conexión y sesión antes de volver a intentarlo."; }
    }
    protected override Task OnAfterRenderAsync(bool firstRender) => Ready ? base.OnAfterRenderAsync(firstRender) : Task.CompletedTask;
    protected async Task VolverV2()
    {
        if (Window is not null)
        {
            if (SavingV2 || (TieneCambios() && !await JS.InvokeAsync<bool>("confirm", "¿Descartar los cambios del movimiento?")))
                return;
            Workspace.Remove(Window);
            return;
        }
        if (Ready) Volver(); // Limpia temporales mediante la implementación existente.
        (ActualNav ?? Nav).NavigateTo(ReturnPath);
    }
    protected async Task DownloadFileV2(ArchivoTemporalDto file)
    {
        try
        {
            var bytes = file.Contenido;
            if ((bytes == null || bytes.Length == 0) && file.Id is > 0)
                bytes = await new MovimientoContextoV2Service(Sender).ArchivoAsync(file.Id.Value);
            if (bytes == null || bytes.Length == 0) { FormError = "El archivo no contiene datos descargables."; return; }
            await JS.InvokeVoidAsync("downloadFromBytes", Convert.ToBase64String(bytes), file.TipoMime, file.Nombre);
        }
        catch (Exception) { FormError = "No se pudo descargar el archivo."; }
    }
    protected async Task SearchTemplates()
    {
        try
        {
            var selected = Templates.FirstOrDefault(t => t.Id == Modelo.EscritoBaseId);
            var found = (await EscritoService.ObtenerEscritosAsync(1, 20, TemplateSearch)).Items;
            if (selected != null && !found.Any(t => t.Id == selected.Id)) found.Insert(0, selected);
            Templates = found;
        }
        catch (Exception) { FormError = "No se pudieron buscar los modelos de escrito."; }
    }
    protected async Task OpenEditorV2()
    {
        try
        {
            await JS.InvokeVoidAsync("sessionStorage.setItem", DraftKey, JsonSerializer.Serialize(Capture()));
            await JS.InvokeVoidAsync("localStorage.setItem", "gestion_actual", Context.Id.ToString());
            await JS.InvokeVoidAsync("localStorage.setItem", "proceso_actual", ProcesoId!.Value.ToString());
            await JS.InvokeVoidAsync("localStorage.setItem", "tipo_proceso", Tipo);
            await AbrirEditorMovimiento(MovimientoId);
        }
        catch (Exception) { FormError = "No se pudo abrir el editor. Los datos del formulario se conservan."; }
    }
    protected async Task GuardarV2()
    {
        if (!Ready || SavingV2) return;
        var agendar = AbrirAgenda;
        LimpiarAgendamiento();
        var initialDraftKey = DraftKey;
        SavingV2 = true; FormError = null; FeedbackError = false; Navigation.ReturnRequested = false; Feedback.ObserveErrors = true;
        try
        {
            await Guardar();
            if (!Navigation.ReturnRequested || !MovimientoId.HasValue)
            { FormError = "No se completó el guardado. Revisá el mensaje del sistema y los datos del formulario."; return; }
            // El movimiento ya existe: un reintento siempre debe actualizar, nunca crear otro.
            Id = MovimientoId;
            // Las escrituras de archivo ya terminaron; un reintento de agenda no debe reenviarlas.
            ArchivosTemporales.RemoveAll(file => file.Id is null or 0);
            Modelo.Archivos = new();
            try
            {
                var persisted = await new MovimientoContextoV2Service(Sender).GetAsync<MovimientoDto>($"api/movimiento/{MovimientoId}");
                if (persisted != null)
                    ArchivosTemporales = persisted.Archivos.Select(file => new ArchivoTemporalDto { Id = file.Id, MovimientoId = file.MovimientoId, Nombre = file.Nombre, TipoMime = file.TipoMime, Extension = file.Extension, FechaSubida = file.FechaSubida }).ToList();
            }
            catch (Exception) { Notice = "El movimiento se guardó. Los archivos guardados se podrán consultar al volver a abrirlo."; }
            if (FeedbackError) { FormError = "El movimiento se guardó, pero no se completaron todas las operaciones asociadas."; return; }
            Gestiones.NotificarMovimientos(Context.Id);
            if (agendar) Gestiones.AgendaEvento(gestionId: Context.Id, movimientoId: Id, titulo: Modelo.Titulo);
            if (Window is not null)
            {
                Workspace.Remove(Window);
            }
            else
            {
                await JS.InvokeVoidAsync("sessionStorage.removeItem", initialDraftKey);
                ActualNav.NavigateTo(ReturnPath);
            }
        }
        catch (Exception) { FormError = MovimientoId.HasValue ? "El movimiento está guardado. No se pudo completar la operación." : "No se pudo guardar el movimiento. Revisá conexión y sesión."; }
        finally { Feedback.ObserveErrors = false; SavingV2 = false; }
    }

    private string EstadoActual() => JsonSerializer.Serialize(new
    {
        Modelo.Titulo, Modelo.Fecha, Modelo.Detalle, Borrador = Capture(),
        Archivos = ArchivosTemporales.Select(archivo => new { archivo.Id, archivo.Nombre, archivo.FechaSubida })
    });

    private bool TieneCambios() => Ready && Initial != EstadoActual();

    public void Dispose()
    {
        if (Window is null) return;
        Window.CloseGuard.HasChanges = null;
        Window.CloseGuard.Busy = null;
    }

    private MovimientoDraft Capture() => new()
    {
        Descripcion = Modelo.DescripcionManual, EscritoBaseId = Modelo.EscritoBaseId,
        DeletedFileIds = ArchivosMarcadosParaEliminar.ToList()
    };
    private void Restore(MovimientoDraft d)
    {
        Modelo.DescripcionManual = d.Descripcion; Modelo.EscritoBaseId = d.EscritoBaseId;
        ArchivosMarcadosParaEliminar = d.DeletedFileIds;
        ArchivosTemporales.RemoveAll(f => f.Id is > 0 && d.DeletedFileIds.Contains(f.Id.Value));
    }
    public sealed class MovimientoDraft
    {
        public string? Descripcion { get; set; }
        public int? EscritoBaseId { get; set; }
        public List<int> DeletedFileIds { get; set; } = new();
    }
}
