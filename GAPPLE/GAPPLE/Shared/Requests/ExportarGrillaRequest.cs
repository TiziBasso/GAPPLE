namespace GAPPLE.Shared.Requests
{
    /// <summary>
    /// Datos de una grilla tal como el usuario la ve (filas filtradas y columnas visibles),
    /// para que el servidor arme un .xlsx con celdas tipadas.
    /// </summary>
    public class ExportarGrillaRequest
    {
        public string NombreHoja { get; set; } = "Hoja1";

        public List<ExportarGrillaColumna> Columnas { get; set; } = new();

        /// <summary>
        /// Una lista de valores por fila, en el mismo orden que <see cref="Columnas"/>.
        /// Números y fechas van en formato invariante (ver <see cref="ExportarGrillaColumna.Tipo"/>); null = celda vacía.
        /// </summary>
        public List<List<string>> Filas { get; set; } = new();
    }

    public class ExportarGrillaColumna
    {
        public string Titulo { get; set; } = string.Empty;

        public TipoColumnaExcel Tipo { get; set; } = TipoColumnaExcel.Texto;
    }

    public enum TipoColumnaExcel
    {
        /// <summary>Texto libre.</summary>
        Texto,
        /// <summary>Entero, valor con InvariantCulture.</summary>
        Entero,
        /// <summary>Importe con 2 decimales, valor con InvariantCulture.</summary>
        Importe,
        /// <summary>Fecha, valor en formato ISO "yyyy-MM-ddTHH:mm:ss".</summary>
        Fecha
    }
}
