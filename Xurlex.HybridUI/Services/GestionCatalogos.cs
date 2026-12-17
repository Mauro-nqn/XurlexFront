using System.Net.Http.Json;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using IurixBlazor.Shared.Enums;

namespace IurixBlazor.Services;

public sealed class GestionCatalogos(IApiRequestSender sender)
{
    public Task<List<UsuarioDto>> ObtenerUsuariosAsync() => Leer<UsuarioDto>("api/usuarios");

    public Task<List<PresupuestoGestionOption>> ObtenerPresupuestosAsync(int personaId) =>
        Leer<PresupuestoGestionOption>($"api/Presupuestos/por-persona/{personaId}");

    private async Task<List<T>> Leer<T>(string ruta)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Get, ruta);
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<List<T>>() ?? [];
    }
}

public sealed record PresupuestoGestionOption(int Id, string Nombre, decimal Total, EstadoPresupuesto Estado);
