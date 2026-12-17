using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace IurixBlazor.Services;

public sealed class DextraV2PortalException(string code, string detail) : InvalidOperationException(detail)
{
    public string Code { get; } = code;
}

public sealed record DextraV2Error(string Codigo, string Mensaje, string Diagnostico)
{
    public bool Indisponible => Codigo is "timeout" or "red" or "servicio";
    public const string MensajeIndisponible = "En este momento el servicio Dextra no responde. No se pudo completar la sincronización del expediente. Podés volver a intentarlo más tarde y continuar trabajando normalmente en Xurlex.";

    public static bool EsEsperado(Exception error) => error is TimeoutException or OperationCanceledException
        or HttpRequestException or JsonException or FormatException or InvalidOperationException or COMException
        or IOException or KeyNotFoundException;

    public static DextraV2Error Clasificar(Exception error, CancellationToken ct)
    {
        var codigo = error switch
        {
            OperationCanceledException when ct.IsCancellationRequested => "cancelada",
            TimeoutException or OperationCanceledException => "timeout",
            DextraV2PortalException portal => portal.Code,
            HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "xurlex",
            HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "permiso",
            HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => "limite",
            HttpRequestException http when (int?)http.StatusCode >= 500 => "servicio",
            HttpRequestException { StatusCode: null } or IOException => "red",
            COMException or ObjectDisposedException => "ventana",
            _ => "respuesta"
        };
        var mensaje = codigo switch
        {
            "credenciales" or "credencial" or "identidad" => error.Message,
            "cancelada" => "Sincronización cancelada.",
            "sesion" => "La sesión judicial venció o no está verificada. Volvé a abrir Dextra para autenticarte.",
            "xurlex" => "Tu sesión de Xurlex no está vigente.",
            "permiso" => "No tenés permiso para realizar esta consulta.",
            "limite" => "Dextra limitó las consultas. Esperá antes de volver a intentarlo.",
            "ventana" => "Se cerró o se perdió la ventana judicial. Podés reintentar la consulta.",
            "timeout" or "red" or "servicio" => MensajeIndisponible,
            _ => "No se pudo completar la consulta de Dextra. La respuesta fue inesperada o incompleta."
        };
        var diagnostico = error switch
        {
            DextraV2PortalException portal => portal.Message,
            HttpRequestException { StatusCode: { } status } => $"HTTP {(int)status}",
            _ => error.GetType().Name
        };
        return new(codigo, mensaje, diagnostico);
    }
}
