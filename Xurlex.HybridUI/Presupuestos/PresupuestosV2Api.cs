using System.Globalization;
using System.Net.Http.Json;
using IurixBlazor.Services.Http;
using IurixBlazor.Shared.Enums;

namespace Xurlex.HybridUI.Presupuestos;

internal sealed record PresupuestoFila(int Id, string Nombre, DateTime Fecha, EstadoPresupuesto Estado,
    decimal Total, string Cliente, int? GestionId, string? GestionReferencia, bool Enviado, DateTime? FechaEnvio, bool PuedeEditar, bool PuedeDuplicar, bool PuedeEliminar,
    string? Distribucion, string[] Ajustes, bool AjusteMixto, string? Medio,
    bool ReferenciasHistoricas, bool AjusteParcial, EstadoActualizacion Actualizacion);
internal sealed record CatalogoFiltrosPresupuestos(OpcionPresupuesto[] Ajustes, OpcionPresupuesto[] Distribuciones, bool PuedeGestiones);
internal sealed record PdfPresupuesto(byte[] Bytes, string? Revision);
internal sealed record PresupuestoPagina(PresupuestoFila[] Items, int Total);
public sealed record ClientePresupuesto(int Id, string? Nombre, string? Apellido, string? RazonSocial,
    string? Cuit, string? Dni, string? Domicilio, string? Ciudad, string? Provincia, string? CondicionIva)
{
    internal string NombreVisible => string.IsNullOrWhiteSpace(RazonSocial) ? $"{Nombre} {Apellido}".Trim() : RazonSocial;
}
internal sealed record ItemPresupuesto(int Id, string? Descripcion, decimal Cantidad, decimal PrecioUnitario,
    decimal Alicuota, string? Ajuste, decimal? VariableValorUsado, decimal? VariableCoef, int IvaAlicuotaId,
    int? AjusteVariableId)
{
    internal decimal Neto => Cantidad * PrecioUnitario;
}
internal sealed record PresupuestoCabecera(int Id, string Nombre, DateTime Fecha, EstadoPresupuesto Estado,
    decimal Neto, decimal Iva, decimal Total, int? PlazoValidezDias, string? Observaciones, bool Enviado,
    DateTime? FechaEnvio, DateTimeOffset? RevalorizadoUtc, string? Distribucion, ClientePresupuesto Cliente,
    ItemPresupuesto[] Items, int? DistribucionHonorarioId, string? ObservacionesPublicas, string? NotasInternas);
internal sealed record GestionPresupuesto(int Id, string Responsable, string? Referencia);
internal sealed record PresupuestoConsulta(PresupuestoCabecera Ficha, GestionPresupuesto[] Gestiones,
    bool PuedeEditar, string? Revision, bool AjusteMixto, EquivalenciaPresupuesto[] Equivalencias, bool PuedeEliminar,
    bool PuedeDuplicar, bool ReferenciasHistoricas, bool AjusteParcial, EstadoActualizacion Actualizacion, bool HastaFacturacion = false, decimal? TotalContractual = null);
internal sealed record EquivalenciaPresupuesto(int VariableId, string Etiqueta, decimal Valor, decimal Unidades, DateTimeOffset? VigenteDesde);
internal sealed record DatosComerciales(EstadoPresupuesto Estado, bool Ajustable, string Revision, EventoComercial[] Historial);
internal sealed record EventoComercial(string Operacion, int ActorId, DateTime FechaUtc, System.Text.Json.JsonElement Datos, string? Usuario = null);
internal sealed record FiltrosPresupuestos(string Texto, EstadoPresupuesto? Estado, DateOnly? Desde, DateOnly? Hasta,
    int? Ajuste = null, int? Distribucion = null, bool? Enviado = null, int? Gestion = null,
    EstadoActualizacion? Actualizacion = null);
public enum EstadoActualizacion { SinAjuste, Actualizado, Desactualizado, SaldoDesactualizado, Consolidado, RevisarReferencia }
public sealed record LineaActualizacion(string? Descripcion, string? Variable, decimal? Referencia, decimal? Vigente,
    decimal? UnidadesOriginales, decimal? UnidadesFacturadas, decimal? UnidadesPendientes,
    decimal Facturado, decimal SaldoAnterior, decimal SaldoActualizado);
public sealed record PreviaActualizacion(EstadoActualizacion Estado, string? Motivo, LineaActualizacion[]? Lineas,
    decimal Facturado, decimal Anterior, decimal Actualizado, decimal Diferencia, decimal TotalResultante, string? Revision = null);
internal sealed record OpcionPresupuesto(int Id, string? Nombre, decimal Porcentaje, decimal ValorActual, bool Activa, DateTimeOffset? VigenteDesde);
internal sealed record OpcionesPresupuesto(OpcionPresupuesto[] Distribuciones, OpcionPresupuesto[] Iva, OpcionPresupuesto[] Ajustes);
internal sealed record PresupuestoGuardado(int Id);
internal sealed record CorreoPresupuesto(string? Destinatario, string Asunto, string Cuerpo, bool Reenvio, bool PuedeEnviar,
    EventoCorreo[] Historial, bool HistoricoAmbiguo, string[]? Destinatarios);
internal sealed record EventoCorreo(string Operacion, DateTime FechaUtc, int ActorId, string? Destinatario, string? Medio, string? Usuario = null);
internal sealed record SolicitudCorreoPresupuesto(Guid SolicitudId, string Destinatario, string Asunto, string Cuerpo, bool ConfirmarReenvio, string? DocumentoRevision, bool RevisarHistorico);
internal sealed record RespuestaCorreoPresupuesto(string Mensaje);
internal sealed class LineaBorrador
{
    internal Microsoft.AspNetCore.Components.ElementReference DescripcionInput;
    public int? Id { get; set; }
    public string? Descripcion { get; set; }
    public decimal Cantidad { get; set; } = 1;
    public decimal PrecioUnitario { get; set; }
    public int IvaAlicuotaId { get; set; }
}
internal sealed class BorradorPresupuesto
{
    public string? Nombre { get; set; }
    public int PersonaId { get; set; }
    public int? DistribucionHonorarioId { get; set; }
    public DateOnly Fecha { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public int? PlazoValidezDias { get; set; } = 15;
    public string? ObservacionesPublicas { get; set; }
    public string? NotasInternas { get; set; }
    public List<LineaBorrador> Items { get; } = [];
    public string? Revision { get; set; }
    public int? OrigenId { get; set; }
    public int? AjusteVariableId { get; set; }
}

internal sealed class PresupuestosV2Api(IApiRequestSender sender)
{
    internal const string Permiso = "Presupuestos.Ver";
    internal const string Crear = "Presupuestos.Crear";
    internal const string Editar = "Presupuestos.Editar";
    internal const string Eliminar = "Presupuestos.Eliminar";
    internal const string Enviar = "Presupuestos.Enviar";
    internal const int Tamano = 25;
    internal static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

    internal Task<PresupuestoPagina> ListarAsync(FiltrosPresupuestos filtro, int pagina, CancellationToken ct, int? personaId = null)
    {
        var query = $"pagina={pagina}&tamano={Tamano}&q={Uri.EscapeDataString(filtro.Texto.Trim())}";
        if (personaId is { } cliente) query += $"&personaId={cliente}";
        if (filtro.Estado is { } estado) query += $"&estado={(int)estado}";
        if (filtro.Desde is { } desde) query += $"&desde={desde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        if (filtro.Hasta is { } hasta) query += $"&hasta={hasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        if (filtro.Ajuste is { } a) query += $"&ajuste={a}";
        if (filtro.Distribucion is { } d) query += $"&distribucion={d}";
        if (filtro.Enviado is { } e) query += $"&enviado={e}";
        if (filtro.Gestion is { } g) query += $"&gestion={g}";
        if (filtro.Actualizacion is { } c) query += $"&actualizacion={(int)c}";
        return LeerAsync<PresupuestoPagina>($"api/presupuestos-v2?{query}", ct);
    }

    internal Task<ConsultaComercial> SaldoComercialAsync(int id, CancellationToken ct) =>
        LeerAsync<ConsultaComercial>($"api/presupuestos-v2/{id}/saldo-comercial", ct);

    internal Task<EnvioPresupuestoFila[]> HistorialEnviosAsync(int id, CancellationToken ct) =>
        LeerAsync<EnvioPresupuestoFila[]>($"api/presupuestos-v2/{id}/historial-envios", ct);

    internal Task<DatosComerciales> ComercialAsync(int id, CancellationToken ct) =>
        LeerAsync<DatosComerciales>($"api/presupuestos-v2/{id}/comercial", ct);

    internal async Task<PreviaCobroComercial> PreviaCobroAsync(int id, decimal importe, PartidaCobroComercial[]? partidas, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post, $"api/presupuestos-v2/{id}/previa-cobro",
            JsonContent.Create(new { importe, partidas }), ct);
        await VerificarAsync(respuesta, ct);
        return (await respuesta.Content.ReadFromJsonAsync<PreviaCobroComercial>(cancellationToken: ct))!;
    }

    internal async Task CambiarComercialAsync(int id, string operacion, object datos, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post, $"api/presupuestos-v2/{id}/{operacion}", JsonContent.Create(datos), ct);
        await VerificarAsync(respuesta, ct);
    }

    internal Task<PreviaActualizacion> PrevisualizarActualizacionAsync(int id, CancellationToken ct) =>
        LeerAsync<PreviaActualizacion>($"api/presupuestos-v2/{id}/actualizacion", ct);

    internal Task<CatalogoFiltrosPresupuestos> CatalogoFiltrosAsync(CancellationToken ct) =>
        LeerAsync<CatalogoFiltrosPresupuestos>("api/presupuestos-v2/filtros", ct);

    internal Task<PresupuestoConsulta> ConsultarAsync(int id, CancellationToken ct) =>
        LeerAsync<PresupuestoConsulta>($"api/presupuestos-v2/{id}", ct);

    internal Task<OpcionesPresupuesto> OpcionesAsync(CancellationToken ct) =>
        LeerAsync<OpcionesPresupuesto>("api/presupuestos-v2/opciones", ct);

    internal Task<ClientePresupuesto[]> BuscarClienteAsync(string q, CancellationToken ct) =>
        LeerAsync<ClientePresupuesto[]>($"api/presupuestos-v2/clientes?q={Uri.EscapeDataString(q)}", ct);

    internal async Task RegistrarEnvioAsync(int id, string medio, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post, $"api/presupuestos-v2/{id}/enviado", JsonContent.Create(new { medio }), ct);
        await VerificarAsync(respuesta, ct);
    }

    internal Task<CorreoPresupuesto> PrepararCorreoAsync(int id, CancellationToken ct) =>
        LeerAsync<CorreoPresupuesto>($"api/presupuestos-v2/{id}/correo", ct);

    internal async Task<string> EnviarAsync(int id, SolicitudCorreoPresupuesto solicitud, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post, $"api/presupuestos-v2/{id}/correo", JsonContent.Create(solicitud), ct);
        await VerificarAsync(respuesta, ct);
        return (await respuesta.Content.ReadFromJsonAsync<RespuestaCorreoPresupuesto>(cancellationToken: ct))!.Mensaje;
    }

    internal async Task EliminarAsync(int id, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Delete, $"api/presupuestos-v2/{id}", cancellationToken: ct);
        await VerificarAsync(respuesta, ct);
    }

    internal async Task<int> GuardarAsync(int? id, BorradorPresupuesto borrador, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(id.HasValue ? HttpMethod.Put : HttpMethod.Post,
            id.HasValue ? $"api/presupuestos-v2/{id}" : "api/presupuestos-v2", JsonContent.Create(borrador), ct);
        await VerificarAsync(respuesta, ct);
        return (await respuesta.Content.ReadFromJsonAsync<PresupuestoGuardado>(cancellationToken: ct)
            ?? throw new HttpRequestException("El servidor devolvió una respuesta vacía.")).Id;
    }
    internal async Task<PdfPresupuesto> PdfAsync(int id, CancellationToken ct, bool cliente = false)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Get, $"api/presupuestos-v2/{id}/{(cliente ? "correo/" : "")}pdf", cancellationToken: ct);
        respuesta.EnsureSuccessStatusCode();
        return new(await respuesta.Content.ReadAsByteArrayAsync(ct),
            respuesta.Headers.TryGetValues("X-Presupuesto-Documento", out var valores) ? valores.FirstOrDefault() : null);
    }

    private async Task<T> LeerAsync<T>(string ruta, CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Get, ruta, cancellationToken: ct);
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
            ?? throw new HttpRequestException("El servidor devolvió una respuesta vacía.");
    }

    private static async Task VerificarAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        if (respuesta.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Conflict)
        {
            using var cuerpo = System.Text.Json.JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(ct));
            if (cuerpo.RootElement.TryGetProperty("error", out var error) && error.GetString() is { } mensaje)
                throw new ValidacionPresupuestoException(mensaje);
        }
        respuesta.EnsureSuccessStatusCode();
    }

    internal static string Importe(decimal valor) => valor.ToString("C2", Cultura);
    internal static string ActualizacionVisible(EstadoActualizacion estado) => estado switch
    {
        EstadoActualizacion.SinAjuste => "Sin ajuste",
        EstadoActualizacion.Actualizado => "Actualizado",
        EstadoActualizacion.Desactualizado => "Desactualizado",
        EstadoActualizacion.SaldoDesactualizado => "Saldo pendiente desactualizado",
        EstadoActualizacion.Consolidado => "Consolidado por facturación total",
        _ => "Referencia histórica pendiente de revisión"
    };
    internal static string FechaEnvioVisible(DateTime? fecha) => fecha is { } utc
        ? IurixBlazor.Shared.Helpers.HoraHelper.FromUtcToArUnspecified(utc).ToString("dd/MM/yyyy HH:mm", Cultura)
        : "";
    internal static string EstadoVisible(EstadoPresupuesto estado) => estado switch
    {
        EstadoPresupuesto.FacturadoParcial => "Facturado parcial",
        EstadoPresupuesto.FacturadoTotal => "Facturado total",
        EstadoPresupuesto.Cancelado => "Anulado",
        EstadoPresupuesto.Asignado => "Aprobado",
        _ => estado.ToString()
    };

    internal static string Mensaje(Exception ex, string alternativa) => (ex as HttpRequestException)?.StatusCode switch
    {
        System.Net.HttpStatusCode.Unauthorized => "La sesión venció. Volvé a ingresar.",
        System.Net.HttpStatusCode.Forbidden => "Tu cuenta no tiene acceso a esta consulta.",
        System.Net.HttpStatusCode.NotFound => "El presupuesto ya no está disponible.",
        System.Net.HttpStatusCode.Conflict => "El presupuesto cambió o tiene vínculos consolidados. Volvé a abrirlo antes de editar.",
        System.Net.HttpStatusCode.BadRequest => "Revisá el cliente, la distribución y los datos de los conceptos.",
        System.Net.HttpStatusCode.ServiceUnavailable => "El generador de PDF no está disponible. Revisá la configuración del servidor.",
        _ => alternativa
    };
}

internal sealed class ValidacionPresupuestoException(string mensaje) : Exception(mensaje);

internal sealed record ConsultaComercial(ResumenComercial? Datos, string? Error);
internal sealed record ResumenComercial(decimal TotalOriginal, decimal TotalActualizado, decimal Cobrado, decimal Pendiente,
    string? Variable, decimal? Referencia, decimal? ReferenciaVigente, decimal? UnidadesContratadas, decimal? UnidadesCanceladas,
    decimal? UnidadesPendientes, decimal? SaldoProyectado, decimal? TotalProyectado, string Revision, ConceptoComercial[] Conceptos, int? FacturaSimuladaId, string? Nombre = null);
internal sealed record ConceptoComercial(int Id, string Descripcion, decimal Saldo, decimal Proyectado, string? Variable, decimal? Referencia, decimal? ReferenciaVigente, decimal? UnidadesPendientes);

internal sealed record PartidaCobroComercial(int ConceptoId, decimal Importe);
internal sealed record PreviaCobroComercial(string Revision, PartidaCobroComercial[] Asignaciones, decimal Excedente);

internal sealed record EnvioPresupuestoFila(long Id, DateTime FechaUtc, string Operacion, string? Medio, int ActorId = 0, string? Usuario = null);
