namespace Xurlex.HybridUI.Workspace;

// Capacidades de interfaz. El servidor decide además el acceso a cada recurso.
internal static class PermisosWorkspace
{
    internal static (string? Consulta, string? Escritura) Requisitos(WorkspaceWindowDescriptor d) =>
        d.Module switch
        {
            "usuarios-lista" => ("Usuarios.Ver", null),
            "usuario-ficha" => ("Usuarios.Ver", d.Entity == "0" ? "Usuarios.Crear" : null),
            "roles-v2" => ("Roles.Ver", null),
            "rol-ficha" => ("Roles.Ver", d.Entity is null ? "Roles.Crear" : "Roles.Editar"),
            "personas-lista" => ("Personas.Ver", null),
            "persona" => (d.Entity is null ? "Personas.Crear" : "Personas.Ver", null),
            "gestiones-v2" or "expediente-v2" or "movimiento-detalle" or "visor-adjunto" => ("Gestiones.Ver", null),
            "gestiones-editor" => (d.Entity is null ? "Gestiones.Crear" : "Gestiones.Ver",
                d.Entity is null ? "Gestiones.Crear" : "Gestiones.Editar"),
            "movimiento-editor" => ("Gestiones.Ver", "Gestiones.Editar"),
            "agenda-v2" or "agenda-config" or "agenda-evento" or "agenda-vinculo" => ("Agenda.Ver", null),
            "estudio-config" => ("Roles.Editar", null),
            "facturacion-v2" or "facturacion-simulada-v2" or "facturacion-homologacion-v2" => (IurixBlazor.Shared.Helpers.Permisos.Facturas.Ver, null),
            "clasificaciones-v2" => ("ClasificacionPersonas.Ver", null),
            "parametros-judiciales-v2" => ("Roles.Editar", "Roles.Editar"),
            "seleccion-presupuesto-factura" => ("Presupuestos.Ver", "Facturas.Crear"),
            "parametros-fiscales-v2" or "consulta-produccion-v2" => ("Facturas.Ver", "Roles.Editar"),
            "facturacion-nueva-v2" or "asociado-factura" or "cobros-factura" or "selector-receptor-factura" or "vista-previa-factura" => (IurixBlazor.Shared.Helpers.Permisos.Facturas.Ver, IurixBlazor.Shared.Helpers.Permisos.Facturas.Crear),
            "recibo-imputacion-v2" => ("Recibos.Ver", "CuentasCorrientes.Editar"),
            "recibos-v2" => (Xurlex.HybridUI.Economia.EconomiaApi.VerRecibos, null),
            "recibo-nuevo-v2" => (Xurlex.HybridUI.Economia.EconomiaApi.VerRecibos, Xurlex.HybridUI.Economia.EconomiaApi.Confirmar),
            "cuentas-corrientes-v2" => (Xurlex.HybridUI.Economia.EconomiaApi.VerCuenta, null),
            "ajustes-variables-v2" or "ajuste-variable-ficha" => (Xurlex.HybridUI.AjustesVariables.AjustesApi.Ver, null),
            "presupuestos-v2" or "presupuesto-ficha" => (Xurlex.HybridUI.Presupuestos.PresupuestosV2Api.Permiso, null),
            "presupuesto-nuevo" => (Xurlex.HybridUI.Presupuestos.PresupuestosV2Api.Permiso, Xurlex.HybridUI.Presupuestos.PresupuestosV2Api.Crear),
            "presupuesto-correo" => (Xurlex.HybridUI.Presupuestos.PresupuestosV2Api.Permiso, Xurlex.HybridUI.Presupuestos.PresupuestosV2Api.Enviar),
            _ => (null, null)
        };
}
