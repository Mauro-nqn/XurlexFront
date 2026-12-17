namespace IurixBlazor.Shared;

internal static class MenuTrabajo
{
    internal sealed record Acceso(string Nombre, string Ruta, string? Permiso = null);
    internal sealed record Grupo(string Nombre, string Icono, Acceso[] Accesos);

    internal static readonly Acceso Inicio = new("Inicio", "/main");
    internal static readonly Acceso Agenda = new("Agenda", "/agenda-v2", "Agenda.Ver");
    internal static readonly Acceso Gestiones = new("Gestiones", "/gestiones-v2", "Gestiones.Ver");
    internal static readonly Acceso Personas = new("Personas", "/personas-v2", "Personas.Ver");
    internal static readonly Acceso Usuarios = new("Usuarios", "/usuarios-v2", "Usuarios.Ver");
    internal static readonly Acceso Roles = new("Roles y permisos", "/admin/roles-v2", "Roles.Ver");
    internal static readonly Acceso Estudio = new("Configuración del estudio", "/config/estudio", "Roles.Editar");

    internal static readonly Acceso[] PantallasIniciales = [Inicio, Agenda, Gestiones, Personas, Usuarios, Roles];

    internal static readonly Grupo[] Grupos =
    [
        new("Inicio", "house-door", [Inicio]),
        new("Agenda", "calendar-week", [Agenda, new("Configuración de agenda", "/agenda-v2/configuracion", "Agenda.Ver")]),
        new("Gestiones", "folder2-open", [Gestiones, new("Escritos", "/escritos", "Gestiones.Ver"),
            new("Editor de escritos", "/editor?origen=navbar", "Gestiones.Ver")]),
        new("Personas", "people", [Personas]),
        new("Presupuestos y honorarios", "file-earmark-text", [
            new("Presupuestos V2", "/presupuestos-v2", Xurlex.HybridUI.Presupuestos.PresupuestosV2Api.Permiso),
            new("Presupuestos clásicos", "/presupuestos"),
            new("Distribución de honorarios", "/distribucion-honorarios")]),
        new("Facturación", "receipt", [
            new("Facturación V2", "/facturacion-v2", "Facturas.Ver"),
            new("Nueva factura V2", "/facturacion-v2/nueva", "Facturas.Crear"),
            new("Comprobantes clásicos", "/facturas", "Facturas.Ver"),
            new("Nueva factura clásica", "/facturas/nueva", "Facturas.Crear"),
            new("Recibos V2", "/recibos-v2", Xurlex.HybridUI.Economia.EconomiaApi.VerRecibos),
            new("Cuenta corriente V2", "/cuentas-corrientes-v2", Xurlex.HybridUI.Economia.EconomiaApi.VerCuenta)]),
        new("Caja", "cash-stack", [new("Rubros", "/rubros"),
            new("Centros de costo", "/centros-costo")]),
        new("Informes", "bar-chart", [new("Honorarios", "/informes/honorarios"), new("Listado de gestiones", "/procesos/listado")]),
        new("Parámetros judiciales", "bank", [
            new("Jurisdicciones", "/jurisdicciones"), new("Circunscripciones", "/circunscripciones"),
            new("Juzgados", "/juzgados"), new("Secretarías", "/secretarias"), new("Tipos de proceso", "/tiposproceso"),
            new("Estados de proceso", "/tiposestadoproceso"),
            new("Caracteres de intervención", "/caracteresintervencion", "CaracteresIntervencion.Ver")]),
        new("Parámetros de Personas y Gestiones", "people", [
            new("Clasificación de personas V2", "/parametros-v2/clasificaciones", "ClasificacionPersonas.Ver"),
            new("Clasificación de personas clásica", "/clasificacionpersona", "ClasificacionPersonas.Ver"),
            new("Domicilios", "/domicilios", "Domicilios.Ver"), new("Grupos de gestión", "/gruposgestion")]),
        new("Facturación e impuestos", "sliders", [
            new("Parámetros judiciales V2", "/parametros-v2/judiciales", "Roles.Editar"),
            new("Puntos de venta V2", "/parametros-v2/puntos-venta", "Roles.Editar"),
            new("Autenticación ARCA V2", "/parametros-v2/autenticacion-arca", "Roles.Editar"),
            new("Puntos de venta clásicos", "/puntos-venta"), new("Autenticación AFIP clásica", "/afip-auth"),
            new("Tipos de comprobante", "/tipo-comprobantes"), new("Alícuotas IVA", "/ivaalicuotas"),
            new("Condición IVA", "/condicioniva")]),
        new("Parámetros económicos", "cash-stack", [
            new("Ajustes Variables V2", "/ajustes-variables-v2", Xurlex.HybridUI.AjustesVariables.AjustesApi.Ver),
            new("Ajustes variables clásicos", "/ajustes-variables", Xurlex.HybridUI.AjustesVariables.AjustesApi.Ver),
            new("Medios de pago", "/medios-pago")]),
        new("Parámetros de Agenda", "calendar-week", [new("Tipos de agendamiento", "/tipo-agendamiento")]),
        new("Administración", "shield-lock", [Usuarios, Roles, Estudio]),
        new("Transición", "clock-history", [new("Agenda clásica", "/agendas"), new("Personas clásica", "/personas", "Personas.Ver"),
            new("Gestiones clásica", "/gestiones", "Gestiones.Ver"), new("Usuarios clásica", "/usuarios", "Usuarios.Ver"),
            new("Roles clásica", "/admin/roles", "Roles.Ver"), new("Collabora", "/collabora"),
            new("Editor Casual", "/casual"), new("Google", "/google-test")])
    ];
}
