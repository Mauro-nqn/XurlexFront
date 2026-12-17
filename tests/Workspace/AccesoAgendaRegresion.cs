using IurixBlazor.Services;
using Xurlex.HybridUI.Agenda;
using Xurlex.HybridUI.Workspace;

namespace Workspace.Regression;

internal static class AccesoAgendaRegresion
{
    public static void Verificar()
    {
        var workspace = new WorkspaceWindowService();
        var comandos = new GestionesWorkspace(workspace, new FichaTestAuth(), []);

        comandos.NuevoEventoDesdeAcceso();
        var agenda = workspace.Windows.Single(w => w.Descriptor.Module == "agenda-v2");
        var evento = workspace.Windows.Single(w => w.Descriptor.Module == "agenda-evento");
        Exigir(workspace.Active == evento, "El alta debe quedar por delante al iniciar con un Workspace vacío.");
        Exigir(ReferenceEquals(evento.Parameters[nameof(AgendaFormulario.Origen)], agenda),
            "La ficha debe identificar a Agenda como origen.");

        workspace.Minimize(evento);
        comandos.NuevoEventoDesdeAcceso();
        Exigir(workspace.Windows.Count == 2 && workspace.Active == evento,
            "Repetir el acceso restaura la ficha existente.");

        workspace.Minimize(agenda);
        comandos.NuevoEventoDesdeAcceso();
        Exigir(workspace.Active == evento && agenda.Mode == WorkspaceMode.Minimized,
            "El alta no cambia el estado de una Agenda ya abierta.");

        AgendaRoute.AbrirEn(workspace);
        Exigir(workspace.Active == agenda && agenda.Mode == WorkspaceMode.Maximized && workspace.Windows.Count == 2,
            "El acceso de consulta sí restaura Agenda sin duplicarla.");
        VerificarInicio();
        Console.WriteLine("OK acceso a Nuevo evento, orden, deduplicación y restauración de Agenda.");
    }

    private static void VerificarInicio()
    {
        var workspace = new WorkspaceWindowService { AbrirListadosRestaurados = true };
        Exigir(!workspace.ConsumirInicioSesion(), "Un circuito restaurado carece de señal de ingreso.");
        workspace.RegistrarInicioSesion();
        Exigir(workspace.ConsumirInicioSesion() && !workspace.ConsumirInicioSesion(),
            "La señal del ingreso se consume una sola vez.");

        var previo = System.Text.Json.JsonSerializer.Deserialize<AgendaPreferencias>("""{"Vista":"listWeek","Mia":false}""")!;
        Exigir(!previo.AbrirAlIniciar && previo.InicioMaximizado && previo.Vista == "listWeek" && !previo.Mia,
            "Las preferencias previas conservan sus valores y reciben los predeterminados de arranque.");

        var configurado = previo with { AbrirAlIniciar = true, Filtro = "creados" };
        var agenda = AgendaRoute.AbrirEn(workspace, configurado);
        Exigir(agenda.Mode == WorkspaceMode.Maximized, "La modalidad personal de Agenda prevalece al iniciar sesión.");
        Exigir(ReferenceEquals(agenda.Parameters[nameof(AgendaPanel.PreferenciasIniciales)], configurado),
            "Agenda recibe la vista y los filtros leídos en el mismo perfil.");
        Exigir(ReferenceEquals(agenda, AgendaRoute.AbrirEn(workspace)),
            "La ruta inicial de Agenda reutiliza la instancia automática.");
        var restaurada = AgendaRoute.AbrirEn(new(), configurado with { InicioMaximizado = false });
        Exigir(restaurada.Mode == WorkspaceMode.Floating, "La apertura restaurada conserva el modo flotante.");
    }

    private static void Exigir(bool condicion, string mensaje)
    {
        if (!condicion) throw new InvalidOperationException(mensaje);
    }
}
