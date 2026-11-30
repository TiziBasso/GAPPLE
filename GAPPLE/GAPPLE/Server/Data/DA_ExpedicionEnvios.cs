using System.Data;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using Microsoft.Data.SqlClient;

namespace GAPPLE.Server.Data
{
    /// <summary>
    /// Etiquetas y Expedición: datos de envío (transporte, dirección y bultos) de cada orden y trazabilidad de impresión.
    /// </summary>
    public class DA_ExpedicionEnvios
    {
        private string ConnectionString { get; }
        public DA_ExpedicionEnvios(string connectionString) => ConnectionString = connectionString;

        /// <param name="fase">1 = Preparados, 2 = Facturados, null = las dos.</param>
        public DataTable ObtenerEnvios(int? fase, DateTime? desde, DateTime? hasta, string orden, string ordenCompra, string cliente)
        {
            DataTable dt = new();
            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_get_ExpedicionEnvios";
            if (fase != null) cmd.Parameters.AddWithValue("@pFase", fase);
            if (desde != null) cmd.Parameters.Add("@pDesde", SqlDbType.Date).Value = desde.Value.Date;
            if (hasta != null) cmd.Parameters.Add("@pHasta", SqlDbType.Date).Value = hasta.Value.Date;
            if (!string.IsNullOrWhiteSpace(orden)) cmd.Parameters.AddWithValue("@pOrden", orden.Trim());
            if (!string.IsNullOrWhiteSpace(ordenCompra)) cmd.Parameters.AddWithValue("@pOrdenCompra", ordenCompra.Trim());
            if (!string.IsNullOrWhiteSpace(cliente)) cmd.Parameters.AddWithValue("@pCliente", cliente.Trim());
            new SqlDataAdapter(cmd).Fill(dt);
            return dt;
        }

        public DataTable ObtenerBultos(string orden)
        {
            DataTable dt = new();
            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_get_ExpedicionBultos";
            cmd.Parameters.AddWithValue("@pOrden", orden);
            new SqlDataAdapter(cmd).Fill(dt);
            return dt;
        }

        /// <summary>
        /// Guarda transporte, dirección y bultos de la orden en una transacción (reemplaza los bultos anteriores).
        /// </summary>
        /// <param name="impresion">null = solo guardar, 'E' = etiquetas impresas, 'G' = guía impresa.</param>
        public void Guardar(string orden, EnvioExpedicionRequest request, char? impresion)
        {
            using SqlConnection cnn = new(ConnectionString);
            cnn.Open();
            using SqlTransaction tran = cnn.BeginTransaction();
            try
            {
                SqlCommand cab = cnn.CreateCommand();
                cab.Transaction = tran;
                cab.CommandType = CommandType.StoredProcedure;
                cab.CommandText = "prc_upd_ExpedicionEnvio";
                cab.Parameters.AddWithValue("@pOrden", orden);
                cab.Parameters.AddWithValue("@pCodTransporte", Valor(request.CodTransporte));
                cab.Parameters.AddWithValue("@pDireccionEntrega", Valor(request.DireccionEntrega?.Trim()));
                var peso = cab.Parameters.Add("@pPesoTotalKg", SqlDbType.Decimal);
                peso.Precision = 10;
                peso.Scale = 2;
                peso.Value = request.PesoTotalKg == null ? DBNull.Value : Math.Round(request.PesoTotalKg.Value, 2, MidpointRounding.AwayFromZero);
                cab.Parameters.AddWithValue("@pTotalBultos", request.Bultos.Sum(x => x.Cantidad));
                cab.Parameters.AddWithValue("@pImpresion", impresion == null ? DBNull.Value : impresion.Value.ToString());
                cab.Parameters.AddWithValue("@pUsuario", Valor(request.Usuario));
                cab.ExecuteNonQuery();

                int renglon = 1;
                foreach (var bulto in request.Bultos)
                {
                    SqlCommand det = cnn.CreateCommand();
                    det.Transaction = tran;
                    det.CommandType = CommandType.StoredProcedure;
                    det.CommandText = "prc_ins_ExpedicionBulto";
                    det.Parameters.AddWithValue("@pOrden", orden);
                    det.Parameters.AddWithValue("@pRenglon", renglon++);
                    det.Parameters.AddWithValue("@pTipoEmpaque", bulto.TipoEmpaque);
                    det.Parameters.AddWithValue("@pCantidad", bulto.Cantidad);
                    det.ExecuteNonQuery();
                }

                tran.Commit();
            }
            catch
            {
                tran.Rollback();
                throw;
            }
        }

        /// <summary>
        /// Factura de Tango de cada orden (SCRUM-165). Columnas: Orden, Comprobante, Importe, Fecha.
        /// prc_get_ExpedicionFacturasTango queda a completar: mientras tanto no devuelve filas.
        /// </summary>
        public DataTable ObtenerFacturasTango(IEnumerable<string> ordenes)
        {
            DataTable dt = new();
            string lista = string.Join(",", ordenes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct());
            if (lista.Length == 0)
                return dt;

            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_get_ExpedicionFacturasTango";
            cmd.Parameters.Add("@pOrdenes", SqlDbType.NVarChar, -1).Value = lista;
            new SqlDataAdapter(cmd).Fill(dt);
            return dt;
        }

        private static object Valor(object valor) => valor ?? DBNull.Value;
    }
}
