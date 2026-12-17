using System.Net.Http.Json;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using IurixBlazor.Shared.Enums;
using System.Net;

namespace IurixBlazor.Services;

// Adaptador V2 de endpoints existentes, con identidad del circuito actual.
public sealed class MovimientoContextoV2Service(IApiRequestSender sender)
{
    public sealed record EscritoVinculadoDto(int Id, string Titulo, string Formato, string Nombre);

    public Task<EscritoVinculadoDto?> EscritoVinculadoAsync(int movimientoId, CancellationToken ct) =>
        GetAsync<EscritoVinculadoDto>($"api/collabora/desktop/movimientos/{movimientoId}/escrito", ct);

    public async Task<byte[]> DescargarEscritoAsync(int movimientoId, int escritoId, CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Get,
            $"api/collabora/desktop/movimientos/{movimientoId}/escrito?descargar=true&escritoId={escritoId}", cancellationToken: ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task QuitarEscritoAsync(int movimientoId, int escritoId, CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Delete,
            $"api/collabora/desktop/movimientos/{movimientoId}/escrito/{escritoId}", cancellationToken: ct);
        response.EnsureSuccessStatusCode();
    }
    public async Task<int> GuardarAgendaAsync(int movimientoId, AgendaDto agenda, DateTime inicioLocal, int duracion)
    {
        var existenteId = agenda.Id > 0 ? agenda.Id
            : (await GetAsync<AgendaDto>($"api/agenda/por-movimiento/{movimientoId}"))?.Id;
        var ruta = existenteId is null ? "api/agenda/desde-movimiento" : $"api/agenda/desde-movimiento/{existenteId}";
        var datos = new
        {
            movimientoId, agenda.Titulo, agenda.EstadoAgenda, fechaInicioLocal = inicioLocal, duracionMin = duracion,
            agenda.TipoAgendamientoId, agenda.Observaciones, agenda.PersonaId, agenda.UsuarioId, agenda.EsParaTodos,
            agenda.UsuarioIds, agenda.NotificarApp, agenda.NotificarAppUsuarioId, agenda.NotificarEmail,
            agenda.NotificarEmailUsuarioId, agenda.NotificarEmailTo, agenda.RecordatorioMinAntes,
            agenda.GoogleUsuarioId, agenda.GoogleEmailSnapshot
        };
        using var response = await sender.SendAsync(existenteId is null ? HttpMethod.Post : HttpMethod.Put, ruta, JsonContent.Create(datos));
        response.EnsureSuccessStatusCode();
        var guardada = await response.Content.ReadFromJsonAsync<AgendaDto>()
            ?? throw new HttpRequestException("La API no devolvió el agendamiento guardado.");
        return guardada.Id;
    }

    public async Task SincronizarAgendaGoogleAsync(int agendaId, int usuarioId)
    {
        using var response = await sender.SendAsync(HttpMethod.Post, $"api/agenda/{agendaId}/google/sync?usuarioId={usuarioId}", JsonContent.Create(new { }));
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new HttpRequestException("El usuario seleccionado debe volver a vincular su cuenta de Google.", null, response.StatusCode);
        response.EnsureSuccessStatusCode();
    }

    public async Task EliminarEventoGoogleAsync(int agendaId, int usuarioId)
    {
        using var response = await sender.SendAsync(HttpMethod.Delete, $"api/agenda/{agendaId}/google?usuarioId={usuarioId}");
        if (response.StatusCode != HttpStatusCode.NotFound) response.EnsureSuccessStatusCode();
    }

    public async Task<List<AgendaDto>> ObtenerAgendaGestionAsync(int gestionId, CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Get, $"api/agenda/por-gestion/{gestionId}", cancellationToken: ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<AgendaDto>>(cancellationToken: ct) ?? [];
    }

    public async Task QuitarAgendaAsync(int id)
    {
        using var response = await sender.SendAsync(HttpMethod.Delete, $"api/agenda/{id}");
        if (response.StatusCode != HttpStatusCode.NotFound) response.EnsureSuccessStatusCode();
    }

    public async Task<MovimientoDto?> CrearAsync(CrearMovimientoDto datos)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post, "api/movimiento", JsonContent.Create(datos));
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<MovimientoDto>();
    }

    public async Task ActualizarAsync(int id, CrearMovimientoDto datos)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Patch, $"api/movimiento/{id}", JsonContent.Create(datos));
        respuesta.EnsureSuccessStatusCode();
    }

    public async Task<T?> GetAsync<T>(string path, CancellationToken ct = default, bool permitirAusente = true)
    {
        using var response = await sender.SendAsync(HttpMethod.Get, path, cancellationToken: ct);
        if (permitirAusente && response.StatusCode == HttpStatusCode.NotFound) return default;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
    }
    public async Task<byte[]> ArchivoAsync(int id, CancellationToken ct = default)
    {
        using var response = await sender.SendAsync(HttpMethod.Get, $"api/archivomovimiento/{id}/contenido", cancellationToken: ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
    public async Task EstadoAgendaAsync(int id, string titulo, EstadoAgenda estado)
    {
        // El endpoint general es parcial; título explícito evita el valor vacío por defecto de su DTO.
        using var response = await sender.SendAsync(HttpMethod.Patch, $"api/agenda/actualizar/{id}", JsonContent.Create(new { titulo, estadoAgenda = estado }));
        response.EnsureSuccessStatusCode();
    }
    public static bool Pertenece(MovimientoDto movement, string tipo, int processId) => tipo == "Judicial"
        ? movement.ProcesoJudicialId == processId && movement.ProcesoExtrajudicialId == null
        : tipo == "Extrajudicial" && movement.ProcesoExtrajudicialId == processId && movement.ProcesoJudicialId == null;
}
