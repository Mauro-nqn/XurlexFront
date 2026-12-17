using Xurlex.HybridUI.Agenda;
using IurixBlazor.Pages;
using Microsoft.AspNetCore.Components.Authorization;
using Xurlex.HybridUI.Workspace;
using IurixBlazor.Components.Movimientos;
using IurixBlazor.Shared.Dtos;

namespace IurixBlazor.Services;

public sealed class GestionesWorkspace(WorkspaceWindowService workspace, AuthenticationStateProvider autenticacion,
    IEnumerable<GestionesExtensiones> extensiones)
{
    public GestionesExtensiones? Extensiones { get; } = extensiones.SingleOrDefault();
    public event Action<int?>? Guardada;
    public event Action<int>? MovimientosCambiados;

    public async Task<bool> PuedeAsync(string permiso)
    {
        var usuario = (await autenticacion.GetAuthenticationStateAsync()).User;
        return usuario.Identity?.IsAuthenticated == true && usuario.HasClaim("Permiso", permiso);
    }

    public void Listado() => AbrirListado("Gestiones V2");

    public void ListadoEscritorio() => AbrirListado("Gestiones · Listado");

    public void ListadoPorPersona(int id, string nombre) =>
        workspace.Open(new("gestiones-v2", $"persona-{id}", $"Gestiones · {nombre}", typeof(GestionesV2),
            new Dictionary<string, object> { [nameof(GestionesV2.PersonaInicial)] = id }, StartMaximized: true));

    private void AbrirListado(string titulo) => workspace.Open(new("gestiones-v2", null, titulo,
        typeof(GestionesV2), StartMaximized: true));

    public void Expediente(int id, string? section = null, string? titulo = null, GestionesRuta? routeRequest = null)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(ExpedienteV2.GestionId)] = id
        };
        if (!string.IsNullOrEmpty(section))
            parameters[nameof(ExpedienteV2.Section)] = section;
        if (routeRequest is not null)
            parameters[nameof(ExpedienteV2.RouteRequest)] = routeRequest;

        var window = workspace.Open(new("expediente-v2", id.ToString(), titulo ?? $"Expediente #{id}",
            typeof(ExpedienteV2), parameters));
        if (!string.IsNullOrEmpty(section) &&
            (!window.Parameters.TryGetValue(nameof(ExpedienteV2.Section), out var previous) || !Equals(previous, section)))
            workspace.UpdateParameters(window, nameof(ExpedienteV2.Section), section);
        if (routeRequest is not null &&
            (!window.Parameters.TryGetValue(nameof(ExpedienteV2.RouteRequest), out var previousRequest) ||
             !Equals(previousRequest, routeRequest)))
            workspace.UpdateParameters(window, nameof(ExpedienteV2.RouteRequest), routeRequest);
    }

    public void Editor(int? id = null)
    {
        var parameters = new Dictionary<string, object>();
        if (id.HasValue)
            parameters[nameof(CrearEditarGestion.Id)] = id.Value;

        workspace.Open(new("gestiones-editor", id?.ToString(),
            id.HasValue ? $"Editar gestión #{id}" : "Nueva gestión", typeof(CrearEditarGestion), parameters,
            AllowMultiple: !id.HasValue));
    }

    public void NotificarGuardado(int? id) => Guardada?.Invoke(id);

    public void MovimientoDetalle(GestionDto gestion, int proceso, int id, string? seccion = null)
    {
        var ventana = workspace.Open(new("movimiento-detalle", id.ToString(), $"Movimiento #{id}", typeof(MovimientoDetailDrawer),
            new Dictionary<string, object> { ["MovimientoId"] = id, ["ProcesoId"] = proceso,
                ["Tipo"] = gestion.TipoGestion, ["Gestion"] = gestion }));
        if (seccion is not null)
            workspace.UpdateParameters(ventana, nameof(MovimientoDetailDrawer.Enfocar), (seccion, Guid.NewGuid()));
    }

    public void MovimientoEditor(GestionDto gestion, int? id)
    {
        if (Extensiones is not { } extensiones)
            return;
        var parametros = new Dictionary<string, object> { ["Context"] = gestion };
        if (id.HasValue)
            parametros["Id"] = id.Value;
        workspace.Open(new("movimiento-editor", id?.ToString() ?? $"nuevo-{gestion.Id}",
            id.HasValue ? $"Editar movimiento #{id}" : "Nuevo movimiento", extensiones.MovimientoEditor, parametros));
    }

    public void NuevoEventoDesdeAcceso()
    {
        var agenda = workspace.Windows.FirstOrDefault(w => w.Descriptor.Module == "agenda-v2")
            ?? AgendaRoute.AbrirEn(workspace);
        AgendaEvento(origen: agenda, desdeAcceso: true);
    }

    public void AgendaEvento(int? id = null, int? gestionId = null, int? movimientoId = null, string? titulo = null,
        DateOnly? fecha = null, TimeOnly? hora = null, int? personaId = null,
        WorkspaceWindowState? origen = null, bool desdeAcceso = false)
    {
        var parametros = new Dictionary<string, object>();
        if ((origen ?? workspace.Active) is { } ventanaOrigen) parametros[nameof(AgendaFormulario.Origen)] = ventanaOrigen;
        if (id.HasValue) parametros[nameof(AgendaFormulario.Id)] = id.Value;
        if (gestionId.HasValue) parametros[nameof(AgendaFormulario.GestionInicial)] = gestionId.Value;
        if (movimientoId.HasValue) parametros[nameof(AgendaFormulario.MovimientoInicial)] = movimientoId.Value;
        if (titulo is not null) parametros[nameof(AgendaFormulario.TituloInicial)] = titulo;
        if (personaId.HasValue) parametros[nameof(AgendaFormulario.PersonaInicial)] = personaId.Value;
        if (fecha.HasValue) parametros[nameof(AgendaFormulario.FechaInicial)] = fecha.Value;
        if (hora.HasValue) parametros[nameof(AgendaFormulario.HoraInicial)] = hora.Value;
        workspace.Open(new("agenda-evento", desdeAcceso ? "nuevo-acceso" : id?.ToString(),
            id.HasValue ? "Evento de Agenda" : "Nuevo evento", typeof(AgendaFormulario), parametros,
            AllowMultiple: !id.HasValue && !desdeAcceso, InitialWidth: 720));
    }

    public void NotificarMovimientos(int gestionId) => MovimientosCambiados?.Invoke(gestionId);

    public void VerAdjunto(ArchivoMovimientoDto archivo, bool editar = false)
    {
        if (Path.GetExtension(archivo.Nombre).ToLowerInvariant() is ".docx" or ".rtf")
        {
            AbrirCollabora("adjuntos", archivo.Id, archivo.Nombre, editar);
            return;
        }
        workspace.Open(new("visor-adjunto", archivo.Id.ToString(), archivo.Nombre, typeof(VisorAdjunto),
            new Dictionary<string, object> { [nameof(VisorAdjunto.Archivo)] = archivo }, StartMaximized: true));
    }

    public void AbrirCollabora(string tipo, int? id, string titulo, bool editar = true, int? movimientoId = null, int? gestionId = null, CollaboraEscritoDto? modelo = null)
    {
        var parametros = new Dictionary<string, object> { [nameof(CollaboraDesktop.Tipo)] = tipo, [nameof(CollaboraDesktop.Editar)] = editar };
        if (id.HasValue) parametros[nameof(CollaboraDesktop.Id)] = id.Value;
        if (movimientoId.HasValue) parametros[nameof(CollaboraDesktop.MovimientoId)] = movimientoId.Value;
        if (gestionId.HasValue) parametros[nameof(CollaboraDesktop.GestionId)] = gestionId.Value;
        if (modelo is not null)
        {
            parametros[nameof(CollaboraDesktop.ModeloId)] = modelo.Id;
            parametros[nameof(CollaboraDesktop.TituloInicial)] = modelo.Titulo;
        }
        workspace.Open(new("collabora", id.HasValue ? $"{tipo}-{id}-{editar}" : $"nuevo-{movimientoId}", titulo,
            typeof(CollaboraDesktop), parametros, StartMaximized: true));
    }

    public void CerrarDetalleMovimiento(int id)
    {
        var detalle = workspace.Windows.FirstOrDefault(window => window.Descriptor.Module == "movimiento-detalle"
            && window.Descriptor.Entity == id.ToString());
        if (detalle is not null)
            workspace.Remove(detalle);
    }

    public bool MovimientoEnEdicion(int id) => workspace.Windows.Any(window =>
        window.Descriptor.Module == "movimiento-editor" && window.Descriptor.Entity == id.ToString());
}

public sealed record GestionesRuta(int Page, int PageSize, string? Query, Guid NavigationId);
