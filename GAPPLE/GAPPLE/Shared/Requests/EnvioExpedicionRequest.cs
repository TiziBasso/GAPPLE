using GAPPLE.Shared.Model;

namespace GAPPLE.Shared.Requests
{
    /// <summary>
    /// Datos de envío confirmados en Etiquetas y Expedición: se guardan al imprimir etiquetas, al pasar a la guía y al
    /// imprimir la guía.
    /// </summary>
    public class EnvioExpedicionRequest
    {
        public string CodTransporte { get; set; }
        public string DireccionEntrega { get; set; }
        /// <summary>Kg totales del pedido. Obligatorio para imprimir la guía.</summary>
        public decimal? PesoTotalKg { get; set; }
        public List<BultoExpedicion> Bultos { get; set; } = new();
        public string Usuario { get; set; }
    }
}
