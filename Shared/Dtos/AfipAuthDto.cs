namespace IurixBlazor.Shared.Dtos;

public sealed class AfipAuthDto
{
    public int UsuarioId { get; set; }
    public bool TieneCertHomol { get; set; }
    public bool TieneClaveHomol { get; set; }
    public bool TieneCertProd { get; set; }
    public bool TieneClaveProd { get; set; }
    public DateTime? CertValidFrom { get; set; }
    public DateTime? CertValidTo { get; set; }
    public DateTime? CertValidFrom_PROD { get; set; }
    public DateTime? CertValidTo_PROD { get; set; }
}

public sealed record AfipAuthCambioDto(int UsuarioId, string? CERT_X509 = null, string? RSA_PKEY = null,
    string? CERT_X509_PROD = null, string? RSA_PKEY_PROD = null);
