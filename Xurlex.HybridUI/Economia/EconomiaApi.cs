using System.Net.Http.Json;
using IurixBlazor.Services.Http;
using Xurlex.HybridUI.Presupuestos;

namespace Xurlex.HybridUI.Economia;

internal sealed class EconomiaApi(IApiRequestSender sender)
{
    internal static string NumeroComprobante(int codigo, int punto, long numero) =>
        $"{(codigo is 2 or 7 or 12 or 52 or 202 or 207 or 212 ? "ND" : codigo is 3 or 8 or 13 or 53 or 203 or 208 or 213 ? "NC" : "FC")} {punto:D4}-{numero:D8}";
    internal static string SaldoVisible(decimal saldo) =>
        $"{(saldo > 0 ? "Saldo deudor" : saldo < 0 ? "Saldo a favor" : "Sin saldo")} · {PresupuestosV2Api.Importe(-saldo)}";
    internal const string VerRecibos = "Recibos.Ver";
    internal const string VerCuenta = "CuentasCorrientes.Ver";
    internal const string Confirmar = "Recibos.Confirmar";

    internal Task<PaginaRecibos> RecibosAsync(int pagina, bool anulados, CancellationToken ct, string? q = null, DateOnly? desde = null, DateOnly? hasta = null, bool soloAnulados = false, int? personaId = null, bool conCredito = false, string? imputacion = null, int[]? recibos = null) =>
        LeerAsync<PaginaRecibos>($"api/recibos-v2?pagina={pagina}&incluirAnulados={anulados}&soloAnulados={soloAnulados}&q={Uri.EscapeDataString(q ?? "")}&desde={desde:yyyy-MM-dd}&hasta={hasta:yyyy-MM-dd}&personaId={personaId}&conCredito={conCredito}&imputacion={Uri.EscapeDataString(imputacion ?? "")}{string.Concat((recibos ?? []).Select(id => $"&recibos={id}"))}", ct);
    internal Task<EstadoPuntosArca> PuntosArcaAsync(int emisor, CancellationToken ct) => LeerAsync<EstadoPuntosArca>($"api/facturacion-v2/emisores/{emisor}/puntos-homologacion", ct);
    internal Task<HabilitacionHomologacion> HabilitacionHomologacionAsync(int emisor, CancellationToken ct) =>
        LeerAsync<HabilitacionHomologacion>($"api/facturacion-v2/emisores/{emisor}/habilitacion-homologacion", ct);

    internal Task<SerieHomologacionVista> SerieHomologacionAsync(int emisor, int persona, int punto, int concepto, CancellationToken ct, string operacion = "Factura") =>
        LeerAsync<SerieHomologacionVista>($"api/facturacion-v2/homologacion/serie?emisorId={emisor}&personaId={persona}&punto={punto}&concepto={concepto}&operacion={Uri.EscapeDataString(operacion)}", ct);

    internal async Task<ResultadoHomologacion> EmitirHomologacionAsync(object datos, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Post, "api/facturacion-v2/homologacion/emitir", JsonContent.Create(datos), ct);
        return await r.Content.ReadFromJsonAsync<ResultadoHomologacion>(cancellationToken: ct)
            ?? throw new InvalidOperationException("No se recibió el resultado del intento.");
    }

    internal Task<OpcionesRecibo> OpcionesAsync(CancellationToken ct) => LeerAsync<OpcionesRecibo>("api/recibos-v2/opciones", ct);
    internal Task<ClientePresupuesto[]> BuscarAsync(string nombre, CancellationToken ct) =>
        LeerAsync<ClientePresupuesto[]>($"api/recibos-v2/clientes?q={Uri.EscapeDataString(nombre)}", ct);

    internal Task<string[]> ComprobantesExcluidosAsync(int persona,CancellationToken ct) =>
        LeerAsync<string[]>($"api/recibos-v2/clientes/{persona}/comprobantes-excluidos",ct);
    internal Task<CargoReciboPendiente[]> ComprobantesAsync(int persona, CancellationToken ct) =>
        LeerAsync<CargoReciboPendiente[]>($"api/recibos-v2/clientes/{persona}/comprobantes", ct);

    internal Task<CuentaCliente> CuentaAsync(int persona, int pagina, DateOnly? desde, DateOnly? hasta, CancellationToken ct) =>
        LeerAsync<CuentaCliente>($"api/cuentas-corrientes-v2/{persona}?pagina={pagina}&desde={desde:yyyy-MM-dd}&hasta={hasta:yyyy-MM-dd}", ct);

    internal async Task<int> ConfirmarAsync(object payload, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Post, "api/recibos-v2/confirmar", JsonContent.Create(payload), ct);
        await ValidarAsync(r, ct);
        return (await r.Content.ReadFromJsonAsync<Identidad>(cancellationToken: ct))!.Id;
    }

    internal Task<OpcionesAplicacion> OpcionesAplicacionAsync(int reciboId, CancellationToken ct) =>
        LeerAsync<OpcionesAplicacion>($"api/recibos-v2/{reciboId}/aplicar", ct);

    internal async Task AplicarAsync(int reciboId, Guid clave, IReadOnlyList<ImporteCargoV2> aplicaciones, CancellationToken ct)
    {
        var solicitud = new { clave, aplicaciones };
        using var r = await sender.SendAsync(HttpMethod.Post, $"api/recibos-v2/{reciboId}/aplicar", JsonContent.Create(solicitud), ct);
        await ValidarAsync(r, ct);
    }

    internal async Task<byte[]> PdfReciboAsync(int id, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Get, $"api/recibos-v2/{id}/pdf", cancellationToken: ct);
        await ValidarAsync(r, ct);
        return await r.Content.ReadAsByteArrayAsync(ct);
    }

    internal async Task<OpcionEconomica[]> TiposSimuladosAsync(CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Get, "api/facturacion-v2/simulada/opciones", cancellationToken: ct);
        if (r.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden) return [];
        await ValidarAsync(r, ct);
        return (await r.Content.ReadFromJsonAsync<OpcionEconomica[]>(cancellationToken: ct)) ?? [];
    }

    internal async Task<int> EmitirSimuladaAsync(object datos, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Post, "api/facturacion-v2/simulada", JsonContent.Create(datos), ct);
        await ValidarAsync(r, ct);
        return (await r.Content.ReadFromJsonAsync<Identidad>(cancellationToken: ct))!.Id;
    }

    internal Task<ClasificacionInterna> ClasificarInternoAsync(int emisorId, int personaId, CancellationToken ct, string operacion = "Factura") =>
        LeerAsync<ClasificacionInterna>($"api/facturacion-v2/internos/clasificacion?emisorId={emisorId}&personaId={personaId}&operacion={Uri.EscapeDataString(operacion)}", ct);
    internal Task<FacturacionOpciones> OpcionesFacturacionAsync(CancellationToken ct) =>
        LeerAsync<FacturacionOpciones>("api/facturacion-v2/opciones", ct);

    internal Task<PaginaReceptores> BuscarReceptorPaginaAsync(string q, int pagina, CancellationToken ct) =>
        LeerAsync<PaginaReceptores>($"api/facturacion-v2/clientes?pagina={pagina}&q={Uri.EscapeDataString(q)}", ct);

    internal Task<ClientePresupuesto[]> ReceptorPorIdAsync(int id, CancellationToken ct) =>
        LeerAsync<ClientePresupuesto[]>($"api/facturacion-v2/clientes?personaId={id}", ct);

    internal Task<ClientePresupuesto[]> BuscarReceptorAsync(string q, CancellationToken ct) =>
        LeerAsync<ClientePresupuesto[]>($"api/facturacion-v2/clientes?q={Uri.EscapeDataString(q)}", ct);

    internal Task<PaginaComprobantesUnificados> ComprobantesUnificadosAsync(int pagina, string q, string filtros, CancellationToken ct) =>
        LeerAsync<PaginaComprobantesUnificados>($"api/facturacion-v2/comprobantes?pagina={pagina}&q={Uri.EscapeDataString(q)}{filtros}",ct);
    internal async Task<byte[]> PdfUnificadoAsync(ComprobanteUnificado f,CancellationToken ct)
    {
        if (f.Origen == "Propio") return await PdfComprobanteAsync(f.Id,ct,f.Punto > 0 && f.Cae is not null);
        var ruta = f.Operacion is Guid intento ? $"api/facturacion-v2/homologacion/{intento}/pdf" :
            $"api/facturacion-v2/archivo-fiscal?ambiente={f.Ambiente}&cuit={Uri.EscapeDataString(f.CuitEmisor)}&punto={f.Punto}&tipo={f.Codigo}&numero={f.Numero}&formato=pdf";
        using var respuesta = await sender.SendAsync(HttpMethod.Get,ruta,cancellationToken:ct);
        await ValidarAsync(respuesta,ct);
        return await LeerPdfAsync(respuesta,ct);
    }
    internal Task<FilaArchivoUnificado[]> ArchivoComprobanteAsync(ComprobanteUnificado f,CancellationToken ct) =>
        LeerAsync<FilaArchivoUnificado[]>($"api/facturacion-v2/archivo-fiscal?ambiente={f.Ambiente}&cuit={Uri.EscapeDataString(f.CuitEmisor)}&punto={f.Punto}&tipo={f.Codigo}&numero={f.Numero}",ct);

    internal Task<PaginaComprobantes> ComprobantesFacturacionAsync(int pagina, string q, int? personaId, CancellationToken ct, string filtros = "") =>
        LeerAsync<PaginaComprobantes>($"api/facturacion-v2?pagina={pagina}&q={Uri.EscapeDataString(q)}&personaId={personaId}{filtros}", ct);

    internal async Task<byte[]> PdfComprobanteAsync(int id, CancellationToken ct, bool electronico = false)
    {
        using var r = await sender.SendAsync(HttpMethod.Get, electronico ? $"api/factura/{id}/pdf-electronico" : $"api/facturacion-v2/{id}/pdf", cancellationToken: ct);
        await ValidarAsync(r, ct);
        return await LeerPdfAsync(r, ct);
    }

    internal static async Task<byte[]> LeerPdfAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        var bytes = await respuesta.Content.ReadAsByteArrayAsync(ct);
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw new InvalidOperationException("El servidor no devolvió un documento PDF.");
        return bytes;
    }

    internal Task<ComprobanteConsulta> ComprobanteAsync(int id, CancellationToken ct) =>
        LeerAsync<ComprobanteConsulta>($"api/facturacion-v2/{id}", ct);

    internal async Task<int> EmitirInternoAsync(object datos, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Post, "api/facturacion-v2/internos", JsonContent.Create(datos), ct);
        await ValidarAsync(r, ct);
        return (await r.Content.ReadFromJsonAsync<Identidad>(cancellationToken: ct))!.Id;
    }
    internal Task<IvaSimulado[]> IvaSimuladoAsync(CancellationToken ct) =>
        LeerAsync<IvaSimulado[]>("api/facturacion-v2/simulada/directa/opciones", ct);

    internal async Task<int> EmitirDirectaAsync(object datos, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Post, "api/facturacion-v2/simulada/directa", JsonContent.Create(datos), ct);
        await ValidarAsync(r, ct);
        return (await r.Content.ReadFromJsonAsync<Identidad>(cancellationToken: ct))!.Id;
    }

    internal Task<FacturaSimuladaFila[]> FacturasSimuladasAsync(CancellationToken ct) =>
        LeerAsync<FacturaSimuladaFila[]>("api/facturacion-v2/simulada", ct);

    internal async Task<byte[]> PdfSimuladoAsync(int id, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Get, $"api/facturacion-v2/simulada/{id}/pdf", cancellationToken: ct);
        await ValidarAsync(r, ct);
        return await r.Content.ReadAsByteArrayAsync(ct);
    }

    internal Task<EstadoReciboV2> EstadoReciboAsync(int id, CancellationToken ct) =>
        LeerAsync<EstadoReciboV2>($"api/recibos-v2/{id}/estado", ct);
    internal Task<VistaReciboConsulta> VistaReciboAsync(int id, CancellationToken ct) =>
        LeerAsync<VistaReciboConsulta>($"api/Recibos/{id}/vista", ct);

    internal async Task ConfigurarCuentaAsync(int personaId, bool activa, decimal? limiteCredito, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Patch, $"api/cuentas-corrientes-v2/{personaId}/configuracion",
            JsonContent.Create(new { activa, limiteCredito }), ct);
        await ValidarAsync(r, ct);
    }

    internal async Task AnularAsync(int reciboId, Guid clave, string motivo, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Post, $"api/recibos-v2/{reciboId}/anular",
            JsonContent.Create(new { clave, motivo }), ct);
        await ValidarAsync(r, ct);
    }

    internal Task<OrigenNotaHomologacion> OrigenNotaHomologacionAsync(Guid id,CancellationToken ct) =>
        LeerAsync<OrigenNotaHomologacion>($"api/facturacion-v2/homologacion/{id}/origen-nota",ct);

    internal Task<PaginaAsociados> AsociadosAsync(int emisor, int cliente, bool homologacion, int pagina, DateOnly? fecha, long? numero, string letra, CancellationToken ct) =>
        LeerAsync<PaginaAsociados>($"api/facturacion-v2/asociados?emisorId={emisor}&personaId={cliente}&homologacion={homologacion}&pagina={pagina}&fecha={fecha:yyyy-MM-dd}&numero={numero}&letra={Uri.EscapeDataString(letra)}", ct);

    internal Task<PaginaAnticipos> PresupuestosParaAnticipoAsync(int personaId, int pagina, CancellationToken ct) =>
        LeerAsync<PaginaAnticipos>($"api/presupuestos-v2/clientes/{personaId}/anticipos?pagina={pagina}", ct);

    internal Task<PaginaFacturable> FacturablesAsync(int? personaId, int pagina, string texto, CancellationToken ct) =>
        LeerAsync<PaginaFacturable>($"api/facturacion-v2/presupuestos?personaId={personaId}&pagina={pagina}&q={Uri.EscapeDataString(texto)}", ct);
    internal Task<PreviaCotizacionContrato> PreviaCotizacionAsync(int id,CancellationToken ct) =>
        LeerAsync<PreviaCotizacionContrato>($"api/presupuestos-v2/{id}/cotizacion-contractual",ct);
    internal async Task ConfirmarCotizacionAsync(int id,string revision,CancellationToken ct)
    {
        using var respuesta = await sender.SendAsync(HttpMethod.Post,$"api/presupuestos-v2/{id}/cotizacion-contractual",JsonContent.Create(new { Revision = revision }),ct);
        await ValidarAsync(respuesta,ct);
    }

    internal Task<ContratoFacturable> FacturableAsync(int id, CancellationToken ct) =>
        LeerAsync<ContratoFacturable>($"api/facturacion-v2/presupuestos/{id}", ct);

    private async Task<T> LeerAsync<T>(string ruta, CancellationToken ct)
    {
        using var r = await sender.SendAsync(HttpMethod.Get, ruta, cancellationToken: ct);
        await ValidarAsync(r, ct);
        return (await r.Content.ReadFromJsonAsync<T>(cancellationToken: ct))!;
    }

    private static async Task ValidarAsync(HttpResponseMessage r, CancellationToken ct)
    {
        if (r.StatusCode == System.Net.HttpStatusCode.Conflict || r.StatusCode == System.Net.HttpStatusCode.BadRequest)
        {
            var e = await r.Content.ReadFromJsonAsync<ErrorOperacion>(cancellationToken: ct);
            throw new InvalidOperationException(e?.Error ?? "Revisá los datos y el estado de la operación.");
        }
        r.EnsureSuccessStatusCode();
    }

    private sealed record Identidad(int Id);
    private sealed record ErrorOperacion(string? Error);
}

internal sealed record ReciboFila(int Id, DateTime Fecha, decimal Total, bool Anulado, string Cliente, bool EsV2, bool SinCaja, decimal? Imputado, decimal Reservado)
{
    internal string EstadoImputacion => Anulado || Imputado is null ? "—" :
        Imputado == 0 ? (Reservado > 0 ? "Reservado" : "Sin imputar") : Imputado < Total ? "Parcialmente imputado" : "Imputado";
    internal bool PuedeImputar => EsV2 && !Anulado && Disponible > 0;
    internal decimal? Disponible => Imputado is { } saldo ? Math.Max(0, Total - saldo - Reservado) : null;
}
internal sealed record PaginaRecibos(ReciboFila[] Items, int Total);
internal sealed record OpcionEconomica(int Id, string Nombre);
internal sealed record OpcionesRecibo(OpcionEconomica[] Cajas, OpcionEconomica[] Medios, OpcionEconomica[] Conceptos);
internal sealed record CuentaCliente(decimal Saldo, decimal CreditoDisponibleV2, decimal CreditoReservadoV2, decimal CreditoImputadoV2, int Total, MovimientoCliente[] Items, ClientePresupuesto? Cliente, decimal Debe, decimal Haber, decimal SaldoApertura, decimal SaldoAnterior, bool? Activa, DateTime? FechaApertura, decimal? LimiteCredito);
internal sealed record MovimientoCliente(int Id, DateTime Fecha, int OrigenTipo, int? OrigenId, string? Detalle, decimal Debe, decimal Haber, decimal Saldo, FotoCobro? PresupuestoHistorico, string? Comprobante = null);

internal sealed record CargoDisponible(int Id, DateTime Fecha, string? Detalle, decimal Saldo, decimal Importe, int? FacturaId);
internal sealed record OpcionesAplicacion(decimal ImporteOriginal, decimal Disponible, CargoDisponible[] Cargos);
internal sealed record ImporteCargoV2(int MovimientoCargoId, decimal Importe);

internal sealed record FotoCobro(int PresupuestoId, string Nombre, decimal TotalComercial, decimal CobrosAnteriores, decimal SaldoAnterior, decimal Importe, decimal SaldoPosterior, string? Variable, decimal? Referencia, decimal? UnidadesCanceladas, decimal? UnidadesPendientes);

internal sealed record FacturaSimuladaFila(int Id, DateTime Fecha, int PresupuestoId, decimal Total);

internal sealed record DocumentoReciboConsulta(int Id, DateTime Fecha, decimal Total, string? Observaciones);
internal sealed record CargoReciboConsulta(DateTime Fecha, string? Concepto, decimal Importe, int? FacturaId, int? PresupuestoId);
internal sealed record VistaReciboConsulta(DocumentoReciboConsulta Recibo, ClientePresupuesto Cliente, CargoReciboConsulta[] Imputaciones,
    decimal TotalImputado, bool Anulado, DateTime? FechaAnulacion, string? MotivoAnulacion);
public sealed record CargoReciboPendiente(int Id, int? FacturaId, DateTime Fecha, string? Detalle, decimal Importe, decimal Saldo, string? Comprobante = null);

internal sealed record IvaSimulado(int Id, decimal Porcentaje);

internal sealed record EmisorFactura(int Id, string Nombre, string Cuit, string? Condicion, bool Homologacion, bool Produccion);
internal sealed record PuntoFacturacion(int Id, int Numero, string Nombre);
internal sealed record TipoFacturaV2(int Id, string Nombre, int? CodigoAfip);
internal sealed record FacturacionOpciones(bool Desarrollo, DateOnly FechaLocal, EmisorFactura[] Emisores, PuntoFacturacion[] Puntos, TipoFacturaV2[] Tipos, IvaSimulado[] Alicuotas);
internal sealed record ComprobanteFila(int Id, int Numero, DateTime Fecha, decimal Total, int Punto, string Emisor, string Cliente, string Descripcion, string Letra, int Forma, bool TieneAutorizacion, string? Cae = null, DateTime? CaeFchVto = null, string? Moneda = null, bool PuedePrepararNota = false, int Codigo = 0, string? CuitEmisor = null, bool ConPresupuesto = false);
internal sealed record PaginaComprobantes(int Total, ComprobanteFila[] Items);
internal sealed record ConceptoConsultaFactura(string Descripcion, decimal Cantidad, decimal Precio, decimal Iva, int IvaAlicuotaId = 0);
internal sealed record DebitoComprobante(decimal Importe, decimal Imputado);
internal sealed record ComprobanteConsulta(int Id, DateTime Fecha, int Numero, int Punto, decimal Neto, decimal Iva, decimal Total,
    string Emisor, string CuitEmisor, int PersonaId, string Cliente, string? DocNro, string? Observaciones, string Descripcion,
    string Letra, bool TieneAutorizacion, ConceptoConsultaFactura[] Conceptos, int[] Presupuestos, DebitoComprobante[] Debitos, string? DocumentoActual, string? DomicilioActual,
    string? CondicionIvaActual, string? Cae, DateTime? CaeFchVto, ReciboImputadoVista[] Recibos, int UsuarioId = 0, int CbteTipo = 0, string? MonId = null, long? CbteAsocNro = null, bool Anulado = false, bool PuedePrepararNota = false, int Codigo = 0, int? CbteAsocPtoVta = null, string? Efecto = null);
internal sealed record ReciboImputadoVista(int Id, decimal Importe);
internal sealed record ClasificacionInterna(int TipoId, int Codigo, string Letra, bool DiscriminaIva, int IvaPredeterminadoId);

internal sealed record MedioReciboVista(string? Medio, decimal Importe, string? Referencia);
internal sealed record EstadoReciboV2(string? Usuario, string? Concepto, MedioReciboVista[]? Medios, string? MedioV1, bool RegistradoV2,
    decimal Imputado, decimal Reservado, decimal Disponible, bool PuedeImputar,
    AplicacionPresupuestoRecibo[]? AplicacionesPresupuesto = null);
internal sealed record AplicacionPresupuestoRecibo(int PresupuestoId, int ConceptoId, string Concepto, decimal Importe,
    DateTime FechaUtc, decimal? Unidades);
internal sealed record HabilitacionHomologacion(bool Habilitada, int[] Manuales, int[] Oficiales);
internal sealed record ResultadoHomologacion(Guid Operacion, string? Estado, string? Cae, string? Error);

internal sealed record SerieHomologacionVista(long? UltimoNumero, long? ProximoNumero, DateOnly? UltimaFecha);

internal sealed record PaginaReceptores(ClientePresupuesto[] Items, int Total);

public sealed record ConceptoAsociado(string Descripcion, decimal Cantidad, decimal Precio, int IvaId);
public sealed record FacturaAsociada(int? InternoId, Guid? HomologacionId, int Punto, long Numero, DateOnly Fecha,
    string Tipo, decimal Total, ConceptoAsociado[] Conceptos, int[]? Renglones = null, decimal? SaldoAcreditable = null, ConceptoAsociado[]? ConceptosCredito = null, int[]? RenglonesCredito = null);
internal sealed record PaginaAsociados(FacturaAsociada[] Items, bool HayMas);

internal sealed record PaginaFacturable(ContratoFacturable[] Items, bool HayMas);
public sealed record PartidaFacturable(int Id, string Descripcion, decimal Contratada, decimal Facturada, decimal Pendiente,
    decimal Precio, int IvaId, decimal Iva, string? Variable, decimal? Referencia, int? ReciboId, decimal Anticipo, decimal Total)
{
    public decimal Importe(decimal cantidad)
    {
        var neto = decimal.Round(cantidad * Precio, 2, MidpointRounding.AwayFromZero);
        return neto + decimal.Round(neto * Iva / 100, 2, MidpointRounding.AwayFromZero);
    }
}
public sealed record TramoFacturable(int PartidaId, int? ReciboId, decimal Cantidad);
public sealed record ConsumoVisible(int PartidaId, int RenglonId, decimal Cantidad, decimal Total, decimal? Referencia);
public sealed record DocumentoContrato(int FacturaId, int Numero, DateOnly Fecha, string Tipo, ConsumoVisible[] Lineas);
public sealed record ContratoFacturable(int Id, string Nombre, DateTime Fecha, ClientePresupuesto Cliente, int[] Gestiones,
    string Estado, string Revision, decimal Total, decimal Facturado, decimal Pendiente, decimal Anticipos,
    string Actualizacion, PartidaFacturable[] Partidas, DocumentoContrato[] Comprobantes, string? ObservacionesPublicas = null)
{
    public string Gestion => Gestiones.Length == 0 ? "" : " · Gestión " + string.Join(", ", Gestiones);
}
public sealed record SeleccionContrato(ContratoFacturable Ficha, TramoFacturable[] Partidas)
{
    public IEnumerable<(PartidaFacturable Fila, decimal Cantidad)> Lineas =>
        Partidas.Select(t => (Ficha.Partidas.Single(p => p.Id == t.PartidaId && p.ReciboId == t.ReciboId), t.Cantidad));
    public decimal Anticipo => Lineas.Sum(x => Math.Min(x.Fila.Anticipo, x.Fila.Importe(x.Cantidad)));
}

internal sealed record PresupuestoParaAnticipo(int Id, string Nombre, decimal Pendiente);
internal sealed record PaginaAnticipos(PresupuestoParaAnticipo[] Items, bool HayMas);

internal sealed record ComprobanteUnificado(int Id, Guid? Operacion, int Codigo, int Punto, long Numero, DateTime Fecha,
    decimal Total, string Emisor, string Cliente, string Descripcion, string Letra, string Ambiente, string Origen, string Estado,
    string? Cae, bool PuedePrepararNota, bool PuedeEmitirNota, bool ConPresupuesto, int Forma, string? Moneda, string CuitEmisor)
{
    public string Clave => $"{Ambiente}/{Origen}/{CuitEmisor}/{Codigo}/{Punto}/{Numero}/{Id}/{Operacion}";
    public string Rotulo => EconomiaApi.NumeroComprobante(Codigo,Punto,Numero);
    public bool TienePdf => Ambiente == "Interno" || Cae is not null;
}
internal sealed record PaginaComprobantesUnificados(int Total, ComprobanteUnificado[] Items);
internal sealed record FilaArchivoUnificado(Dictionary<string,string> Datos, string[] Asociados, string? Receptor);

internal sealed record OrigenNotaHomologacion(ClientePresupuesto Cliente,int EmisorId,FacturaAsociada Comprobante);

internal sealed record CambioReferenciaContrato(int Id,string? Variable,decimal? Registrada,decimal? Vigente);
internal sealed record PreviaCotizacionContrato(string Revision,decimal Registrado,decimal Propuesto,decimal Anticipos,
    decimal PendienteRegistrado,decimal PendientePropuesto,CambioReferenciaContrato[] Referencias);
