using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Dtos;
using System.Net.Http.Json;

namespace IurixBlazor.Services;

public sealed class AfipFacturaService(IApiRequestSender sender)
{
    public async Task<FeCAEResponseDto> SolicitarCaeAsync(FacturaDto factura)
    {
        using var response = await sender.SendAsync(HttpMethod.Post,
            "api/afipfactura/solicitar-cae", JsonContent.Create(factura));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FeCAEResponseDto>()
            ?? throw new InvalidOperationException("Falta la respuesta de ARCA.");
    }
}
