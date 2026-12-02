using System.Data;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using Microsoft.Data.SqlClient;

namespace GAPPLE.Server.Data
{
    /// <summary>
    /// Etiquetas y Expedición: datos de envío (transporte, dirección y bultos) de cada orden, trazabilidad de impresión y
    /// guías de remisión (una o varias órdenes por guía).
    /// </summary>
    public class DA_ExpedicionEnvios
    {
        private string ConnectionString { get; }
        public DA_ExpedicionEnvios(string connectionString) => ConnectionString = connectionString;

        /// <param name="fase">1 = Preparados, 2 = Facturados, null = las dos.</param>
        public DataTable ObtenerEnvios(int? fase, DateTime? desde, DateTime? hasta, string orden, string ordenCompra, string cliente, int? guia = null)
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
            if (guia != null) cmd.Parameters.Add("@pGuia", SqlDbType.Int).Value = guia.Value;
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
        /// <param name="impresion">null = solo guardar, 'E' = etiquetas impresas.</param>
        /// <param name="cambianAgregados">
        /// Cambiaron los pedidos de la misma caja (request.Agregados): se sacan los anteriores y se agregan los nuevos. Si no se
        /// imprimió en este guardado, las etiquetas de la caja quedan sin imprimir (ya no nombran a los pedidos que van).
        /// </param>
        public void Guardar(string orden, EnvioExpedicionRequest request, char? impresion, bool cambianAgregados = false)
        {
            using SqlConnection cnn = new(ConnectionString);
            cnn.Open();
            using SqlTransaction tran = cnn.BeginTransaction();
            try
            {
                // Primero el principal: los agregados copian de su fila transporte, dirección e impresión
                GuardarEnvio(cnn, tran, orden, request, impresion);

                if (cambianAgregados && request.Agregados != null)
                {
                    Separar(cnn, tran, orden, null, reiniciarEtiquetas: impresion == null, request.Usuario);
                    foreach (var agregado in request.Agregados)
                    {
                        SqlCommand cmd = Comando(cnn, tran, "prc_upd_ExpedicionEnvioAgregar");
                        cmd.Parameters.AddWithValue("@pOrden", agregado);
                        cmd.Parameters.AddWithValue("@pOrdenPrincipal", orden);
                        cmd.Parameters.AddWithValue("@pUsuario", Valor(request.Usuario));
                        cmd.ExecuteNonQuery();
                    }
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
        /// Saca el pedido de la caja de su principal: queda sin etiquetas (hay que rotularlo solo) y las del principal también
        /// (lo nombraban).
        /// </summary>
        public void SacarDeCaja(string ordenPrincipal, string orden, string usuario)
        {
            using SqlConnection cnn = new(ConnectionString);
            cnn.Open();
            Separar(cnn, null, ordenPrincipal, orden, reiniciarEtiquetas: true, usuario);
        }

        private static void Separar(SqlConnection cnn, SqlTransaction tran, string ordenPrincipal, string orden, bool reiniciarEtiquetas, string usuario)
        {
            SqlCommand cmd = Comando(cnn, tran, "prc_upd_ExpedicionEnvioSeparar");
            cmd.Parameters.AddWithValue("@pOrdenPrincipal", ordenPrincipal);
            cmd.Parameters.AddWithValue("@pOrden", Valor(orden));
            cmd.Parameters.AddWithValue("@pReiniciarEtiquetas", reiniciarEtiquetas);
            cmd.Parameters.AddWithValue("@pUsuario", Valor(usuario));
            cmd.ExecuteNonQuery();
        }

        #region Guías de remisión
        /// <summary>
        /// Crea la guía en una transacción: guarda los datos de envío de cada orden, toma el siguiente número y le agrega las
        /// órdenes con la factura con la que salen. Si una orden ya está en otra guía vigente, el SP lanza un error (50000) y
        /// no se guarda nada. Los datos de los pedidos agregados a la caja de otro no se guardan: los toman del principal.
        /// </summary>
        /// <returns>Id y número de la guía.</returns>
        public (int IdGuia, int Numero) CrearGuia(IList<(GuiaOrdenRequest Datos, FacturaTango Factura, bool EsAgregado)> ordenes, string usuario)
        {
            using SqlConnection cnn = new(ConnectionString);
            cnn.Open();
            using SqlTransaction tran = cnn.BeginTransaction();
            try
            {
                foreach (var (datos, _, esAgregado) in ordenes)
                    if (!esAgregado)
                        GuardarEnvio(cnn, tran, datos.Orden, datos, null);

                SqlCommand cab = Comando(cnn, tran, "prc_ins_ExpedicionGuia");
                cab.Parameters.AddWithValue("@pUsuario", Valor(usuario));
                int idGuia, numero;
                using (var reader = cab.ExecuteReader())
                {
                    reader.Read();
                    idGuia = Convert.ToInt32(reader["IdGuia"]);
                    numero = Convert.ToInt32(reader["Numero"]);
                }

                int renglon = 1;
                foreach (var (datos, factura, _) in ordenes)
                {
                    SqlCommand det = Comando(cnn, tran, "prc_ins_ExpedicionGuiaOrden");
                    det.Parameters.AddWithValue("@pIdGuia", idGuia);
                    det.Parameters.AddWithValue("@pOrden", datos.Orden);
                    det.Parameters.AddWithValue("@pRenglon", renglon++);
                    det.Parameters.AddWithValue("@pComprobante", Valor(factura?.Comprobante));
                    var importe = det.Parameters.Add("@pImporte", SqlDbType.Decimal);
                    importe.Precision = 18;
                    importe.Scale = 2;
                    importe.Value = factura?.Importe == null ? DBNull.Value : factura.Importe.Value;
                    det.ExecuteNonQuery();
                }

                tran.Commit();
                return (idGuia, numero);
            }
            catch
            {
                tran.Rollback();
                throw;
            }
        }

        /// <summary>Dos tablas: [0] la guía (0 filas si no existe), [1] sus órdenes con la factura con la que salieron.</summary>
        public DataSet ObtenerGuia(int idGuia)
        {
            DataSet ds = new();
            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_get_ExpedicionGuia";
            cmd.Parameters.AddWithValue("@pIdGuia", idGuia);
            new SqlDataAdapter(cmd).Fill(ds);
            return ds;
        }

        public void RegistrarImpresionGuia(int idGuia, string usuario) => Ejecutar("prc_upd_ExpedicionGuiaImpresion", idGuia, usuario);

        public void AnularGuia(int idGuia, string usuario) => Ejecutar("prc_upd_ExpedicionGuiaAnular", idGuia, usuario);

        private void Ejecutar(string sp, int idGuia, string usuario)
        {
            using SqlConnection cnn = new(ConnectionString);
            cnn.Open();
            SqlCommand cmd = Comando(cnn, null, sp);
            cmd.Parameters.AddWithValue("@pIdGuia", idGuia);
            cmd.Parameters.AddWithValue("@pUsuario", Valor(usuario));
            cmd.ExecuteNonQuery();
        }
        #endregion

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

        /// <summary>Transporte, dirección, peso y bultos de la orden, dentro de la transacción recibida.</summary>
        private static void GuardarEnvio(SqlConnection cnn, SqlTransaction tran, string orden, EnvioExpedicionRequest request, char? impresion)
        {
            SqlCommand cab = Comando(cnn, tran, "prc_upd_ExpedicionEnvio");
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
                SqlCommand det = Comando(cnn, tran, "prc_ins_ExpedicionBulto");
                det.Parameters.AddWithValue("@pOrden", orden);
                det.Parameters.AddWithValue("@pRenglon", renglon++);
                det.Parameters.AddWithValue("@pTipoEmpaque", bulto.TipoEmpaque);
                det.Parameters.AddWithValue("@pCantidad", bulto.Cantidad);
                det.ExecuteNonQuery();
            }
        }

        private static SqlCommand Comando(SqlConnection cnn, SqlTransaction tran, string sp)
        {
            SqlCommand cmd = cnn.CreateCommand();
            cmd.Transaction = tran;
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = sp;
            return cmd;
        }

        private static object Valor(object valor) => valor ?? DBNull.Value;
    }
}
