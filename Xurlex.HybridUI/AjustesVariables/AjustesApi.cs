using System.Net.Http.Json;
using IurixBlazor.Services.Http;

namespace Xurlex.HybridUI.AjustesVariables;

internal sealed record VariableAjuste(int Id, string Clave, string Nombre, decimal ValorActual, bool Activa, DateTimeOffset? Vigencia, string? Revision, int ContratosPendientes, bool PuedeEliminar);
internal sealed record PaginaVariables(VariableAjuste[] Items, int Total);
internal sealed record VigenciaVariable(int Id, decimal Valor, DateTimeOffset VigenteDesdeUtc, string? Usuario = null, string? Motivo = null);

internal sealed class AjustesApi(IApiRequestSender sender)
{
    internal const string Ver = "AjustesVariables.Ver";
    internal const string Administrar = "AjustesVariables.Administrar";
    internal const string Publicar = "AjustesVariables.Publicar";
    private const string Ruta = "api/AjustesVariables";

    internal Task<PaginaVariables> ListarAsync(string filtro, bool? activa, int pagina, CancellationToken ct) =>
        LeerAsync<PaginaVariables>($"{Ruta}/catalogo?q={Uri.EscapeDataString(filtro)}&activa={activa}&pagina={pagina}", ct);
    internal Task<VariableAjuste> ObtenerAsync(int id, CancellationToken ct) => LeerAsync<VariableAjuste>($"{Ruta}/{id}", ct);
    internal Task<VigenciaVariable[]> HistorialAsync(int id, int pagina, CancellationToken ct) =>
        LeerAsync<VigenciaVariable[]>($"{Ruta}/{id}/historial?pagina={pagina}", ct);

    internal async Task GuardarAsync(int id, object datos, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(id == 0 ? HttpMethod.Post : HttpMethod.Patch,
            id == 0 ? Ruta : $"{Ruta}/{id}", JsonContent.Create(datos), ct);
        if (respuesta.StatusCode is System.Net.HttpStatusCode.Conflict or System.Net.HttpStatusCode.BadRequest)
        {
            var mensaje = await respuesta.Content.ReadFromJsonAsync<ErrorAjuste>(cancellationToken: ct);
            throw new InvalidOperationException(mensaje?.Error ?? "Revisá los datos ingresados.");
        }
        respuesta.EnsureSuccessStatusCode();
    }

    internal async Task EliminarAsync(int id, string revision, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Delete, $"{Ruta}/{id}?revision={Uri.EscapeDataString(revision)}", cancellationToken: ct);
        if (r.StatusCode == System.Net.HttpStatusCode.Conflict)
            throw new InvalidOperationException((await r.Content.ReadFromJsonAsync<ErrorAjuste>(cancellationToken: ct))?.Error ??
                "La variable debe conservarse.");
        r.EnsureSuccessStatusCode();
    }

    private async Task<T> LeerAsync<T>(string ruta, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Get, ruta, cancellationToken: ct);
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct))!;
    }

    internal static string Valor(decimal n) => n.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("es-AR"));
    internal static string Fecha(DateTimeOffset? d) => d is { } fecha
        ? IurixBlazor.Shared.Helpers.HoraHelper.FromUtcToArUnspecified(fecha.UtcDateTime).ToString("dd/MM/yyyy HH:mm") : "—";
    private sealed record ErrorAjuste(string? Error);
}
