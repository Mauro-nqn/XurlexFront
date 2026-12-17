using iurixGo.API.Services;

namespace Workspace.Regression;

internal static class AfipSoapRegression
{
    public static void Verify()
    {
        const string cuit = "20123456786";
        Require(AfipConstanciaSoap.CuitValido(cuit) && !AfipConstanciaSoap.CuitValido("20123456780"));
        const string judicial = """
            <datosGenerales><idPersona>20123456786</idPersona><tipoPersona>JURIDICA</tipoPersona>
              <razonSocial>Sociedad de prueba</razonSocial>
              <dependencia><direccion>Agencia</direccion></dependencia>
              <domicilioFiscal><direccion>Calle de prueba 1</direccion><localidad>Localidad de prueba</localidad>
              <descripcionProvincia>Provincia de prueba</descripcionProvincia><codPostal>1000</codPostal></domicilioFiscal>
            </datosGenerales>
            <datosRegimenGeneral><impuesto><idImpuesto>20</idImpuesto><estadoImpuesto>BD</estadoImpuesto></impuesto>
              <impuesto><idImpuesto>30</idImpuesto><estadoImpuesto>AC</estadoImpuesto></impuesto></datosRegimenGeneral>
            """;
        var dato = AfipConstanciaSoap.Leer(Envolver(judicial), true, cuit);
        Require(dato.Cuit == cuit && dato.RazonSocial == "Sociedad de prueba" && dato.TipoPersona == "JURIDICA");
        Require(dato.Direccion == "Calle de prueba 1" && dato.Localidad == "Localidad de prueba"
            && dato.DescripcionProvincia == "Provincia de prueba" && dato.CodPostal == "1000" && dato.IdImpuesto == 30);
        var parcial = AfipConstanciaSoap.Leer(Envolver("""
            <datosGenerales><nombre>Nombre</nombre><apellido>Apellido</apellido><tipoPersona>FISICA</tipoPersona></datosGenerales>
            <datosMonotributo><impuesto><idImpuesto>20</idImpuesto><estadoImpuesto>AC</estadoImpuesto></impuesto></datosMonotributo>
            <errorRegimenGeneral><error>No disponible</error></errorRegimenGeneral>
            """), true, cuit);
        Require(parcial.Nombre == "Nombre" && parcial.Apellido == "Apellido" && parcial.InformacionFiscalParcial && parcial.IdImpuesto == 20);
        Expect("sin_datos", Envolver("<errorConstancia><error>No existe persona con ese Id</error></errorConstancia>"));
        Expect("rechazo_afip", Envolver("<errorConstancia><error>La clave ingresada no es una CUIT</error></errorConstancia>"));
        Expect("formato_afip", "<xml/>");
        Expect("formato_afip", Envolver(judicial.Replace(cuit, "00000000000")));
        Console.WriteLine("AFIP SOAP: identidad física y jurídica, domicilio fiscal, estado de impuestos, datos parciales y errores de negocio.");

        void Expect(string codigo, string xml)
        {
            try { AfipConstanciaSoap.Leer(xml, true, cuit); }
            catch (AfipConstanciaException ex) when (ex.Codigo == codigo) { return; }
            throw new InvalidOperationException($"Se esperaba el resultado {codigo}");
        }
    }

    private static string Envolver(string payload) => $"""
        <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/" xmlns:a5="http://a5.soap.ws.server.puc.sr/">
          <soap:Body><a5:getPersona_v2Response><personaReturn>{payload}</personaReturn></a5:getPersona_v2Response></soap:Body>
        </soap:Envelope>
        """;

    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidOperationException("La interpretación SOAP no coincide con el resultado esperado.");
    }
}
