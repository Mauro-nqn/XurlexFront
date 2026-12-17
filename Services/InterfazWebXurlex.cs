using IurixBlazor.Services.Auth;
using IurixBlazor.Services.Http;
using Microsoft.AspNetCore.Components.Authorization;
using System.Net;
using System.Net.Http.Json;
using IurixBlazor.Services.Interfaces;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xurlex.HybridUI;

namespace IurixBlazor.Services;

public sealed class InterfazWebXurlex(IJSRuntime js, IApiSesionService sesion, NavigationManager nav, IApiRequestSender sender, AuthenticationStateProvider autenticacion) : IInterfazXurlex
{
    public bool EsEscritorio => false;

    public async ValueTask<string> ObtenerNombreAsync() =>
        await js.InvokeAsync<string?>("localStorage.getItem", "usuario_nombre") ?? "Usuario";

    public async ValueTask<int> ObtenerUsuarioIdAsync() =>
        int.TryParse(await js.InvokeAsync<string?>("localStorage.getItem", "usuario_id"), out var id) ? id : 0;

    public async Task CerrarSesionAsync()
    {
        try
        {
            var clave = await js.InvokeAsync<string?>("localStorage.getItem", "clave_licencia");
            var id = await js.InvokeAsync<string?>("localStorage.getItem", "dispositivo_sesion_id");
            var token = await js.InvokeAsync<string?>("localStorage.getItem", "token");
            if (!string.IsNullOrEmpty(clave) && !string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(token))
                await sesion.CerrarSesionAsync(clave, id, token);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error al cerrar sesión: {ex.GetType().Name}");
        }

        nav.NavigateTo("/logout", forceLoad: true);
    }

    public Task AbrirMenuNativoAsync() => Task.CompletedTask;
    public async Task RefrescarAutorizacionAsync()
    {
        if (autenticacion is not CustomAuthenticationStateProvider provider) return;
        var token = await js.InvokeAsync<string?>("localStorage.getItem", "token");
        if (string.IsNullOrWhiteSpace(token)) return;
        using var response = await sender.SendAsync(HttpMethod.Get, "api/auth/mi-usuario");
        if (token != await js.InvokeAsync<string?>("localStorage.getItem", "token")) return;
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            await provider.NotifyUserLogout();
            return;
        }
        response.EnsureSuccessStatusCode();
        if (await response.Content.ReadFromJsonAsync<Perfil>() is { } perfil)
            provider.ActualizarPermisos(token, perfil.RolNombre, perfil.Permisos);
    }

    private sealed record Perfil(string RolNombre, string[] Permisos);
}
