namespace GAPPLE.Shared.Model
{
    /// <summary>
    /// Una orden en la pantalla "Etiquetas y Expedición" (/expedicion/etiquetas): el pedido F y el X juntos, con lo que se
    /// cargó para rotularla (transporte, dirección y bultos) y quién imprimió las etiquetas y la guía.
    /// </summary>
    public class EnvioExpedicion
    {
        public const int FasePreparados = 1;
        public const int FaseFacturados = 2;

        /// <summary>Número de orden (los 8 dígitos de CodigoOrden, compartidos por el pedido F y el X).</summary>
        public string Orden { get; set; }
        public string IdPedidos { get; set; }
        /// <summary>1 = Preparado (pendiente de pasar a Tango), 2 = Facturado (en Tango).</summary>
        public int Fase { get; set; }
        public DateTime? Fecha { get; set; }
        public string OrdenCompra { get; set; }
        public string CodCliente { get; set; }
        public string RazonSocial { get; set; }
        public string CodTransporte { get; set; }
        public string Transporte { get; set; }
        public string DireccionEntrega { get; set; }
        /// <summary>Kg totales del pedido. Se cargan en la guía y se imprimen en ella (los piden para circular).</summary>
        public decimal? PesoTotalKg { get; set; }
        /// <summary>Total de bultos guardados.</summary>
        public int Bultos { get; set; }
        /// <summary>Ya se guardaron datos de envío para la orden (desde etiquetas o guía).</summary>
        public bool DatosGuardados { get; set; }

        public string EtiquetasUsuario { get; set; }
        public DateTime? EtiquetasFecha { get; set; }
        /// <summary>Bultos (etiquetas) de la última impresión.</summary>
        public int? EtiquetasBultos { get; set; }
        public string GuiaUsuario { get; set; }
        public DateTime? GuiaFecha { get; set; }
        /// <summary>Total de bultos de la última guía impresa.</summary>
        public int? GuiaBultos { get; set; }

        /// <summary>Factura de Tango (solo pedidos facturados; null si todavía no se encontró).</summary>
        public FacturaTango Factura { get; set; }

        /// <summary>Tipos de empaque y cantidades (se completa al abrir la orden, no en la grilla).</summary>
        public List<BultoExpedicion> DetalleBultos { get; set; } = new();

        public bool EsFacturado => Fase == FaseFacturados;
        public bool EtiquetasImpresas => EtiquetasFecha != null;
        public bool GuiaImpresa => GuiaFecha != null;

        /// <summary>Copia para editar en un modal sin tocar la fila de la grilla.</summary>
        public EnvioExpedicion Clonar()
        {
            var copia = (EnvioExpedicion)MemberwiseClone();
            copia.DetalleBultos = DetalleBultos.Select(b => new BultoExpedicion { TipoEmpaque = b.TipoEmpaque, Cantidad = b.Cantidad }).ToList();
            return copia;
        }
    }

    /// <summary>Un tipo de empaque de la orden con su cantidad. Cada unidad es un bulto y lleva su propia etiqueta.</summary>
    public class BultoExpedicion
    {
        public static readonly string[] TiposEmpaque = { "Caja", "Termo contraíble", "Pallet", "Bolsa", "Bulto cerrado", "Otros" };
        public const int MaxBultos = 999;
        /// <summary>Tope del peso total del pedido (la columna es DECIMAL(10,2)).</summary>
        public const decimal MaxPesoKg = 99999999.99m;

        public string TipoEmpaque { get; set; }
        public int Cantidad { get; set; }

        /// <summary>
        /// Una etiqueta por bulto, numeradas en forma correlativa: 2 Cajas y 1 Pallet = 1/3 Caja, 2/3 Caja, 3/3 Pallet.
        /// </summary>
        public static List<(int Numero, int Total, string TipoEmpaque)> Etiquetas(IEnumerable<BultoExpedicion> bultos)
        {
            var validos = (bultos ?? Enumerable.Empty<BultoExpedicion>()).Where(b => b.Cantidad > 0).ToList();
            int total = validos.Sum(b => b.Cantidad);
            var etiquetas = new List<(int, int, string)>(total);
            foreach (var bulto in validos)
                for (int i = 0; i < bulto.Cantidad; i++)
                    etiquetas.Add((etiquetas.Count + 1, total, bulto.TipoEmpaque));
            return etiquetas;
        }
    }

    /// <summary>Comprobante de factura de Tango asociado a una orden.</summary>
    public class FacturaTango
    {
        public string Orden { get; set; }
        /// <summary>Ej. "FC-A 0004-00615267".</summary>
        public string Comprobante { get; set; }
        public decimal? Importe { get; set; }
        public DateTime? Fecha { get; set; }
    }

    /// <summary>Datos del remitente que se imprimen en etiquetas y guías (sección "DatosEmpresa" del appsettings del server).</summary>
    public class DatosEmpresa
    {
        public string Nombre { get; set; } = "ITALCOSMETICA";
        public string RazonSocial { get; set; } = "ITALCOSMETICA S.A.";
        public string Domicilio { get; set; } = "Caracas 1654, C.A.B.A CP1416";
        public string CUIT { get; set; } = "30-59820127-3";
        /// <summary>N° de Ingresos Brutos (Convenio Multilateral).</summary>
        public string IngresosBrutos { get; set; } = "30-59820127-3";
        public string InicioActividades { get; set; } = "21-12-83";
    }
}
