namespace GAPPLE.Shared.Model
{
    /// <summary>
    /// Lista de precios asignada a un cliente para un vendedor puntual.
    /// </summary>
    public class ListaPrecioClienteVendedor
    {
        /// <summary>0 = la lista no esta asignada a ningun cliente (solo se le muestra al administrador).</summary>
        public int IdCliente { get; set; }
        public string CodigoCliente { get; set; }
        public string RazonSocial { get; set; }
        public int IdUsuario { get; set; }
        public string ApellidoYNombre { get; set; }
        public int IdListaPrecio { get; set; }
        public string NombreLista { get; set; }
        public DateTime? VigenciaDesde { get; set; }
        /// <summary>True si la ve por la lista de Tango del cliente; false si se la agregaron a mano.</summary>
        public bool Automatica { get; set; }
    }

    /// <summary>
    /// Lo que hay guardado para un cliente en la pantalla de asignacion: las listas que le tocan solas por su lista de Tango
    /// y las excepciones cargadas a mano por vendedor.
    /// </summary>
    public class ListasPrecioClienteConfig
    {
        public List<int> IdListasAutomaticas { get; set; } = new();
        public List<ListaPrecioExcepcion> Excepciones { get; set; } = new();
    }

    /// <summary>Excluida = false: lista agregada a mano. Excluida = true: lista automatica que se le quito a ese vendedor.</summary>
    public class ListaPrecioExcepcion
    {
        public int IdUsuario { get; set; }
        public int IdListaPrecio { get; set; }
        public bool Excluida { get; set; }
    }
}
