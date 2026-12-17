using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace IurixBlazor.Presentation.Movimientos;

// Adaptadores privados del formulario V2. No reemplazan servicios globales ni alteran V1.
public sealed class MovimientoV2Navigation : NavigationManager
{
    private readonly NavigationManager actual;
    private readonly string legacyPath;
    public bool ReturnRequested { get; set; }
    public MovimientoV2Navigation(NavigationManager actual, string tipo, int procesoId)
    {
        this.actual = actual;
        legacyPath = $"/movimientos/{tipo}/{procesoId}";
        Initialize(actual.BaseUri, actual.Uri);
    }
    protected override void NavigateToCore(string uri, bool forceLoad) => NavigateToCore(uri, new NavigationOptions { ForceLoad = forceLoad });
    protected override void NavigateToCore(string uri, NavigationOptions options)
    {
        var path = ToAbsoluteUri(uri).AbsolutePath.TrimEnd('/');
        if (path.Equals(legacyPath, StringComparison.OrdinalIgnoreCase) || path == "/gestiones") ReturnRequested = true;
        else actual.NavigateTo(uri, options);
    }
}
public sealed class MovimientoV2Feedback(IJSRuntime actual, Action onError) : IJSRuntime
{
    public bool ObserveErrors { get; set; }
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        if (ObserveErrors && identifier == "mostrarToast" && args is { Length: >= 2 } && args[1]?.ToString() == "error") onError();
        return actual.InvokeAsync<TValue>(identifier, cancellationToken, args);
    }
}
