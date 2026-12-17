using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using IurixBlazor.Services.Http;
using Microsoft.AspNetCore.Components.Authorization;
using Xurlex.HybridUI.Presupuestos;

namespace Workspace.Regression;

internal sealed class FacturadorTestAuth : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(
        new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
            new[] { "AjustesVariables.Ver", "AjustesVariables.Administrar", "AjustesVariables.Publicar", "Presupuestos.Ver", "Recibos.Ver", "Recibos.Crear", "Recibos.Confirmar", "CuentasCorrientes.Editar", "Personas.Ver", "Personas.Crear", "Facturas.Ver", "Facturas.Crear", "CuentasCorrientes.Ver", "Roles.Editar" }
                .Select(p => new Claim("Permiso", p)), "Fixture"))));
}

internal sealed class FacturadorTestData : IApiRequestSender
{
    private static readonly ClientePresupuesto[] Receptores =
    [
        new(1, null, null, "Estudio del Sur SRL", "30-00000001-1", null, "Av. de los Lagos 157", "Neuquén", "Neuquén", "Responsable inscripto"),
        new(2, "Lucía", "Álvarez", null, null, "30000002", "Calle del Parque 48", "Cipolletti", "Río Negro", "Consumidor final")
    ];

    private bool emitido;
    private decimal valor = 101005m;
    private object Variable(int id) => new { Id = id, Clave = id == 1 ? "IUS" : "UMA", Nombre = "Prueba", ValorActual = valor,
        Activa = true, Vigencia = DateTimeOffset.UtcNow, Revision = "vigente", ContratosPendientes = 0, PuedeEliminar = false };
    private object Presupuesto() => new
    {
        Id = 31, Nombre = "Honorarios", Cliente = Receptores[0], Gestiones = new[] { 6 },
        Fecha = new DateTime(2026,12,1), Estado = emitido ? "Facturado parcial" : "Aprobado",
        Revision = emitido ? "segunda" : "inicial", Total = 1140000m, Facturado = emitido ? 420000m : 0m,
        Pendiente = emitido ? 720000m : 1140000m, Anticipos = 300000m, Actualizacion = "Vigente", ObservacionesPublicas = "Detalle público del encargo",
        Partidas = new[] {
            new { Id = 10, Descripcion = "Honorarios a valor cancelado", Contratada = 10m, Facturada = 0m, Pendiente = 3m, Precio = 100000m, IvaId = 3,
                Iva = 0m, Variable = "IUS", Referencia = 100000m, ReciboId = (int?)51, Anticipo = 300000m, Total = 300000m },
            new { Id = 10, Descripcion = "Honorarios a valor vigente", Contratada = 10m, Facturada = emitido ? 4m : 0m, Pendiente = emitido ? 6m : 7m, Precio = 120000m,
                IvaId = 3, Iva = 0m, Variable = "IUS", Referencia = 120000m, ReciboId = (int?)null, Anticipo = 0m, Total = emitido ? 720000m : 840000m }
        }.Skip(emitido ? 1 : 0).ToArray(),
        Comprobantes = Array.Empty<object>()
    };

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string relativeUri, HttpContent? content = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (method == HttpMethod.Post && relativeUri == "api/facturacion-v2/internos" && content is JsonContent body)
        {
            var documento = System.Text.Json.JsonSerializer.SerializeToElement(body.Value).GetProperty("Documento");
            var origen = documento.GetProperty("Origen");
            if (origen.GetProperty("PresupuestoId").GetInt32() != 31 || origen.GetProperty("Partidas")[1].GetProperty("Cantidad").GetDecimal() != 1 || emitido)
                throw new InvalidOperationException("Selección inesperada en la prueba de facturación.");
            emitido = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(new { Id = 731 }) });
        }
        if (method == HttpMethod.Patch && relativeUri == "api/AjustesVariables/1" && content is JsonContent cambios)
        {
            valor = System.Text.Json.JsonSerializer.SerializeToElement(cambios.Value).GetProperty("ValorActual").GetDecimal();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        }
        if (method != HttpMethod.Get)
            throw new InvalidOperationException("La prueba del facturador sólo admite consultas en memoria.");

        var url = new Uri("http://fixture.invalid/" + relativeUri);
        var q = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url.Query);
        var texto = q.GetValueOrDefault("q").ToString();
        var receptores = string.IsNullOrWhiteSpace(texto)
            ? Receptores : Receptores.Where(p =>
                $"{p.Nombre} {p.Apellido} {p.RazonSocial} {p.Cuit} {p.Dni}".Contains(texto, StringComparison.OrdinalIgnoreCase)).ToArray();
        var c = q.GetValueOrDefault("emisorId") == "2";
        var ajuste = q.GetValueOrDefault("operacion").ToString() switch { "Nota de crédito" => 2, "Nota de débito" => 1, _ => 0 };
        var b = q.GetValueOrDefault("personaId") == "2";
        object modelo = url.AbsolutePath switch
        {
            "/api/recibos-v2/clientes/1/comprobantes" => new[] {
                new { Id = 11, FacturaId = 12, Fecha = DateTime.UtcNow.AddDays(-5), Detalle = "Servicio", Comprobante = "FC 0000-00000012", Importe = 100m, Saldo = 100m },
                new { Id = 12, FacturaId = 13, Fecha = DateTime.UtcNow, Detalle = "Servicio", Comprobante = "FC 0000-00000013", Importe = 40m, Saldo = 40m }
            },
            "/api/facturacion-v2/verificacion/opciones" => new { Emisores = Array.Empty<object>(), Puntos = Array.Empty<object>(), Tipos = Array.Empty<object>() },
            "/api/facturacion-v2/comprobantes" => new { Total = 2, Items = new object[] {
                new { Id = 12, Codigo = 1, Punto = 0, Numero = 12L, Fecha = DateTime.UtcNow, Total = 100m, Emisor = "Martina Robles",
                    Cliente = "Estudio del Sur SRL", Descripcion = "Factura", Letra = "A", Ambiente = "Interno", Origen = "Propio",
                    Estado = "Registrado", CuitEmisor = "27000000011", PuedePrepararNota = true },
                new { Id = 0, Operacion = Guid.Parse("11111111-1111-1111-1111-111111111111"), Codigo = 1, Punto = 1, Numero = 12L,
                    Fecha = DateTime.UtcNow, Total = 121m, Emisor = "Martina Robles", Cliente = "Estudio del Sur SRL", Descripcion = "Factura",
                    Letra = "A", Ambiente = "Homologacion", Origen = "Intento", Estado = "Autorizado", CuitEmisor = "27000000011",
                    Cae = "111111", PuedePrepararNota = true }
            }},
            "/api/facturacion-v2/homologacion/11111111-1111-1111-1111-111111111111/origen-nota" => new
            { Cliente = Receptores[0], EmisorId = 1, Comprobante = new { HomologacionId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Punto = 1, Numero = 12, Fecha = "2026-12-16", Tipo = "Factura A", Total = 121m,
                Conceptos = new[] { new { Descripcion = "Prueba homologada", Cantidad = 1m, Precio = 100m, IvaId = 1 } } } },
            "/api/AjustesVariables/catalogo" => new { Items = new[] { Variable(1), Variable(2) }, Total = 2 },
            "/api/AjustesVariables/1" => Variable(1),
            "/api/AjustesVariables/1/historial" => Array.Empty<object>(),
            "/api/presupuestos-v2/clientes/1/anticipos" => new { Items = new[] { new { Id = 31, Nombre = "Due diligence", Pendiente = 71000 } }, HayMas = false },
            "/api/presupuestos-v2/31/saldo-comercial" => new { Datos = new { Nombre = "Due diligence", TotalOriginal = 121000, TotalActualizado = 121000, Cobrado = 50000, Pendiente = 71000, Variable = "IUS", Conceptos = Array.Empty<object>() } },
            "/api/facturacion-v2/presupuestos" => new { Items = new[] { Presupuesto() }, HayMas = false },
            "/api/facturacion-v2/presupuestos/31" => Presupuesto(),
            "/api/facturacion-v2/opciones" => new
            {
                Desarrollo = true,
                FechaLocal = "2026-12-16",
                Emisores = new[] { new { Id = 1, Nombre = "Martina Robles", Cuit = "27-00000001-1", Condicion = "Responsable inscripto", Homologacion = true, Produccion = false }, new { Id = 2, Nombre = "Marcos Prueba", Cuit = "20-00000002-2", Condicion = "Monotributo", Homologacion = true, Produccion = false } },
                Puntos = new[] { new { Id = 1, Numero = 0, Nombre = "Interno" } },
                Tipos = new[] { new { Id = 1, Nombre = "Factura A", CodigoAfip = 1 }, new { Id = 2, Nombre = "Factura B", CodigoAfip = 6 } },
                Alicuotas = new[] { new { Id = 1, Porcentaje = 21m }, new { Id = 2, Porcentaje = 10.5m }, new { Id = 3, Porcentaje = 0m } }
            },
            "/api/facturacion-v2/emisores/1/puntos-homologacion" or "/api/facturacion-v2/emisores/2/puntos-homologacion" => new { Verificados = Array.Empty<object>() },
            "/api/facturacion-v2/emisores/1/habilitacion-homologacion" or "/api/facturacion-v2/emisores/2/habilitacion-homologacion" => new { Habilitada = true, Manuales = new[] { 1 }, Oficiales = Array.Empty<int>() },
            "/api/facturacion-v2/internos/clasificacion" => new { TipoId = (c ? 11 : b ? 6 : 1) + ajuste, Codigo = (c ? 11 : b ? 6 : 1) + ajuste, Letra = c ? "C" : b ? "B" : "A", DiscriminaIva = !c, IvaPredeterminadoId = c ? 3 : 1 },
            "/api/facturacion-v2/homologacion/serie" => new { UltimoNumero = 15, UltimaFecha = "2026-12-15", ProximoNumero = 16 },
            "/api/facturacion-v2/clientes" => q.ContainsKey("pagina") ? new { Items = receptores, Total = receptores.Length } : receptores,
            "/api/recibos-v2/opciones" => new { Medios = new[] { new { Id = 1, Nombre = "Efectivo" } } },
            "/api/recibos-v2" => new { Items = b ? Array.Empty<object>() : new object[] { new { Id = 12, Fecha = DateTime.UtcNow, Total = 80m, Imputado = 10m, Reservado = 0m, EsV2 = true } }, Total = b ? 0 : 1 },
            "/api/facturacion-v2/asociados" => new { Items = new[] { new { InternoId = 4, Punto = 0, Numero = 23, Fecha = "2026-12-14", Tipo = "Factura A", Total = 121m,
                Conceptos = new[] { new { Descripcion = "Servicio original", Cantidad = 1m, Precio = 100m, IvaId = 1 } } } }, HayMas = false },
            _ => throw new InvalidOperationException("Consulta no incluida en la prueba.")
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(modelo) });
    }
}
