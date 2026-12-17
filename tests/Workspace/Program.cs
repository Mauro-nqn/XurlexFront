using Workspace.Regression;
using Microsoft.AspNetCore.DataProtection;
using Xurlex.HybridUI.Workspace;
using Xurlex.HybridUI;
using IurixBlazor.Services;
using IurixBlazor.Services.Http;
using IurixBlazor.Services.Windowing;
using Microsoft.AspNetCore.Components.Authorization;

AfipSoapRegression.Verify();
await DialogosRegresion.VerificarAsync();
AccesoAgendaRegresion.Verificar();
if (args.Contains("--solo-dialogos")) return;
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddScoped<WorkspaceWindowService>();
if (builder.Configuration.GetValue<bool>("FacturadorFixture"))
{
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    builder.Services.AddScoped<AuthenticationStateProvider, FacturadorTestAuth>();
    builder.Services.AddScoped<IApiRequestSender, FacturadorTestData>();
}
else
{
    builder.Services.AddScoped<AuthenticationStateProvider, FichaTestAuth>();
    builder.Services.AddScoped<IApiRequestSender, FichaTestData>();
}
builder.Services.AddScoped<IInterfazXurlex, FichaTestHost>();
builder.Services.AddScoped<PersonaService>();
builder.Services.AddScoped<CondicionIvaService>();
builder.Services.AddScoped<PersonaEventService>();
builder.Services.AddScoped<WindowService>();
builder.Services.AddScoped<GestionesWorkspace>();
builder.Services.AddScoped<GestionCatalogos>();
builder.Services.AddScoped<DextraService>();
builder.Services.AddScoped<MovimientoContextoV2Service>();
builder.Services.AddScoped<ParteProcesoService>();
builder.Services.AddScoped<CaracterIntervencionService>();
builder.Services.AddSingleton(new GestionesExtensiones(null, typeof(IurixBlazor.Components.Movimientos.MovimientoEditorHybrid)));
builder.Services.AddScoped<GestionService>();
builder.Services.AddScoped<DomicilioService>();
builder.Services.AddScoped<GrupoGestionService>();
builder.Services.AddScoped<TipoProcesoService>();
builder.Services.AddScoped<SecretariaService>();
builder.Services.AddScoped<JuzgadoService>();
builder.Services.AddScoped<JurisdiccionService>();
builder.Services.AddScoped<CircunscripcionService>();
builder.Services.AddScoped<TipoEstadoProcesoService>();
var app = builder.Build();
app.UseStaticFiles();
app.UseAntiforgery();
app.MapRazorComponents<TestApp>().AddInteractiveServerRenderMode();
app.Run();
