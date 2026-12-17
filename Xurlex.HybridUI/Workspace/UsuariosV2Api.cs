using System.Net.Http.Json;
using System.Text.Json;
using IurixBlazor.Services.Http;

namespace Xurlex.HybridUI.Workspace;

internal sealed class UsuariosV2Api(IApiRequestSender sender)
{
    public static bool EsErrorDeCarga(Exception error) =>
        error is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException;

    public async Task<T> ReadAsync<T>(string path) where T : class
    {
        using var response = await sender.SendAsync(HttpMethod.Get, path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new JsonException("Respuesta vacía de Usuarios.");
    }

    public async Task WriteAsync(HttpMethod method, string path, object? body = null)
    {
        using var response = await sender.SendAsync(method, path, body is null ? null : JsonContent.Create(body));
        response.EnsureSuccessStatusCode();
    }
}

public interface IUsuarioNativeWindow
{
    Task OpenAsync(int id, bool edit, Func<Task> changed);
}
