namespace Xurlex.HybridUI.Workspace;

public interface IPersonaEditLease
{
    IDisposable? TryAcquire(int personaId);
}
