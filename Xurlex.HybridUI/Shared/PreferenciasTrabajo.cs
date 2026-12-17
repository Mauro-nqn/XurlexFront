namespace IurixBlazor.Shared;

internal sealed record PreferenciasTrabajo(string Menu = "automatico", bool AccesosRapidos = true,
    string Inicio = "/main", bool ListadosRestaurados = false);
