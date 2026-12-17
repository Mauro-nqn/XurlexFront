using System.Globalization;
using System.Net.Http.Json;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Helpers;
using IurixBlazor.Shared.Enums;

namespace Xurlex.HybridUI.Agenda;

public enum Formato { Horario = 1, DiaCompleto, Vencimiento, Tarea }

public sealed record AgendaEvento(int Id, string Titulo, Formato Formato, EstadoAgenda Estado,
    string? Observaciones, int? TipoAgendamientoId, int? GestionId, int? MovimientoId, int? PersonaId,
    int? ResponsableId, bool EsParaTodos, int[] Visualizadores, DateTimeOffset? InicioUtc, DateTimeOffset? FinUtc,
    DateOnly? DiaInicio, DateOnly? DiaFinExclusivo, bool GoogleRegistrado, int? GoogleUsuarioId,
    DateTimeOffset? GoogleLastSyncUtc, string? PersonaNombre, string? Expediente, string? TipoNombre = null, bool Vencido = false, string? ResponsableNombre = null, string? CreadorNombre = null, string? MovimientoTitulo = null, AgendaRegla[]? Recordatorios = null, int? CreadorUsuarioId = null, DateTimeOffset? UltimaEdicionUtc = null, AgendaCorreoCliente? CorreoCliente = null, bool ParaMi = false, bool CreadoPorMi = false, bool ReciboRecordatorio = false, bool SoloVisibleParaMi = false)
{
    public string VisibilidadTexto => EsParaTodos ? "General del estudio" :
        SoloVisibleParaMi ? "Solo visible para mí" : "Visibilidad compartida";

    public string Participantes => string.Join(" · ", new[] {
        string.IsNullOrWhiteSpace(ResponsableNombre) ? null : $"Responsable: {ResponsableNombre}",
        string.IsNullOrWhiteSpace(CreadorNombre) ? null : $"Creado por: {CreadorNombre}"
    }.OfType<string>());
    public string EstadoVisible => Vencido ? "Vencido" : Estado.ToString();
    public string ColorEstado => Vencido ? "#851c2e" : Estado switch
    {
        EstadoAgenda.Realizado => "#256342",
        EstadoAgenda.Cancelado => "#596473",
        EstadoAgenda.Reprogramado => "#805710",
        _ => "#825320"
    };
    public string Cuando => DiaInicio?.ToString("dd/MM/yyyy") ?? HoraArgentina?.ToString("dd/MM/yyyy HH:mm") ?? "Sin fecha";
    public string TipoVisible => TipoNombre ?? (Formato switch
    {
        Formato.Tarea => "Tarea", Formato.Vencimiento => "Vencimiento", Formato.DiaCompleto => "Todo el día", _ => "Evento"
    });

    public DateTime? HoraArgentina => InicioUtc is { } inicio ? HoraHelper.FromUtcToArUnspecified(inicio) : null;
}

public sealed record AgendaEdicion(string Titulo, Formato Formato, EstadoAgenda Estado,
    string? Observaciones, int? TipoAgendamientoId, int? GestionId, int? MovimientoId, int? PersonaId,
    int? ResponsableId, bool EsParaTodos, int[] Visualizadores, DateTimeOffset? Inicio, DateTimeOffset? Fin,
    DateOnly? DiaInicio, DateOnly? DiaFinExclusivo, AgendaRegla[]? Recordatorios = null, AgendaCorreoCliente? CorreoCliente = null, AgendaConfirmacionCambio? Comunicacion = null);

public sealed record AgendaPreferencias(string Vista = "dayGridMonth", bool Mia = true, string Filtro = "todos",
    int HoraDesde = 8, int HoraHasta = 19, bool FinesDeSemana = true, bool Panel = true,
    bool Destacar = true, bool Descripcion = true, int Anticipacion = 30,
    bool AbrirAlIniciar = false, bool InicioMaximizado = true);
public sealed record AgendaCorreoCliente(bool Habilitado, string Contenido, int[] Minutos, int? PersonaId, string? Email);
public sealed record AgendaPersonaCorreo(string Nombre, string? Email);
public sealed record AgendaComunicacionDestino(string Id, string Nombre, string Email, bool Cliente, DateTimeOffset FechaAnterior, bool DiaAnterior);
public sealed record AgendaEntregaCorreo(long Id, string Destinatario, string Clase, string Estado, DateTimeOffset? EnviadoUtc, DateTimeOffset ProximoUtc);
public sealed record AgendaComunicacionOpciones(DateTimeOffset Actuales, bool Cancelado, bool DiaActual,
    AgendaComunicacionDestino[] Destinatarios, AgendaEntregaCorreo[]? Entregas = null, AgendaComunicacionDestino[]? Verificados = null);
public sealed record AgendaPrevisualizacionCambio(DateTimeOffset? Version, DateTimeOffset? Actual, bool AnteriorDia,
    DateTimeOffset? Nueva, bool NuevaDia, bool Cancelado, AgendaComunicacionDestino[] Destinatarios);
public sealed record AgendaConfirmacionCambio(DateTimeOffset? Version, DateTimeOffset? Actual, DateTimeOffset? Nueva,
    bool Cancelado, AgendaComunicacionDestino[] Destinatarios, string Contenido);
public sealed record AgendaRegla(int Minutos, bool Interno, bool Email, int[] Usuarios);
public sealed record AgendaNotificacion(long Id, int AgendaId, string? Titulo, DateTimeOffset EnviadoUtc, DateTimeOffset? LeidoUtc, DateTimeOffset? ProgramadoUtc = null, DateTimeOffset? InicioEventoUtc = null, DateOnly? DiaEvento = null, int Minutos = 0, string Vigencia = "vigente");
public sealed record AgendaBandeja(int NoLeidas, AgendaNotificacion[] Items, AgendaNotificacion[]? Historial = null);
public sealed record AgendaCuentaGoogle(int Id, string Nombre, string? Email, bool Vinculada);
public sealed record AgendaOpcion(int Id, string Nombre);
public sealed record AgendaOpcionesPagina(AgendaOpcion[] Items, int Total, int Pagina, int Tamano);
public sealed record AgendaPagina(AgendaEvento[] Items, int Total);

public sealed class AgendaV2Client(IApiRequestSender sender)
{
    private const string Ruta = "api/agenda-v2/eventos";
    public event Action? Cambios;
    public void Notificar() => Cambios?.Invoke();

    public static DateTimeOffset EnUtc(DateTime local) => new(HoraHelper.ToUtcFromArUnspecified(local), TimeSpan.Zero);

    public Task<AgendaPagina> BuscarAsync(bool mia, string? texto, int? responsable, int? tipo, EstadoAgenda? estado,
        DateOnly? desde, DateOnly? hasta, bool? sinFecha = null, Formato? formato = null, bool vencidas = false,
        int pagina = 1, int tamano = 250, CancellationToken ct = default, string? alcancePersonal = null, bool pendientes = false, bool futuros = false)
    {
        var qs = new Dictionary<string, string> { ["pagina"] = pagina.ToString(), ["tamPagina"] = tamano.ToString() };
        if (mia) qs["miAgenda"] = "true";
        if (mia && alcancePersonal is not null) qs["alcancePersonal"] = alcancePersonal;
        if (pendientes) qs["pendientes"] = "true";
        if (futuros) qs["futuros"] = "true";
        if (!string.IsNullOrWhiteSpace(texto)) qs["q"] = texto.Trim();
        if (responsable.HasValue) qs["responsableId"] = responsable.Value.ToString();
        if (tipo.HasValue) qs["tipoId"] = tipo.Value.ToString();
        if (estado.HasValue) qs["estado"] = ((int)estado.Value).ToString();
        if (sinFecha.HasValue) qs["sinFecha"] = sinFecha.Value ? "true" : "false";
        if (formato.HasValue) qs["formato"] = ((int)formato.Value).ToString();
        if (vencidas) qs["vencidas"] = "true";
        if (desde.HasValue && hasta.HasValue)
        {
            qs["desde"] = EnUtc(desde.Value.ToDateTime(TimeOnly.MinValue)).ToString("O", CultureInfo.InvariantCulture);
            qs["hasta"] = EnUtc(hasta.Value.ToDateTime(TimeOnly.MinValue)).ToString("O", CultureInfo.InvariantCulture);
        }
        return GetAsync<AgendaPagina>(Ruta + "?" + string.Join("&", qs.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}")), ct);
    }

    public Task<AgendaOpcion[]> OpcionesAsync(string clase, string texto = "", int? gestionId = null, int? id = null,
        CancellationToken ct = default, int pagina = 1, int tamano = 100) => GetAsync<AgendaOpcion[]>(
        $"{Ruta}/opciones/{clase}?q={Uri.EscapeDataString(texto)}&gestionId={gestionId}&id={id}&pagina={pagina}&tamano={tamano}", ct);

    public Task<AgendaOpcionesPagina> BuscarOpcionesAsync(string clase, string texto, int? gestionId,
        int pagina, int tamano, CancellationToken ct) => GetAsync<AgendaOpcionesPagina>(
        $"{Ruta}/opciones/{clase}?q={Uri.EscapeDataString(texto)}&gestionId={gestionId}&pagina={pagina}&tamano={tamano}&conTotal=true", ct);

    public Task<AgendaPagina> VinculadosAsync(int? gestionId, int? movimientoId, int pagina, int tamano, CancellationToken ct, int? personaId = null) =>
        GetAsync<AgendaPagina>($"{Ruta}?gestionId={gestionId}&movimientoId={movimientoId}&personaId={personaId}&pagina={pagina}&tamPagina={tamano}", ct);

    public Task<AgendaPreferencias> PreferenciasAsync(CancellationToken ct) =>
        GetAsync<AgendaPreferencias>("api/agenda-v2/preferencias", ct);

    public async Task GuardarPreferenciasAsync(AgendaPreferencias preferencias, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Put, "api/agenda-v2/preferencias",
            JsonContent.Create(preferencias), ct);
        await ComprobarAsync(respuesta, ct);
    }

    public Task<AgendaBandeja> NotificacionesAsync(CancellationToken ct) =>
        GetAsync<AgendaBandeja>("api/agenda-v2/notificaciones", ct);

    public async Task MarcarLeidaAsync(long? id, CancellationToken ct)
    {
        var ruta = id is { } aviso ? $"{aviso}/leida" : "leidas";
        using var respuesta = await sender.SendAsync(HttpMethod.Put, $"api/agenda-v2/notificaciones/{ruta}", cancellationToken: ct);
        await ComprobarAsync(respuesta, ct);
    }

    public Task<AgendaCuentaGoogle[]> CuentasGoogleAsync(CancellationToken ct) =>
        GetAsync<AgendaCuentaGoogle[]>($"{Ruta}/cuentas-google", ct);

    public Task<AgendaPersonaCorreo> CorreoPersonaAsync(int id, CancellationToken ct) =>
        GetAsync<AgendaPersonaCorreo>($"api/agenda-v2/comunicaciones/persona/{id}", ct);

    public Task<AgendaComunicacionOpciones> ComunicacionesAsync(int id, CancellationToken ct) =>
        GetAsync<AgendaComunicacionOpciones>($"api/agenda-v2/comunicaciones/{id}", ct);

    public async Task ComunicarAsync(int id, string[] destinos, string contenido, AgendaComunicacionOpciones opciones, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post, $"api/agenda-v2/comunicaciones/{id}",
            JsonContent.Create(new { Destinatarios = destinos, Contenido = contenido, Confirmado = true,
                Actual = opciones.Actuales, opciones.Cancelado }), ct);
        await ComprobarAsync(respuesta, ct);
    }

    public Task<AgendaEvento> ObtenerAsync(int id, CancellationToken ct = default) => GetAsync<AgendaEvento>($"{Ruta}/{id}", ct);

    public async Task<AgendaPrevisualizacionCambio> PrevisualizarCambioAsync(int id, AgendaEdicion datos, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post, $"{Ruta}/{id}/previsualizar-comunicacion",
            JsonContent.Create(datos), ct);
        await ComprobarAsync(respuesta, ct);
        return await respuesta.Content.ReadFromJsonAsync<AgendaPrevisualizacionCambio>(cancellationToken: ct)
            ?? throw new HttpRequestException("No se pudo obtener la previsualización del cambio.");
    }

    public async Task<AgendaEvento> GuardarAsync(int? id, AgendaEdicion edicion, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(id.HasValue ? HttpMethod.Put : HttpMethod.Post,
            id.HasValue ? $"{Ruta}/{id}" : Ruta, JsonContent.Create(edicion), ct);
        await ComprobarAsync(respuesta, ct);
        return await respuesta.Content.ReadFromJsonAsync<AgendaEvento>(cancellationToken: ct)
            ?? throw new InvalidOperationException("La API no devolvió el evento.");
    }

    public async Task EliminarAsync(int id, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Delete, $"{Ruta}/{id}", cancellationToken: ct);
        await ComprobarAsync(respuesta, ct);
    }

    public async Task GoogleAsync(int id, int usuario, bool quitar, CancellationToken ct, int? cuentaAnterior = null, bool paraEliminar = false)
    {
        var cambio = quitar && paraEliminar ? "&paraEliminar=true" :
            cuentaAnterior is { } anterior && !quitar ? $"&cuentaAnterior={anterior}" : "";
        using var respuesta = await sender.SendAsync(quitar ? HttpMethod.Delete : HttpMethod.Post,
            $"api/agenda/{id}/google{(quitar ? "" : "/sync")}?usuarioId={usuario}{cambio}", cancellationToken: ct);
        if (!respuesta.IsSuccessStatusCode)
            throw new HttpRequestException(respuesta.StatusCode switch
            {
                System.Net.HttpStatusCode.Conflict => "Revisá la vinculación o la cuenta Google del evento.",
                System.Net.HttpStatusCode.ServiceUnavailable => "La cuenta Google no está disponible temporalmente. Podés reintentar.",
                System.Net.HttpStatusCode.FailedDependency => "No se pudo retirar el evento anterior de Google.",
                System.Net.HttpStatusCode.Forbidden => "Google o Xurlex denegó el acceso al calendario.",
                _ => "No se pudo actualizar Google Calendar. Podés reintentar."
            }, null, respuesta.StatusCode);
    }

    public async Task<T> GetAsync<T>(string ruta, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Get, ruta, cancellationToken: ct);
        await ComprobarAsync(respuesta, ct);
        return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
            ?? throw new InvalidOperationException("La API devolvió una respuesta vacía.");
    }

    private static async Task ComprobarAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        if (respuesta.IsSuccessStatusCode) return;
        var mensaje = respuesta.StatusCode switch
        {
            System.Net.HttpStatusCode.Forbidden => "No tenés permiso para esta acción de Agenda.",
            System.Net.HttpStatusCode.NotFound => "El registro no está disponible.",
            System.Net.HttpStatusCode.Conflict => "El evento tiene un vínculo que debe resolverse antes de continuar.",
            _ => "No se pudo completar la operación de Agenda."
        };
        if (respuesta.StatusCode == System.Net.HttpStatusCode.BadRequest && respuesta.Content.Headers.ContentType?.MediaType == "text/plain")
            mensaje = await respuesta.Content.ReadAsStringAsync(ct);
        throw new HttpRequestException(mensaje, null, respuesta.StatusCode);
    }
}
