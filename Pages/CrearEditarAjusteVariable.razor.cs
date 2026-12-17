using IurixBlazor.Services;
using IurixBlazor.Shared.Dtos;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

public class CrearEditarAjusteVariableBase : ComponentBase
    {
    [Inject] AjusteVariableService AjusteVariableSrv { get; set; } = default!;
    [Inject] NavigationManager Nav { get; set; } = default!;

    [Parameter] public int? Id { get; set; }
    private (string Nombre, decimal Valor, bool Activa) original;
    protected AjusteVariableDto vm = new() { Clave = "", Nombre = "", ValorActual = 0, Activa = true };

    protected override async Task OnInitializedAsync()
    {
        if (Id.HasValue)
        {
            var x = await AjusteVariableSrv.ObtenerPorIdAsync(Id.Value);
            if (x != null) { vm = x; original = (x.Nombre, x.ValorActual, x.Activa); }
        }
    }

    protected async Task Guardar()
    {
        if (Id.HasValue)
        {
            if ((vm.Nombre, vm.ValorActual, vm.Activa) == original) { Cancelar(); return; }
            await AjusteVariableSrv.ActualizarAsync(Id.Value, new PatchAjusteVariableDto
            {
                Revision = vm.Revision,
                Nombre = vm.Nombre != original.Nombre ? vm.Nombre : null,
                ValorActual = vm.ValorActual != original.Valor ? vm.ValorActual : null,
                Activa = vm.Activa != original.Activa ? vm.Activa : null
            });
        }
        else
        {
            await AjusteVariableSrv.CrearAsync(new CrearAjusteVariableDto
            {
                Clave = (vm.Clave ?? "").Trim().ToUpperInvariant(),
                Nombre = vm.Nombre ?? "",
                ValorActual = vm.ValorActual,
                Activa = vm.Activa
            });
        }
        Nav.NavigateTo("/ajustes-variables");
    }
    protected void Cancelar() => Nav.NavigateTo("/ajustes-variables");
}



    

