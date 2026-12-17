namespace Xurlex.HybridUI.Agenda;

public sealed class AgendaCampanaHost
{
    public Func<Task>? Alternar { get; set; }
    public Action<int>? ActualizarContador { get; set; }
}
