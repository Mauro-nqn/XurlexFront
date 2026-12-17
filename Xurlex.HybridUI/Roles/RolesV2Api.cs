using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IurixBlazor.Services.Http;

namespace Xurlex.HybridUI.Roles;

public sealed record PermisoCatalogo(string Codigo, string Descripcion, string Modulo, bool Reservado, bool Esencial,
    bool Delegable = false, string? MotivoBloqueo = null)
{
    public string Accion => Codigo[(Codigo.LastIndexOf('.') + 1)..];
}

public enum ModoMatrizPermisos { Rol, Usuario }
public enum ExcepcionPermiso { Heredar, Permitir, Denegar }

public sealed record FilaPermiso(PermisoCatalogo Permiso, bool Concedido, bool Modificable,
    ExcepcionPermiso Excepcion = ExcepcionPermiso.Heredar, string? Bloqueo = null, bool Activo = true)
{
    public bool Efectivo => Activo && (Excepcion == ExcepcionPermiso.Permitir ||
        Excepcion == ExcepcionPermiso.Heredar && Concedido);
}

internal sealed record RolResumen(int Id, string Nombre, string? Descripcion, bool Protegido,
    long Revision, int UsuariosAsociados, string[] Permisos, bool PuedeEditar, bool PuedeEliminar,
    string[]? PermisosInmutables);
internal sealed record RolEdicion(string Nombre, string Descripcion, long? Revision, string[] Permisos);
internal sealed record UsuarioAsociado(int Id, string Nombre, string Apellido, string NombreUsuario,
    string RolNombre, bool Activo, int Excepciones);
internal sealed record UsuariosAsociados(UsuarioAsociado[] Items, int Total, int Pagina);
internal sealed record AccesoUsuario(int RolId, string RolNombre, bool Activo, long Revision, long RevisionRol,
    string[] Heredados, Dictionary<string, bool> Excepciones, string[] Efectivos);
internal sealed record RolAsignable(int Id, string Nombre, long Revision, bool Asignable, string[] Permisos);
internal sealed record EditorAcceso(AccesoUsuario Acceso, bool PuedeEditar, PermisoCatalogo[] Catalogo, RolAsignable[] Roles);
internal sealed record CambioAcceso(int RolId, long Revision, long RevisionRolActual, long RevisionRolDestino,
    bool Activo, Dictionary<string, bool> Excepciones);

internal sealed class RolesV2Api(IApiRequestSender sender)
{
    public async Task<T> LeerAsync<T>(string path)
    {
        using var response = await sender.SendAsync(HttpMethod.Get, path);
        return await LeerRespuestaAsync<T>(response);
    }

    public async Task<RolResumen> GuardarAsync(int? id, RolEdicion rol)
    {
        using var response = await sender.SendAsync(id.HasValue ? HttpMethod.Put : HttpMethod.Post,
            id.HasValue ? $"api/roles/{id}" : "api/roles", JsonContent.Create(rol));
        return await LeerRespuestaAsync<RolResumen>(response);
    }

    public async Task EliminarAsync(int id)
    {
        using var response = await sender.SendAsync(HttpMethod.Delete, $"api/roles/{id}");
        await VerificarAsync(response);
    }

    public async Task<AccesoUsuario> GuardarAccesoAsync(int id, CambioAcceso cambio)
    {
        using var response = await sender.SendAsync(HttpMethod.Put, $"api/usuarios/{id}/autorizacion", JsonContent.Create(cambio));
        return await LeerRespuestaAsync<AccesoUsuario>(response);
    }

    private static async Task<T> LeerRespuestaAsync<T>(HttpResponseMessage response)
    {
        await VerificarAsync(response);
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new JsonException("Respuesta vacía.");
    }

    private static async Task VerificarAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        string? detalle = null;
        var tipo = response.Content.Headers.ContentType?.MediaType;
        if (tipo == "text/plain")
            detalle = await response.Content.ReadAsStringAsync();
        else if (tipo == "application/problem+json")
            detalle = (await response.Content.ReadFromJsonAsync<Problema>())?.Detail;
        throw new HttpRequestException(detalle, null, response.StatusCode);
    }

    internal static bool EsError(Exception error) =>
        error is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException;

    internal static string Mensaje(Exception error, string mensaje) => error is HttpRequestException http
        ? http.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "La sesión no está vigente. Volvé a iniciar sesión.",
            HttpStatusCode.Forbidden => "Tu cuenta no tiene autorización para esta operación.",
            HttpStatusCode.Conflict => string.IsNullOrWhiteSpace(http.Message)
                ? "El rol cambió o está en uso. Recargá los datos antes de intentar de nuevo." : http.Message,
            HttpStatusCode.BadRequest => string.IsNullOrWhiteSpace(http.Message) ? mensaje : http.Message,
            _ => mensaje
        }
        : mensaje;

    private sealed record Problema(string? Detail);
}
