namespace IurixBlazor.Services;

public sealed record DextraV2PreviewBatch(int CredentialId, string IdentityDigest, string CaseId,
    string CaseNumber, string Caratula, IReadOnlyList<DextraV2PreviewPage> Pages, string? Database = null);

public sealed record DextraV2PreviewPage(int TotalActuaciones, IReadOnlyList<DextraV2PreviewActuacion> Actuaciones);

public sealed record DextraV2PreviewActuacion(string Id, string? Referencia, string? Modelo,
    string? FechaCargo, string? FechaFirmaDigital, string? FechaFirma, string? NombreArchivo,
    string? NumeroActuacion = null, string? Bucket = null, string? Version = null);

public interface IDextraV2LocalDataProvider
{
    Task<DextraV2PreviewBatch> GetBatchAsync(int processId, DextraV2Account account, CancellationToken cancellationToken,
        IProgress<string>? progreso = null);
}

public sealed record DextraV2DocumentEndpoint(string Metodo, string? Esquema, string? Host, int? Puerto, string TipoRuta,
    string Resultado);

public sealed record DextraV2DocumentResult(string Estado, string Mensaje, byte[]? Pdf = null, string? Sha256 = null)
{
    public IReadOnlyList<DextraV2DocumentEndpoint> Diagnostico { get; init; } = [];
}

public interface IDextraV2LocalDocuments
{
    Task<DextraV2DocumentResult> GetPdfAsync(DextraV2PreviewBatch batch, string id, CancellationToken ct);
}
