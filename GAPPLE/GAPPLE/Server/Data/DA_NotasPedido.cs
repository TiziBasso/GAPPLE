using System.Data;
using GAPPLE.Shared.Requests;
using Microsoft.Data.SqlClient;

namespace GAPPLE.Server.Data
{
    /// <summary>
    /// Notas de pedido en PDF que los vendedores mandan a sus clientes. Son las mismas para todos los clientes.
    /// </summary>
    public class DA_NotasPedido
    {
        private string ConnectionString { get; }
        public DA_NotasPedido(string connectionString) => ConnectionString = connectionString;

        /// <summary>Todas las notas, sin el archivo.</summary>
        public DataTable ObtenerNotas()
        {
            DataTable dt = new();
            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_get_NotasPedido";
            new SqlDataAdapter(cmd).Fill(dt);
            return dt;
        }

        /// <summary>Columnas: Nombre, NombreArchivo, Archivo.</summary>
        public DataTable ObtenerArchivo(int idNotaPedido)
        {
            DataTable dt = new();
            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_get_NotaPedidoArchivo";
            cmd.Parameters.AddWithValue("@pIdNotaPedido", idNotaPedido);
            new SqlDataAdapter(cmd).Fill(dt);
            return dt;
        }

        /// <summary>
        /// Crea la nota (sin IdNotaPedido) o reemplaza su PDF y su nombre. Devuelve el id.
        /// Si ya existe otra nota con el mismo nombre el SP falla con un error 50000.
        /// </summary>
        public int Guardar(NotaPedidoArchivoRequest request)
        {
            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_ins_NotaPedido";
            cmd.Parameters.AddWithValue("@pIdNotaPedido", (object)request.IdNotaPedido ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@pNombre", request.Nombre.Trim());
            cmd.Parameters.AddWithValue("@pNombreArchivo", request.NombreArchivo);
            cmd.Parameters.Add("@pArchivo", SqlDbType.VarBinary, -1).Value = request.Archivo;
            cmd.Parameters.AddWithValue("@pUsuario", (object)request.Usuario ?? DBNull.Value);
            cnn.Open();
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public void Eliminar(int idNotaPedido)
        {
            using SqlConnection cnn = new(ConnectionString);
            SqlCommand cmd = cnn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "prc_del_NotaPedido";
            cmd.Parameters.AddWithValue("@pIdNotaPedido", idNotaPedido);
            cnn.Open();
            cmd.ExecuteNonQuery();
        }
    }
}
