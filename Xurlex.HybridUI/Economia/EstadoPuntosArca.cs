namespace Xurlex.HybridUI.Economia;

internal sealed record PuntoArca(int Numero, string Modalidad, bool Bloqueado, DateOnly? Baja)
{
    internal string Estado => Baja.HasValue ? "Dado de baja" : Bloqueado ? "Bloqueado por ARCA" :
        Modalidad == "CAE" ? "Catálogo ARCA · CAE" : "Modalidad " + Modalidad;
}
internal sealed record AvisoArca(string Codigo, string Texto);
internal sealed record ConsultaPuntosArca(string Cuit, DateTimeOffset Fecha, string Estado, PuntoArca[] Puntos,
    AvisoArca[] Errores, AvisoArca[] Eventos)
{
    internal string Resultado => Estado switch
    {
        "Informado" => $"{Puntos.Length} puntos informados",
        "Vacio" => "Catálogo vacío",
        "SinResultados602" => "ARCA no informó puntos de venta (602)",
        _ => "Consulta remota no disponible"
    };
}
internal sealed record PuntoArcaVerificado(PuntoArca Punto, DateTimeOffset Fecha);
internal sealed record EstadoPuntosArca(bool PersistenciaDisponible, ConsultaPuntosArca? Consulta, PuntoArcaVerificado[] Verificados)
{
    internal string EstadoDe(int numero)
    {
        if (numero == 0) return "Interno no fiscal";
        if (Consulta?.Puntos.FirstOrDefault(p => p.Numero == numero) is { } actual) return actual.Estado;
        if (Verificados.Any(v => v.Punto.Numero == numero)) return "Histórico · sin habilitación vigente";
        if (Consulta?.Estado is "Informado" or "Vacio" or "SinResultados602") return "No informado en la última consulta";
        return Consulta is null ? "Configurado localmente sin verificar" : "Consulta remota no disponible";
    }
}