namespace Xurlex.HybridUI.Workspace;

public enum WorkspaceMode { Floating, Maximized, Minimized }

public sealed record WorkspaceWindowDescriptor(string Module, string? Entity, string Title, Type Component,
    IReadOnlyDictionary<string, object>? Parameters = null, bool AllowMultiple = false, bool StartMaximized = false,
    int? InitialWidth = null, bool AplicarPreferenciaListados = true, Guid? OwnerId = null);

public enum WorkspaceNoticeKind { Success, Info, Warning, Error, Restricted }
public sealed record WorkspaceSuccess(string Text, WorkspaceNoticeKind Kind = WorkspaceNoticeKind.Success);
public sealed record WorkspaceConfirmation(string Title, string Message, string Accept, string Cancel,
    string? Detail, bool Destructive, TaskCompletionSource<bool> Result);

public sealed class WorkspaceCloseGuard
{
    public Func<bool>? HasChanges { get; set; }
    public Func<bool>? Busy { get; set; }
}

public sealed class WorkspaceWindowState(WorkspaceWindowDescriptor descriptor, int offset)
{
    internal WorkspaceSuccess? Success { get; set; }
    public Guid Id { get; } = Guid.NewGuid();
    public WorkspaceWindowDescriptor Descriptor { get; internal set; } = descriptor;
    public WorkspaceCloseGuard CloseGuard { get; } = new();
    public WorkspaceMode Mode { get; internal set; } = descriptor.StartMaximized ? WorkspaceMode.Maximized : WorkspaceMode.Floating;
    internal WorkspaceMode BeforeMinimize { get; set; }
    public int Z { get; internal set; }
    public int X { get; internal set; } = 20 + offset;
    public int Y { get; internal set; } = 16 + offset;
    public int Width { get; internal set; } = descriptor.InitialWidth ?? 790;
    public int Height { get; internal set; } = 610;
    public IDictionary<string, object> Parameters { get; internal set; } = descriptor.Parameters is null
        ? new Dictionary<string, object>()
        : new Dictionary<string, object>(descriptor.Parameters);
}

public sealed class WorkspaceWindowService
{
    internal event Action? EconomiaModificada;
    internal event Action? CatalogoFiscalModificado;
    internal event Action? CatalogoJudicialModificado;
    internal event Action? HomologacionModificada;
    internal event Action? ClasificacionesModificadas;
    internal void PublicarCambioClasificaciones() => ClasificacionesModificadas?.Invoke();
    internal void PublicarCambioCatalogoFiscal() => CatalogoFiscalModificado?.Invoke();
    internal void PublicarCambioCatalogoJudicial() => CatalogoJudicialModificado?.Invoke();
    internal void PublicarCambioHomologacion() => HomologacionModificada?.Invoke();
    internal void PublicarCambioEconomico() => EconomiaModificada?.Invoke();
    private readonly List<WorkspaceWindowState> _windows = [];
    private int _z;
    public IReadOnlyList<WorkspaceWindowState> Windows => _windows;
    public bool AbrirListadosRestaurados { get; set; }
    private bool _inicioSesionPendiente;

    public void RegistrarInicioSesion() => _inicioSesionPendiente = true;

    public bool ConsumirInicioSesion()
    {
        var pendiente = _inicioSesionPendiente;
        _inicioSesionPendiente = false;
        return pendiente;
    }
    internal WorkspaceSuccess? Success { get; private set; }

    public void Informar(string mensaje, WorkspaceWindowState? origen, WorkspaceNoticeKind kind = WorkspaceNoticeKind.Success)
    {
        var aviso = new WorkspaceSuccess(mensaje, kind);
        if (origen is null) Success = aviso;
        else if (_windows.Contains(origen)) origen.Success = aviso;
        Changed?.Invoke();
    }

    internal void CerrarMensaje(WorkspaceSuccess aviso, WorkspaceWindowState? origen)
    {
        if (!ReferenceEquals(origen is null ? Success : origen.Success, aviso)) return;
        if (origen is null) Success = null;
        else origen.Success = null;
        Changed?.Invoke();
    }

    public WorkspaceWindowState? Active => _windows.Where(window => window.Mode != WorkspaceMode.Minimized).MaxBy(window => window.Z);
    public event Action? Changed;
    private readonly Dictionary<Guid, WorkspaceConfirmation> _confirmations = [];
    public WorkspaceConfirmation? ConfirmationFor(WorkspaceWindowState? origin) =>
        _confirmations.GetValueOrDefault(origin?.Id ?? Guid.Empty);

    public async Task<bool> ConfirmAsync(string title, string message, string accept = "Descartar", TimeSpan? timeout = null,
        WorkspaceWindowState? origin = null, string? detail = null, bool destructive = true, string cancel = "Cancelar")
    {
        var key = origin?.Id ?? Guid.Empty;
        if (_confirmations.ContainsKey(key) ||
            (origin is not null && (!_windows.Contains(origin) || origin.Mode == WorkspaceMode.Minimized))) return false;
        var prompt = new WorkspaceConfirmation(title, message, accept, cancel, detail, destructive,
            new(TaskCreationOptions.RunContinuationsAsynchronously));
        _confirmations.Add(key, prompt);
        if (origin is not null && Active != origin) Activate(origin);
        Changed?.Invoke();
        if (timeout is null) return await prompt.Result.Task;
        try { return await prompt.Result.Task.WaitAsync(timeout.Value); }
        catch (TimeoutException)
        {
            ResolveConfirmation(origin, prompt, false);
            return false;
        }
    }

    public void ResolveConfirmation(WorkspaceWindowState? origin, WorkspaceConfirmation prompt, bool accepted)
    {
        var key = origin?.Id ?? Guid.Empty;
        if (!ReferenceEquals(ConfirmationFor(origin), prompt)) return;
        _confirmations.Remove(key);
        prompt.Result.TrySetResult(accepted);
        Changed?.Invoke();
    }

    public void CancelConfirmation(WorkspaceWindowState? origin = null)
    {
        if (ConfirmationFor(origin) is { } prompt) ResolveConfirmation(origin, prompt, false);
    }

    public WorkspaceWindowState Open(WorkspaceWindowDescriptor descriptor)
    {
        var existing = descriptor.AllowMultiple ? null : _windows.FirstOrDefault(window =>
            window.Descriptor.Module == descriptor.Module && window.Descriptor.Entity == descriptor.Entity);
        if (existing is not null)
        {
            Activate(existing);
            return existing;
        }

        var state = new WorkspaceWindowState(descriptor, _windows.Count % 6 * 25) { Z = ++_z };
        if (AbrirListadosRestaurados && descriptor.AplicarPreferenciaListados && descriptor.StartMaximized &&
            descriptor.Module is "agenda-v2" or "gestiones-v2" or "personas-lista" or "usuarios-lista" or "roles-v2")
            state.Mode = WorkspaceMode.Floating;
        _windows.Add(state);
        Changed?.Invoke();
        return state;
    }

    public void SetTitle(WorkspaceWindowState window, string title)
    {
        if (!_windows.Contains(window) || window.Descriptor.Title == title) return;
        window.Descriptor = window.Descriptor with { Title = title };
        Changed?.Invoke();
    }

    public void Activate(WorkspaceWindowState window)
    {
        if (window.Mode == WorkspaceMode.Minimized)
            window.Mode = window.BeforeMinimize;
        else if (Active == window)
            return;

        window.Z = ++_z;
        Changed?.Invoke();
    }

    public void Minimize(WorkspaceWindowState window)
    {
        if (window.Mode == WorkspaceMode.Minimized)
            return;

        window.BeforeMinimize = window.Mode;
        window.Mode = WorkspaceMode.Minimized;
        Changed?.Invoke();
    }

    public void ToggleMaximize(WorkspaceWindowState window)
    {
        window.Mode = window.Mode == WorkspaceMode.Maximized ? WorkspaceMode.Floating : WorkspaceMode.Maximized;
        window.Z = ++_z;
        Changed?.Invoke();
    }

    public void MinimizarTodas()
    {
        foreach (var window in _windows.Where(window => window.Mode != WorkspaceMode.Minimized))
        {
            window.BeforeMinimize = window.Mode;
            window.Mode = WorkspaceMode.Minimized;
        }
        Changed?.Invoke();
    }

    public void RestaurarTodas()
    {
        foreach (var window in _windows.Where(window => window.Mode == WorkspaceMode.Minimized))
            window.Mode = window.BeforeMinimize;
        Changed?.Invoke();
    }

    public void Organizar(int ancho, int alto, bool mosaico)
    {
        var visibles = _windows.Where(window => window.Mode != WorkspaceMode.Minimized).OrderBy(window => window.Z).ToArray();
        if (visibles.Length == 0 || ancho <= 0 || alto <= 0)
            return;

        const int anchoMinimo = 230, altoMinimo = 170;
        int filasMaximas = alto / altoMinimo;
        int columnasMinimas = filasMaximas > 0 ? (visibles.Length + filasMaximas - 1) / filasMaximas : visibles.Length;
        int columnasMaximas = Math.Min(visibles.Length, ancho / anchoMinimo);
        if (mosaico && filasMaximas > 0 && columnasMaximas >= columnasMinimas)
        {
            int columnas = Math.Clamp((int)Math.Ceiling(Math.Sqrt(visibles.Length * ancho / (double)alto)), columnasMinimas, columnasMaximas);
            int filas = (visibles.Length + columnas - 1) / columnas;
            for (int i = 0; i < visibles.Length; i++)
            {
                int x = i % columnas * ancho / columnas, y = i / columnas * alto / filas;
                Colocar(visibles[i], x, y, (i % columnas + 1) * ancho / columnas - x, (i / columnas + 1) * alto / filas - y);
            }
        }
        else
        {
            int margen = Math.Min(144, Math.Max(0, Math.Min(ancho - anchoMinimo, alto - altoMinimo)));
            int paso = Math.Min(24, margen / Math.Max(1, Math.Min(visibles.Length - 1, 6)));
            int anchoVentana = ancho - margen, altoVentana = alto - margen;
            for (int i = 0; i < visibles.Length; i++)
                Colocar(visibles[i], i % 7 * paso, i % 7 * paso, anchoVentana, altoVentana);
        }
        Changed?.Invoke();
    }

    private static void Colocar(WorkspaceWindowState window, int x, int y, int width, int height)
    {
        window.Mode = WorkspaceMode.Floating;
        window.X = x;
        window.Y = y;
        window.Width = width;
        window.Height = height;
    }

    public void SetBounds(WorkspaceWindowState window, int x, int y, int width, int height)
    {
        // The gesture can finish just before a maximize or minimize command.
        if (!_windows.Contains(window))
            return;

        window.X = Math.Max(0, x);
        window.Y = Math.Max(0, y);
        window.Width = Math.Max(230, width);
        window.Height = Math.Max(170, height);
        Changed?.Invoke();
    }

    public void UpdateParameters(WorkspaceWindowState window, string parameter, object value)
    {
        if (!_windows.Contains(window))
            return;

        window.Parameters = new Dictionary<string, object>(window.Parameters) { [parameter] = value };
        Changed?.Invoke();
    }

    public void Remove(WorkspaceWindowState window)
    {
        if (_windows.Remove(window))
        {
            foreach (var child in _windows.Where(w => w.Descriptor.OwnerId == window.Id).ToArray())
                Remove(child);
            CancelConfirmation(window);
            Changed?.Invoke();
        }
    }

    internal void Clear()
    {
        foreach (var prompt in _confirmations.Values) prompt.Result.TrySetResult(false);
        _confirmations.Clear();
        _windows.Clear();
        Success = null;
        _z = 0;
        Changed?.Invoke();
    }
}
