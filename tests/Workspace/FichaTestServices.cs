using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using Microsoft.AspNetCore.Components.Authorization;
using Xurlex.HybridUI;

namespace Workspace.Regression;

internal sealed class FichaTestAuth : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(
        new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
            new[] { "Personas.Editar", "Personas.Crear", "Gestiones.Ver", "Gestiones.Editar", "Gestiones.Crear", "Gestiones.Eliminar" }
                .Select(permiso => new Claim("Permiso", permiso)), "Fixture"))));
}

internal sealed class FichaTestData : IApiRequestSender
{
    private readonly PersonaDto _persona = new()
    {
        Id = 1, Nombre = "Paula", Apellido = "Ejemplo", DNI = "12345678", Domicilio = "Calle Uno"
    };
    private readonly GestionDto[] _gestiones =
    [
        Gestion(1), Gestion(2), new()
        {
            Id = 3, TipoGestion = "Judicial", PersonaId = 1, ResponsableId = 1,
            ProcesoJudicial = new() { Id = 3, Caratula = "Judicial de prueba " + new string('X', 180), NumeroExpediente = "101/2026" }
        }
    ];
    private AgendaDto? _agendaMovimiento;
    private readonly List<MovimientoDto> _movimientos =
    [
        new() { Id = 7, ProcesoExtrajudicialId = 1, Titulo = "Movimiento de prueba", Detalle = "Detalle inicial", Fecha = DateTime.UtcNow,
            Archivos = [new() { Id = 8, Nombre = "fixture.png", TipoMime = "application/octet-stream" }] }
    ];

    private static GestionDto Gestion(int id) => new()
    {
        Id = id, ResponsableId = 1, PersonaId = 1, PersonaNombre = "Paula Ejemplo", TipoGestion = "Extrajudicial",
        ProcesoExtrajudicial = new() { Id = id, Tipo = $"Gestión de prueba {id}", Materia = "Materia inicial" }
    };

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string relativeUri,
        HttpContent? content = null, CancellationToken cancellationToken = default)
    {
        var ruta = relativeUri.Split('?')[0].ToLowerInvariant();
        if (method == HttpMethod.Post && ruta == "api/agenda/desde-movimiento" && content is not null)
        {
            var datos = await content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken: cancellationToken);
            if (datos.GetProperty("movimientoId").GetInt32() != 7 || _agendaMovimiento is not null ||
                datos.GetProperty("tipoAgendamientoId").GetInt32() != 2 ||
                datos.GetProperty("googleUsuarioId").GetInt32() != 1 ||
                !datos.GetProperty("notificarEmail").GetBoolean())
                return new HttpResponseMessage(HttpStatusCode.Conflict);
            _agendaMovimiento = new AgendaDto { Id = 20, Titulo = datos.GetProperty("titulo").GetString()!, FechaAgendada = DateTime.UtcNow, MovimientoId = 7 };
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(_agendaMovimiento) };
        }
        if (method == HttpMethod.Post && relativeUri == "api/agenda/20/google/sync?usuarioId=1" && _agendaMovimiento is not null)
        {
            _agendaMovimiento.Titulo += " · Google simulado";
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
        if (method == HttpMethod.Post && ruta == "api/collabora/desktop/sesion")
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
            {
                Id = 8, ActionUrl = "https://collabora.invalid/browser/dist/cool.html?WOPISrc=fixture",
                AccessToken = "pase-ficticio", AccessTokenTtl = 1893456000000
            }) };
        if (method == HttpMethod.Get && ruta == "api/archivomovimiento/8/contenido")
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+XvxoAAAAASUVORK5CYII=")) };
        if (method == HttpMethod.Post && ruta == "api/dextra/sync/proceso/3")
        {
            bool preview = relativeUri.EndsWith("preview=true", StringComparison.Ordinal);
            bool nuevo = !_movimientos.Any(item => item.Id == 9);
            if (nuevo && !preview)
                _movimientos.Add(new() { Id = 9, ProcesoJudicialId = 3, Titulo = "Actuación importada" });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new ProcuracionRunResultDto { Nuevos = nuevo ? 1 : 0, Total = 1 }) };
        }
        if (method == HttpMethod.Patch && ruta == "api/movimiento/7" && content is not null)
        {
            var datos = await content.ReadFromJsonAsync<CrearMovimientoDto>(cancellationToken: cancellationToken);
            if (datos is not { PreservarEscrito: true, ProcesoExtrajudicialId: 1 } || datos.Titulo == "Rechazo de movimiento")
                return new HttpResponseMessage(HttpStatusCode.BadRequest);
            _movimientos.Single(item => item.Id == 7).Titulo = datos.Titulo;
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
        if (method == HttpMethod.Patch && ruta == "api/gestion/1" && content is not null)
        {
            var dto = await content.ReadFromJsonAsync<CrearGestionDto>(cancellationToken: cancellationToken);
            if (dto?.ProcesoExtrajudicial?.Materia == "Rechazo fixture")
                return new HttpResponseMessage(HttpStatusCode.BadRequest);
            _gestiones[0].ProcesoExtrajudicial!.Materia = dto?.ProcesoExtrajudicial?.Materia ?? "";
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
        if (method == HttpMethod.Post && ruta == "api/gestion/crear-con-proceso")
            return new HttpResponseMessage(HttpStatusCode.Created);

        if (method == HttpMethod.Patch && relativeUri == "api/persona/1" && content is not null)
        {
            var patch = await content.ReadFromJsonAsync<PersonaPatchDto>(cancellationToken: cancellationToken);
            return new HttpResponseMessage(patch?.Nombre?.Contains("Rechazo fixture", StringComparison.Ordinal) == true
                ? HttpStatusCode.BadRequest : HttpStatusCode.NoContent);
        }
        if (method != HttpMethod.Get)
            throw new InvalidOperationException("Operación no incluida en el transporte en memoria.");

        HttpContent json = ruta switch
        {
            "api/persona/1" => JsonContent.Create(_persona),
            "api/persona" => JsonContent.Create(new[] { _persona }),
            "api/condicioniva" => JsonContent.Create(new[] { new CondicionIvaDto { Id = 77, CodigoAfip = 1, Nombre = "Responsable Inscripto" } }),
            "api/clasificacionpersona" => JsonContent.Create(Array.Empty<ClasificacionPersonaDto>()),
            "api/usuarios" => JsonContent.Create(new[] { new UsuarioDto { Id = 1, Nombre = "Responsable de prueba" } }),
            "api/gestion/paginado" => JsonContent.Create(new PagedResultDto<GestionDto> { Items = _gestiones.ToList(), Total = 3, Page = 1, PageSize = 25 }),
            "api/gestion/1" => JsonContent.Create(_gestiones[0]),
            "api/gestion/2" => JsonContent.Create(_gestiones[1]),
            "api/gestion/3" => JsonContent.Create(_gestiones[2]),
            "api/movimiento/paginado" => JsonContent.Create(Movimientos(relativeUri)),
            "api/movimiento/7" => JsonContent.Create(_movimientos.Single(item => item.Id == 7)),
            "api/agenda/por-movimiento/7" => JsonContent.Create(_agendaMovimiento),
            "api/tipoagendamiento" => JsonContent.Create(new[] { new TipoAgendamientoDto { Id = 2, Nombre = "Audiencia de prueba" } }),
            "api/agenda/por-gestion/1" => JsonContent.Create(_agendaMovimiento is null
                ? new[] { new AgendaDto { Id = 19, Titulo = "Audiencia agendada", FechaAgendada = DateTime.UtcNow } }
                : new[] { _agendaMovimiento }),
            "api/gestion/datos-proceso/judicial/3" => JsonContent.Create(new ProcesoInfoDto { JuzgadoAplicacionDextraId = 14 }),
            "api/gestion/datos-proceso/extrajudicial/1" or "api/gestion/datos-proceso/extrajudicial/2" => JsonContent.Create(new ProcesoInfoDto()),
            "api/tipoestadoproceso" or "api/tipoestadoproceso/por-tipo/judicial" or "api/tipoestadoproceso/por-tipo/extrajudicial"
                or "api/grupogestion" or "api/tipoproceso" or "api/domicilio" or "api/jurisdiccion" or "api/presupuestos/por-persona/1"
                => JsonContent.Create(Array.Empty<object>()),
            "api/afipauth/consultar-constancia/1/20123456786" => JsonContent.Create(new DatosAfipDto
            {
                TipoPersona = "FISICA", Nombre = "Nombre de prueba AFIP", Apellido = "Fixture"
            }),
            "api/afipauth/consultar-constancia/1/30123456781" => JsonContent.Create(new DatosAfipDto
            {
                Cuit = "30123456781", TipoPersona = "JURIDICA", RazonSocial = "Sociedad de prueba",
                Direccion = "Calle de prueba 1", Localidad = "Localidad de prueba", DescripcionProvincia = "Provincia de prueba",
                CodPostal = "1000", IdImpuesto = 30
            }),
            _ => throw new InvalidOperationException(relativeUri)
        };
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = json };
    }

    private PagedResultDto<MovimientoListadoDto> Movimientos(string ruta)
    {
        var items = _movimientos.Where(item => ruta.Contains($"procesoId={item.ProcesoJudicialId ?? item.ProcesoExtrajudicialId}&"))
            .Select(item => new MovimientoListadoDto { Id = item.Id, Titulo = item.Titulo, Fecha = item.Fecha, Resumen = item.Detalle }).ToList();
        return new() { Items = items, Page = 1, PageSize = 25, Total = items.Count };
    }
}

internal sealed class FichaTestHost : IInterfazXurlex
{
    public bool EsEscritorio => false;
    public ValueTask<string> ObtenerNombreAsync() => ValueTask.FromResult("Fixture");
    public ValueTask<int> ObtenerUsuarioIdAsync() => ValueTask.FromResult(1);
    public Task CerrarSesionAsync() => Task.CompletedTask;
    public Task AbrirMenuNativoAsync() => Task.CompletedTask;
}
