using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using System.Net;
using System.Net.Http.Json;

namespace IurixBlazor.Services;

public sealed class AfipAuthService(IApiRequestSender sender)
{
    public async Task<AfipAuthDto> ObtenerPorUsuarioId(int usuarioId)
    {
        using var response = await sender.SendAsync(HttpMethod.Get, $"api/AfipAuth/usuario/{usuarioId}");
        if (response.StatusCode == HttpStatusCode.NotFound)
            return new AfipAuthDto { UsuarioId = usuarioId };
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AfipAuthDto>()
            ?? throw new InvalidOperationException("Falta el estado de credenciales ARCA.");
    }

    public async Task<AfipAuthDto> GuardarAsync(AfipAuthCambioDto dto)
    {
        using var response = await sender.SendAsync(HttpMethod.Post, "api/AfipAuth/guardar", JsonContent.Create(dto));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AfipAuthDto>()
            ?? throw new InvalidOperationException("Falta el estado de credenciales ARCA.");
    }
}
