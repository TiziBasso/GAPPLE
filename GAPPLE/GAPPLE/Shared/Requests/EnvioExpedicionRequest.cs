using GAPPLE.Shared.Model;

namespace GAPPLE.Shared.Requests
{
    /// <summary>
    /// Datos de envío confirmados en Etiquetas y Expedición: se guardan al imprimir etiquetas, al pasar a la guía y al
    /// generar la guía de remisión.
    /// </summary>
    public class EnvioExpedicionRequest
    {
        public string CodTransporte { get; set; }
        public string DireccionEntrega { get; set; }
        /// <summary>Kg totales del pedido. Obligatorio para la guía.</summary>
        public decimal? PesoTotalKg { get; set; }
        public List<BultoExpedicion> Bultos { get; set; } = new();
        /// <summary>
        /// Pedidos del mismo cliente que viajan en los bultos de este (se cargan en las etiquetas). null = no se cambian.
        /// </summary>
        public List<string> Agregados { get; set; }
        public string Usuario { get; set; }
    }

    /// <summary>Una orden de la guía con sus datos de envío (se guardan junto con la guía).</summary>
    public class GuiaOrdenRequest : EnvioExpedicionRequest
    {
        public string Orden { get; set; }
    }

    /// <summary>Alta de una guía de remisión con una o varias órdenes facturadas.</summary>
    public class GuiaExpedicionRequest
    {
        public List<GuiaOrdenRequest> Ordenes { get; set; } = new();
        public string Usuario { get; set; }
    }
}
