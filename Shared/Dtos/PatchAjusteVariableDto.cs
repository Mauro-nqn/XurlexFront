namespace IurixBlazor.Shared.Dtos
{
    public class PatchAjusteVariableDto
    {
        public string? Revision { get; set; }
        public string? Nombre { get; set; }
        public decimal? ValorActual { get; set; }
        public bool? Activa { get; set; }
    }
}
