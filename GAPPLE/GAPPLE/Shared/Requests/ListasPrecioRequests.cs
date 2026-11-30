namespace GAPPLE.Shared.Requests
{
    /// <summary>
    /// Excel de lista de precios subido. Con IdListaPrecio reemplaza los precios de esa lista; sin el, crea una nueva.
    /// </summary>
    public class ListaPrecioArchivoRequest
    {
        public int? IdListaPrecio { get; set; }
        public string Nombre { get; set; }
        public DateTime? VigenciaDesde { get; set; }
        public string NombreArchivo { get; set; }
        public byte[] Archivo { get; set; }
        /// <summary>Lista de Tango a vincular (ListasDePrecios.CodLista). Null: sin vinculo.</summary>
        public int? CodListaTango { get; set; }
        public string Usuario { get; set; }
    }

    /// <summary>Cambia solo el vinculo de una lista importada con una lista de Tango. Null lo quita.</summary>
    public class ListaPrecioTangoRequest
    {
        public int? CodListaTango { get; set; }
        public string Usuario { get; set; }
    }

    /// <summary>
    /// PDF de nota de pedido subido. Con IdNotaPedido reemplaza el archivo y el nombre de esa nota; sin el, crea una nueva.
    /// </summary>
    public class NotaPedidoArchivoRequest
    {
        public int? IdNotaPedido { get; set; }
        public string Nombre { get; set; }
        public string NombreArchivo { get; set; }
        public byte[] Archivo { get; set; }
        public string Usuario { get; set; }
    }
}
