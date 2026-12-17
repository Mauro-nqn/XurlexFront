namespace Xurlex.HybridUI.Roles;

internal static class ImpactoPermisos
{
    internal static string Cantidad(int cantidad) => $"{cantidad} {(cantidad == 1 ? "permiso" : "permisos")}";

    internal static string NombreModulo(string modulo) => modulo switch
    {
        "CaracteresIntervencion" => "Caracteres de intervención",
        "ClasificacionPersonas" => "Clasificación de personas",
        "CuentasCorrientes" or "Cuentas Corrientes" => "Cuentas corrientes",
        _ => modulo
    };

    internal static string Nombre(string codigo, IEnumerable<PermisoCatalogo> catalogo)
    {
        var permiso = catalogo.FirstOrDefault(p => p.Codigo == codigo);
        return permiso is null ? codigo : $"{NombreModulo(permiso.Modulo)} · {permiso.Descripcion}";
    }

    internal static string Resumen(IEnumerable<string> codigos, IEnumerable<PermisoCatalogo> catalogo)
    {
        var nombres = codigos.Select(c => Nombre(c, catalogo)).Order().ToArray();
        return nombres.Length > 0 ? string.Join("; ", nombres) : "Ninguno";
    }
}
