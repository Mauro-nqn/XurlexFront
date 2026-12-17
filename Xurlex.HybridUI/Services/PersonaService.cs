using IurixBlazor.Pages;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using static System.Net.WebRequestMethods;

namespace IurixBlazor.Services
{
    public class PersonaService
    {
        private readonly IApiRequestSender _sender;

        public PersonaService(IApiRequestSender sender)
        {
            //var baseUrl = $"{(config.UsaHttpsServidorBackend ? "https" : "http")}://{config.IpServidor}:{config.Puerto}/";
            //_httpClient = new HttpClient { BaseAddress = new Uri(baseUrl) };
            _sender = sender;
        }

        //  Personas
        public async Task<(DatosAfipDto? datos, string? error)> ConsultarConstanciaAsync(int usuarioId, string cuit)
        {
            try
            {
                using var response = await _sender.SendAsync(HttpMethod.Get, $"api/AfipAuth/consultar-constancia/{usuarioId}/{cuit}");
                if (!response.IsSuccessStatusCode)
                {
                    var fallback = $"No se pudo consultar AFIP (HTTP {(int)response.StatusCode}).";
                    if (response.Content.Headers.ContentType?.MediaType is not ("application/json" or "application/problem+json"))
                        return (null, fallback);

                    var detalle = await response.Content.ReadFromJsonAsync<JsonElement>();
                    return detalle.ValueKind == JsonValueKind.Object
                        && detalle.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String
                        ? (null, error.GetString())
                        : (null, fallback);
                }

                var datos = await response.Content.ReadFromJsonAsync<DatosAfipDto>();
                return (datos, datos is null ? "AFIP no devolvió información para este CUIT." : null);
            }
            catch (JsonException)
            {
                return (null, "No se pudo interpretar la respuesta de AFIP.");
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                return (null, "No se pudo comunicar con el servicio de AFIP. Volvé a intentar.");
            }
        }


        public async Task<List<PersonaDto>> ObtenerPersonasAsync()
        {
            
            using var response = await _sender.SendAsync(HttpMethod.Get, "api/persona");
            if (!response.IsSuccessStatusCode)
                return new List<PersonaDto>();

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<List<PersonaDto>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new List<PersonaDto>();
        }


        //para consulta paginada
        public async Task<PagedResultDto<PersonaDto>> ObtenerPersonasPaginadasAsync(
    int page = 1,
    int pageSize = 50,
    string? busqueda = null,
    string? campo = null,
    string? tipo = null,
    CancellationToken cancellationToken = default)
        {
            var parametros = new List<string>
    {
        $"page={page}",
        $"pageSize={pageSize}"
    };

            if (!string.IsNullOrWhiteSpace(busqueda))
                parametros.Add($"busqueda={Uri.EscapeDataString(busqueda)}");

            if (!string.IsNullOrWhiteSpace(campo))
                parametros.Add($"campo={Uri.EscapeDataString(campo)}");

            if (!string.IsNullOrWhiteSpace(tipo))
                parametros.Add($"tipo={Uri.EscapeDataString(tipo)}");

            var url = $"api/persona/paginado?{string.Join("&", parametros)}";

            using var response = await _sender.SendAsync(HttpMethod.Get, url, cancellationToken: cancellationToken);

            response.EnsureSuccessStatusCode();

            return await response.Content
                .ReadFromJsonAsync<PagedResultDto<PersonaDto>>()
                ?? new PagedResultDto<PersonaDto>
                {
                    Page = page,
                    PageSize = pageSize
                };
        }

        public async Task<PersonaDto?> ObtenerPersonaPorIdAsync(int id, CancellationToken ct = default)
        {
            // Ajustá el path si tu controlador se llama distinto (e.g. api/persona)
            using var response = await _sender.SendAsync(HttpMethod.Get, $"api/persona/{id}", cancellationToken: ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null; // no existe

            response.EnsureSuccessStatusCode(); // lanza si no es 2xx

            var dto = await response.Content.ReadFromJsonAsync<PersonaDto>(cancellationToken: ct);
            return dto;
        }

        //public async Task<bool> CrearPersonaAsync(PersonaDto dto)
        //{
        //    // Serializar el DTO a JSON
        //    var json = System.Text.Json.JsonSerializer.Serialize(dto, new JsonSerializerOptions
        //    {
        //        WriteIndented = true // Formato legible
        //    });

        //    // Mostrar en consola o salida de depuración
        //    Console.WriteLine("📤 JSON a enviar: " + json);
        //    System.Diagnostics.Debug.WriteLine("📤 JSON a enviar: " + json);

        //    var response = await _httpClient.PostAsJsonAsync("api/persona", dto);
        //    return response.IsSuccessStatusCode;
        //}


        public async Task<List<PersonaDto>> BuscarAsync(string query, int take = 15)
        {
            query = (query ?? "").Trim();
            if (query.Length < 2) return new();

            var url = $"api/persona/buscar?q={Uri.EscapeDataString(query)}&take={take}";
            using var response = await _sender.SendAsync(HttpMethod.Get, url);
            response.EnsureSuccessStatusCode();
            var res = await response.Content.ReadFromJsonAsync<List<PersonaDto>>();
            return res ?? new();
        }




        public async Task<int?> CrearPersonaAsync(PersonaDto dto)
        {
            using var response = await _sender.SendAsync(HttpMethod.Post, "api/persona", JsonContent.Create(dto));

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var error = await response.Content.ReadFromJsonAsync<ErrorRespuestaDto>();
                var mensaje = error?.Mensaje ?? "No se pudo crear la persona (conflicto de datos).";
                throw new InvalidOperationException(mensaje);
            }

            response.EnsureSuccessStatusCode();
            return response.StatusCode == HttpStatusCode.Created
                ? (await response.Content.ReadFromJsonAsync<PersonaDto>())?.Id : null;
        }

    

        public async Task<bool> ActualizarPersonaAsync(int id, PersonaPatchDto patch)
        {
            var json = JsonSerializer.Serialize(patch);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var response = await _sender.SendAsync(HttpMethod.Patch, $"api/persona/{id}", content);
            return response.IsSuccessStatusCode;
        }

        //public async Task<bool> EliminarPersonaAsync(int id)
        //{
        //    var response = await _httpClient.DeleteAsync($"api/persona/{id}");
        //    return response.IsSuccessStatusCode;
        //}

        public async Task EliminarPersonaAsync(int id)
        {
            using var response = await _sender.SendAsync(HttpMethod.Delete, $"api/persona/{id}");

            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                // Leer el mensaje del backend
                var contenido = await response.Content.ReadFromJsonAsync<ErrorRespuestaDto>();
                var mensaje = contenido?.Mensaje
                              ?? "No se puede eliminar la persona porque está vinculada a otros registros.";
                throw new InvalidOperationException(mensaje);
            }

            response.EnsureSuccessStatusCode();
        }

        public class ErrorRespuestaDto
        {
            public string? Mensaje { get; set; }
        }

        // ✅ Clasificación Personas
        public async Task<List<ClasificacionPersonaDto>> ObtenerClasificacionesAsync()
        {
            using var response = await _sender.SendAsync(HttpMethod.Get, "api/ClasificacionPersona");
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<List<ClasificacionPersonaDto>>() ?? new();
        }

        public async Task CrearClasificacionAsync(ClasificacionPersonaDto dto)
        {
            using var response = await _sender.SendAsync(HttpMethod.Post, "api/ClasificacionPersona", JsonContent.Create(dto));
            response.EnsureSuccessStatusCode();
        }

        public async Task ActualizarClasificacionAsync(int id, ClasificacionPersonaDto dto)
        {
            using var response = await _sender.SendAsync(HttpMethod.Patch, $"api/ClasificacionPersona/{id}", JsonContent.Create(dto));
            response.EnsureSuccessStatusCode();
        }

        public async Task EliminarClasificacionAsync(int id)
        {
            using var response = await _sender.SendAsync(HttpMethod.Delete, $"api/ClasificacionPersona/{id}");
            response.EnsureSuccessStatusCode();
        }
    }
}
