using System.Net.Http.Json;
using System.Text.Json;
using System.Net;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;

namespace IurixBlazor.Services;

public sealed class DextraService(IApiRequestSender sender)
{
    public async Task<ProcuracionRunResultDto?> SyncUnoAsync(int procesoJudicialId, bool preview = false)
    {
        using var response = await sender.SendAsync(HttpMethod.Post,
            $"api/dextra/sync/proceso/{procesoJudicialId}?preview={(preview ? "true" : "false")}");
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new HttpRequestException(response.StatusCode == HttpStatusCode.Unauthorized
                    ? "La sesión de Xurlex venció. Volvé a iniciar sesión."
                    : "Xurlex no autorizó la sincronización de este expediente.", null, response.StatusCode);

            var message = $"Dextra no pudo completar la consulta (HTTP {(int)response.StatusCode}).";
            if (response.Content.Headers.ContentType?.MediaType is "application/problem+json" or "application/json")
            {
                try
                {
                    var error = await response.Content.ReadFromJsonAsync<JsonElement>();
                    if (error.ValueKind == JsonValueKind.Object)
                    {
                        if (error.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String &&
                            title.GetString() is { Length: > 0 } texto && texto != "Error inesperado")
                            message = texto;
                        if (error.TryGetProperty("traceId", out var trace) && trace.ValueKind == JsonValueKind.String)
                            message += $" Referencia: {trace.GetString()}.";
                    }
                }
                catch (JsonException) { }
            }
            throw new HttpRequestException(message, null, response.StatusCode);
        }
        return await response.Content.ReadFromJsonAsync<ProcuracionRunResultDto>();
    }
}
