namespace GAPPLE.Shared.Model
{
    /// <summary>
    /// Nota de pedido en PDF que los vendedores mandan a sus clientes para que completen el pedido
    /// (ej. "Inecto + Reef Lista 174"). Es la misma para todos los clientes: la cargan los administradores y la descargan
    /// los vendedores sin restricción.
    /// </summary>
    public class NotaPedido
    {
        public const long MaxBytesArchivo = 15 * 1024 * 1024;

        public int IdNotaPedido { get; set; }
        public string Nombre { get; set; }
        public string NombreArchivo { get; set; }
        public long TamanoBytes { get; set; }
        public string UsuarioActualizacion { get; set; }
        public DateTime? FechaActualizacion { get; set; }

        /// <summary>"850 KB" / "2,4 MB".</summary>
        public string Tamano => TamanoBytes < 1024 * 1024
            ? $"{Math.Max(1, (int)Math.Round(TamanoBytes / 1024.0))} KB"
            : $"{TamanoBytes / 1024.0 / 1024.0:0.0} MB".Replace('.', ',');
    }
}
