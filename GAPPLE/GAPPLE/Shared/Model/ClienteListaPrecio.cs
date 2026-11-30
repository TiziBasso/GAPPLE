namespace GAPPLE.Shared.Model
{
    /// <summary>
    /// Un cliente de la cartera del vendedor en "Mis listas": su lista de Tango y la lista de precios cargada desde Excel que
    /// esta vinculada a esa lista de Tango. Un cliente tiene una sola lista de precios.
    /// </summary>
    public class ClienteListaPrecio
    {
        public int IdCliente { get; set; }
        public string CodigoCliente { get; set; }
        public string RazonSocial { get; set; }

        /// <summary>Lista de precios del cliente en Tango (Clientes.IdListaDePrecio).</summary>
        public string CodListaTango { get; set; }
        public string DescripcionListaTango { get; set; }

        /// <summary>Lista cargada desde Excel vinculada a la lista de Tango del cliente (null si todavia no se cargo).</summary>
        public int? IdListaPrecio { get; set; }
        public string NombreLista { get; set; }
        public DateTime? VigenciaDesde { get; set; }

        public bool TieneLista => IdListaPrecio != null;
    }
}
