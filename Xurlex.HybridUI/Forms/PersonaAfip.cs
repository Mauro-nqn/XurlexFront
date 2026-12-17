using IurixBlazor.Shared.Dtos;
using IurixBlazor.Shared.Enums;
using Microsoft.AspNetCore.Components.Forms;

namespace IurixBlazor.Forms;

internal static class PersonaAfip
{
    public static (string Mensaje, bool SinDatos) Aplicar(
        PersonaFormModel form, DatosAfipDto datos, IEnumerable<CondicionIvaDto> catalogo, EditContext contexto)
    {
        var campos = new List<string>();
        var tipo = datos.TipoPersona?.Trim().ToUpperInvariant() switch
        {
            "FISICA" => TipoPersona.Fisica,
            "JURIDICA" => TipoPersona.Juridica,
            _ => (TipoPersona?)null
        };
        if (tipo.HasValue && form.Tipo != tipo.Value)
        {
            form.Tipo = tipo.Value;
            contexto.NotifyFieldChanged(new FieldIdentifier(form, nameof(form.Tipo)));
        }

        var nombre = tipo != TipoPersona.Juridica && Informar(datos.Nombre, form.Nombre, value => form.Nombre = value, nameof(form.Nombre), "nombre");
        var apellido = tipo != TipoPersona.Juridica && Informar(datos.Apellido, form.Apellido, value => form.Apellido = value, nameof(form.Apellido), "apellido");
        var razonSocial = tipo != TipoPersona.Fisica && Informar(datos.RazonSocial, form.RazonSocial, value => form.RazonSocial = value, nameof(form.RazonSocial), "razón social");
        bool direccion = Informar(datos.Direccion, form.Domicilio, value => form.Domicilio = value, nameof(form.Domicilio), "domicilio fiscal");
        bool ciudad = Informar(datos.Localidad, form.Ciudad, value => form.Ciudad = value, nameof(form.Ciudad), "localidad");
        bool provincia = Informar(datos.DescripcionProvincia, form.Provincia, value => form.Provincia = value, nameof(form.Provincia), "provincia");
        bool postal = Informar(datos.CodPostal, form.CodigoPostal, value => form.CodigoPostal = value, nameof(form.CodigoPostal), "código postal");

        int? codigoIva = datos.IdImpuesto switch { 30 => 1, 20 => 6, 32 => 4, 34 => 15, _ => null };
        var condicion = codigoIva.HasValue ? catalogo.FirstOrDefault(c => c.CodigoAfip == codigoIva) : null;
        if (condicion is not null)
        {
            campos.Add("condición IVA");
            if (form.CondicionIVAId != condicion.Id)
            {
                form.CondicionIVAId = condicion.Id;
                contexto.NotifyFieldChanged(new FieldIdentifier(form, nameof(form.CondicionIVAId)));
            }
        }

        if (campos.Count == 0 && tipo is null)
            return ("AFIP no devolvió datos que puedan incorporarse al formulario.", true);
        if (tipo.HasValue)
            campos.Insert(0, "tipo de persona");

        bool identidad = tipo == TipoPersona.Juridica ? razonSocial : tipo == TipoPersona.Fisica && nombre && apellido;
        bool parcial = datos.InformacionFiscalParcial || !identidad || !direccion || !ciudad || !provincia || !postal || condicion is null;
        var encabezado = parcial ? "AFIP devolvió información parcial" : "Datos verificados con AFIP";
        return ($"{encabezado}: {string.Join(", ", campos)}.", false);

        bool Informar(string? valor, string? actual, Action<string> asignar, string propiedad, string etiqueta)
        {
            if (string.IsNullOrWhiteSpace(valor))
                return false;

            campos.Add(etiqueta);
            if (!string.Equals(actual, valor, StringComparison.Ordinal))
            {
                asignar(valor);
                contexto.NotifyFieldChanged(new FieldIdentifier(form, propiedad));
            }
            return true;
        }
    }
}
