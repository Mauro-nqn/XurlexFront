using Microsoft.AspNetCore.Authorization;

namespace IurixBlazor.Shared.Helpers;

public static class PoliticasHybridUI
{
    public static void Registrar(AuthorizationOptions options)
    {
        string[] permisos =
        [
            Xurlex.HybridUI.AjustesVariables.AjustesApi.Ver,
            Xurlex.HybridUI.Economia.EconomiaApi.VerRecibos, Xurlex.HybridUI.Economia.EconomiaApi.VerCuenta,
            Xurlex.HybridUI.Presupuestos.PresupuestosV2Api.Permiso,
            Permisos.Personas.Ver, Permisos.Agenda.Ver,
            Permisos.ClasificacionPersonas.Ver,
            Permisos.Facturas.Ver, Permisos.Facturas.Crear,
            Permisos.Gestiones.Ver, Permisos.Gestiones.Editar,
            Permisos.Usuarios.Ver, Permisos.Usuarios.Crear, Permisos.Usuarios.Editar, Permisos.Usuarios.Eliminar,
            Permisos.Roles.Ver, Permisos.Roles.Crear, Permisos.Roles.Editar, Permisos.Roles.Eliminar
        ];

        foreach (var permiso in permisos)
            options.AddPolicy(permiso, policy => policy.RequireAuthenticatedUser().RequireClaim("Permiso", permiso));
    }
}

