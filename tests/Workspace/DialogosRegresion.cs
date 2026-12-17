using Xurlex.HybridUI.Workspace;

namespace Workspace.Regression;

internal static class DialogosRegresion
{
    public static async Task VerificarAsync()
    {
        var workspace = new WorkspaceWindowService();
        var primera = workspace.Open(new("prueba", "1", "Primera", typeof(WorkspaceHost)));
        var segunda = workspace.Open(new("prueba", "2", "Segunda", typeof(WorkspaceHost)));
        var pendientePrimera = workspace.ConfirmAsync("Primera", "Confirmar", origin: primera);
        var pendienteSegunda = workspace.ConfirmAsync("Segunda", "Confirmar", origin: segunda);

        Exigir(!await workspace.ConfirmAsync("Duplicada", "Confirmar", origin: primera),
            "Una ficha no puede tener dos confirmaciones pendientes.");
        Exigir(!pendientePrimera.IsCompleted && !pendienteSegunda.IsCompleted,
            "Las dos fichas conservan sus propios diálogos.");

        workspace.Remove(primera);
        Exigir(!await pendientePrimera.WaitAsync(TimeSpan.FromSeconds(2)) && !pendienteSegunda.IsCompleted,
            "Cerrar una ficha cancela exclusivamente su diálogo.");
        workspace.CancelConfirmation(segunda);
        Exigir(!await pendienteSegunda.WaitAsync(TimeSpan.FromSeconds(2)),
            "Cancelar devuelve false.");

        var aceptar = workspace.ConfirmAsync("Aceptar", "Confirmar", origin: segunda);
        workspace.ResolveConfirmation(segunda, workspace.ConfirmationFor(segunda)!, true);
        Exigir(await aceptar.WaitAsync(TimeSpan.FromSeconds(2)), "Confirmar devuelve true.");
        Console.WriteLine("OK confirmaciones por origen, duplicados, cancelación y cierre.");
    }

    private static void Exigir(bool condicion, string mensaje)
    {
        if (!condicion) throw new InvalidOperationException(mensaje);
    }
}
