using IurixBlazor.Services;
using IurixBlazor.Shared.Dtos;
using IurixBlazor.Shared.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using static System.Runtime.InteropServices.JavaScript.JSType;



namespace IurixBlazor.Pages
{
    public partial class CollaboraEditor
    {


        [Inject] protected CollaboraService CollaboraService { get; set; } = default!;
        [Inject] protected NavigationManager Nav { get; set; } = default!;

        [Inject] private IJSRuntime JS { get; set; } = default!;

        [Inject] IConfiguration Configuration { get; set; } = default!;

        [Parameter]
        public int Id { get; set; }

        [Parameter]
        public string? Tipo { get; set; }

        [SupplyParameterFromQuery(Name = "returnUrl")]
        public string? ReturnUrl { get; set; }

        [Inject]
        private NavigationManager Navigation { get; set; } = default!;

        private string CollaboraUrl = string.Empty;

        //protected override void OnParametersSet()
        //{
        //    var wopiSrc =
        //        $"http://host.docker.internal:8080/api/collabora/wopi/files/{Id}";

        //    var encodedWopi =
        //        Uri.EscapeDataString(wopiSrc);

        //    //Local
        //    //CollaboraUrl =
        //    //    $"http://192.168.1.254:9980/browser/dist/cool.html?WOPISrc={encodedWopi}";

        //    //Tunel Cloudflare
        //    CollaboraUrl =
        //        $"https://collabora.xurlex.com.ar/browser/dist/cool.html?WOPISrc={encodedWopi}";

        //}

        //protected override void OnParametersSet()
        //{
        //    var collaboraServer =
        //        Configuration["Collabora:ServerUrl"]
        //        ?? throw new InvalidOperationException(
        //            "Falta configurar Collabora:ServerUrl");

        //    var wopiBaseUrl =
        //        Configuration["Collabora:WopiBaseUrl"]
        //        ?? throw new InvalidOperationException(
        //            "Falta configurar Collabora:WopiBaseUrl");

        //    var wopiSrc =
        //        $"{wopiBaseUrl.TrimEnd('/')}/api/collabora/wopi/files/{Id}";

        //    var encodedWopi =
        //        Uri.EscapeDataString(wopiSrc);

        //    CollaboraUrl =
        //        $"{collaboraServer.TrimEnd('/')}/browser/dist/cool.html?WOPISrc={encodedWopi}";
        //}


        protected override void OnParametersSet()
        {
            var collaboraServer =
                Configuration["Collabora:ServerUrl"]
                ?? throw new InvalidOperationException(
                    "Falta configurar Collabora:ServerUrl");

            var wopiBaseUrl =
                Configuration["Collabora:WopiBaseUrl"]
                ?? throw new InvalidOperationException(
                    "Falta configurar Collabora:WopiBaseUrl");

            var esArchivoMovimiento =
                string.Equals(
                    Tipo,
                    "archivo-movimiento",
                    StringComparison.OrdinalIgnoreCase);

            var rutaWopi = esArchivoMovimiento
                ? $"api/collabora/wopi/archivos-movimiento/{Id}"
                : $"api/collabora/wopi/files/{Id}";

            var wopiSrc =
                $"{wopiBaseUrl.TrimEnd('/')}/{rutaWopi}";

            var encodedWopi =
                Uri.EscapeDataString(wopiSrc);

            CollaboraUrl =
                $"{collaboraServer.TrimEnd('/')}/browser/dist/cool.html?WOPISrc={encodedWopi}";
        }

        private void Volver()
        {
            if (!string.IsNullOrWhiteSpace(ReturnUrl) &&
                ReturnUrl.StartsWith("/"))
            {
                Navigation.NavigateTo(ReturnUrl);
                return;
            }

            Navigation.NavigateTo("/collabora");
        }


        private async Task GuardarComo()
        {
            var titulo = await JS.InvokeAsync<string?>(
                "prompt",
                "Nombre del nuevo escrito:"
            );

            if (string.IsNullOrWhiteSpace(titulo))
                return;

            var nuevo = await CollaboraService.GuardarComoAsync(
                Id,
                titulo
            );

            if (nuevo == null)
            {
                await JS.InvokeVoidAsync(
                    "alert",
                    "No se pudo guardar el nuevo escrito."
                );

                return;
            }

            Navigation.NavigateTo(
                $"/collabora/editor/{nuevo.Id}"
            );
        }

    }

}
