using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;

namespace IurixBlazor.Services;

public sealed class ExpedienteConsultaService(IApiRequestSender sender, ILogger? logger = null)
{
    private const string Endpoint = "api/movimiento/paginado";
    private const int MaxErrorBodyLength = 4096;
    public async Task<PagedResultDto<MovimientoListadoDto>> ObtenerMovimientosAsync(
        string tipo, int procesoId, int page = 1, int pageSize = 25, string? buscar = null, CancellationToken ct = default, bool agendados = false)
    {
        var url = $"api/movimiento/paginado?tipo={Uri.EscapeDataString(tipo)}&procesoId={procesoId}&page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(buscar)) url += $"&buscar={Uri.EscapeDataString(buscar.Trim())}";
        if (agendados) url += "&agendados=true";
        using var response = await sender.SendAsync(HttpMethod.Get, url, cancellationToken: ct);
        if (!response.IsSuccessStatusCode)
        {
            var diagnostic = await DescribeErrorAsync(response, ct);
            // No registrar query (buscar puede contener datos del expediente), headers ni cuerpo crudo.
            (logger ?? NullLogger.Instance).LogWarning(
                "GET {Endpoint} devolvió HTTP {StatusCode}. Respuesta depurada: {ErrorBody}",
                Endpoint, (int)response.StatusCode, diagnostic);
            throw new HttpRequestException(
                $"GET {Endpoint} devolvió HTTP {(int)response.StatusCode}. {diagnostic}",
                inner: null, statusCode: response.StatusCode);
        }
        return await response.Content.ReadFromJsonAsync<PagedResultDto<MovimientoListadoDto>>(cancellationToken: ct)
            ?? throw new HttpRequestException("La API no devolvió el listado de movimientos.");
    }

    private static async Task<string> DescribeErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (mediaType is not ("application/json" or "application/problem+json"))
            return "Cuerpo omitido: respuesta no JSON.";
        try
        {
            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream);
            var buffer = new char[MaxErrorBodyLength + 1];
            var length = await reader.ReadBlockAsync(buffer.AsMemory(), ct);
            if (length > MaxErrorBodyLength) return "Cuerpo omitido: supera el límite de diagnóstico.";
            if (length == 0) return "Respuesta sin cuerpo.";
            using var json = JsonDocument.Parse(new string(buffer, 0, length));
            var root = json.RootElement;
            if (root.ValueKind == JsonValueKind.String && root.GetString() == "Tipo y procesoId válidos son obligatorios.")
                return root.GetString()!;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("errors", out var errors)
                || errors.ValueKind != JsonValueKind.Object)
                return "Cuerpo JSON omitido: no contiene errores de validación reconocidos.";

            var safeErrors = new Dictionary<string, string[]>();
            foreach (var field in new[] { "id", "tipo", "procesoId", "page", "pageSize", "buscar", "ct", "$" })
            {
                if (!errors.TryGetProperty(field, out var messages)) continue;
                // Esta respuesta estándar identifica la ruta antigua {id}; el literal es conocido, no datos del usuario.
                if (field == "id" && messages.ValueKind == JsonValueKind.Array && messages.EnumerateArray().Any(m =>
                    m.ValueKind == JsonValueKind.String && m.GetString() is
                        "The value 'paginado' is not valid." or "El valor 'paginado' no es válido."))
                    return "La API atendió 'paginado' como el parámetro entero 'id'. El endpoint paginado no está publicado en esa API; actualizar su despliegue. errors.id: The value 'paginado' is not valid.";
                // Los mensajes arbitrarios pueden repetir valores enviados; conservar solo los nombres de campo.
                safeErrors[field] = ["Error de validación; valor y mensaje omitidos."];
            }
            return JsonSerializer.Serialize(new { status = (int)response.StatusCode, errors = safeErrors });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is JsonException or IOException or HttpRequestException)
        {
            return "Cuerpo omitido: no se pudo obtener un diagnóstico JSON seguro.";
        }
    }
}
