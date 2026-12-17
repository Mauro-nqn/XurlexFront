using System.Net.Http.Json;
using IurixBlazor.Services.Http;


namespace IurixBlazor.Services;

public sealed record DextraV2Status(bool Enabled, bool ProgrammaticTransportAvailable, bool HttpVerificationEnabled);
public sealed record DextraV2HttpStep(string Stage, string Method, string Host, string Path, int? StatusCode,
    bool HasRedirectLocation, bool HasCfMitigated, string? ContentType, long ElapsedMs, string? Server,
    bool HasCfRay, string? CfCacheStatus, string[]? WwwAuthenticateSchemes, string? HttpVersion,
    string? HtmlTitle, string? HtmlClassification, string[]? HtmlSignals);
public sealed record DextraV2HttpResult(string Status, string Stage, IReadOnlyList<DextraV2HttpStep>? Steps);
public sealed record DextraV2Account(bool CredentialsConfigured, bool UsesSharedCredential, bool ProgrammaticTransportAvailable,
    int? CredentialId, bool CredentialReadable, string? IdentityField, string? IdentityDigest);
public sealed record DextraV2Verification(bool CredentialsConfigured, bool CredentialSelected, bool CredentialReadable,
    string InteractiveSession, bool ProgrammaticTransportAvailable, string? IdentityField, string? IdentityDigest,
    string? CredentialVersion = null);

public sealed record DextraV2PreviewRow(string Id, DateTime? Fecha, string Descripcion,
    bool Existente, bool TieneMetadatosDocumento)
{
    public bool PosibleDuplicado { get; init; }
    public string? Numero { get; init; }
    public string? NumeroEnReferencia { get; init; }
    public string? Modelo { get; init; }
    public string? Referencia { get; init; }
    public string? Detalle { get; init; }
    public string? FechaCargo { get; init; }
    public string? FechaFirmaDigital { get; init; }
    public string? FechaFirma { get; init; }
    public string? NombreArchivo { get; init; }
    public string? Bucket { get; init; }
    public string? Version { get; init; }
    public bool DocumentoLocal { get; init; }
    public string? DisponibilidadDocumento { get; init; }
    public DateTime? DocumentoComprobadoUtc { get; init; }
    public IReadOnlyList<string> ActuacionesConMismoArchivo { get; init; } = [];
    public IReadOnlyList<DextraV2MovimientoLocal> Movimientos { get; init; } = [];
}
public sealed record DextraV2MovimientoLocal(int Id, string? ActuacionId, string Titulo, DateTime Fecha,
    IReadOnlyList<string> Documentos)
{
    public IReadOnlyList<string> Sha256Documentos { get; init; } = [];
}
public sealed record DextraV2Preview(int ProcesoJudicialId, string ExpedienteUi, string Caratula,
    int Total, int Existentes, int Nuevos, IReadOnlyList<DextraV2PreviewRow> Actuaciones)
{
    public int PosiblesDuplicados { get; init; }
    public string? ExpedienteId { get; init; }
    public string? Database { get; init; }
    public string? LoteSha256 { get; init; }
    public bool ImportacionDisponible { get; init; }
    public string? MotivoImportacion { get; init; }
}

public sealed record DextraV2ImportResult(string Estado, string Mensaje, string? Sha256 = null);

public sealed class DextraV2LoginCredentials(string username, string password)
{
    public string Username { get; } = username;
    public string Password { get; } = password;
}

public interface IDextraV2InteractiveBrowser
{
    event Action<int, string?>? SessionStatusChanged;
    Task VerifyPasswordAsync(int credentialId, string username,
        Func<CancellationToken, Task<DextraV2LoginCredentials>> getCredentials, bool verifyNewCredentials, CancellationToken ct);
    Task<int?> GetPreferredCredentialAsync();
    Task<string?> GetSessionStatusAsync(int credentialId);
    Task<bool> EnsureSessionAsync(int credentialId, string identityField, string identityDigest);
}

public interface IDextraV2LocalFixture
{
    bool IsLocalFixtureAvailable { get; }
    Task<System.Text.Json.JsonElement> RunFixtureAsync(CancellationToken ct);
}

public sealed class DextraV2Client(IApiRequestSender sender)
{
    private readonly Lazy<Task<DextraV2Status?>> status = new(() => FetchStatusAsync(sender));

    public Task<DextraV2Status?> GetStatusAsync() => status.Value;

    private static async Task<DextraV2Status?> FetchStatusAsync(IApiRequestSender sender)
    {
        using var response = await sender.SendAsync(HttpMethod.Get, "api/dextra-v2/status");
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<DextraV2Status>() : null;
    }

    public async Task<DextraV2LoginCredentials> GetLoginCredentialsAsync(int credentialId, CancellationToken ct = default)
    {
        using var response = await sender.SendAsync(HttpMethod.Get, $"api/dextra-v2/credentials/{credentialId}/assisted-login", null, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            throw new DextraV2PortalException("credencial", "La contraseña judicial guardada no está disponible.");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DextraV2LoginCredentials>(cancellationToken: ct)
            ?? throw new DextraV2PortalException("credencial", "La credencial judicial guardada no está disponible.");
    }

    public async Task<DextraV2Verification?> VerifyAsync(int userId, int credentialId, CancellationToken ct = default)
    {
        using var response = await sender.SendAsync(HttpMethod.Post,
            $"api/dextra-v2/users/{userId}/credentials/{credentialId}/verify", null, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DextraV2Verification>(cancellationToken: ct);
    }

    public async Task SaveAssistedVerificationAsync(int userId, int credentialId, string credentialVersion, bool ok)
    {
        using var response = await sender.SendAsync(HttpMethod.Post,
            $"api/dextra-v2/users/{userId}/credentials/{credentialId}/assisted-verification-result",
            JsonContent.Create(new { Ok = ok, CredentialVersion = credentialVersion }));
        response.EnsureSuccessStatusCode();
    }

    public async Task<DextraV2HttpResult?> VerifyHttpAsync(int userId, int credentialId, CancellationToken ct = default)
    {
        using var response = await sender.SendAsync(HttpMethod.Post,
            $"api/dextra-v2/users/{userId}/credentials/{credentialId}/verify-http", null, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DextraV2HttpResult>(cancellationToken: ct);
    }

    public async Task<DextraV2Preview?> RequestPreviewAsync(int processId, DextraV2PreviewBatch batch,
        CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Post,
            $"api/dextra-v2/preview/proceso/{processId}", JsonContent.Create(batch), ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DextraV2Preview>(cancellationToken: ct);
    }

    public async Task<DextraV2Preview?> RequestFixturePreviewAsync(int processId,
        System.Text.Json.JsonElement payload, CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Post,
            $"api/dextra-v2/bridge-fixture/preview/{processId}", JsonContent.Create(payload), ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DextraV2Preview>(cancellationToken: ct);
    }

    public async Task<DextraV2ImportResult?> ImportAsync(int processId, DextraV2PreviewBatch batch, string id,
        bool soloDocumento, byte[]? pdf, CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Post, $"api/dextra-v2/import/proceso/{processId}",
            JsonContent.Create(new { batch, id, soloDocumento, pdf }), ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DextraV2ImportResult>(cancellationToken: ct);
    }

    public async Task<bool> ValidarPdfAsync(byte[] pdf, CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Post, "api/dextra-v2/documents/verify",
            new ByteArrayContent(pdf) { Headers = { ContentType = new("application/pdf") } }, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.UnprocessableEntity) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task GuardarComprobacionAsync(int procesoId, DextraV2PreviewBatch batch, string id,
        string estado, CancellationToken ct)
    {
        using var response = await sender.SendAsync(HttpMethod.Post, $"api/dextra-v2/documents/assessment/{procesoId}",
            JsonContent.Create(new { batch, id, estado }), ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<DextraV2Account?> GetEffectiveAccountAsync(int? credentialId = null, CancellationToken ct = default)
    {
        var route = credentialId.HasValue ? $"api/dextra-v2/account?credentialId={credentialId}" : "api/dextra-v2/account";
        using var response = await sender.SendAsync(HttpMethod.Get, route, null, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DextraV2Account>(cancellationToken: ct);
    }
}
