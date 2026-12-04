using System.Data;
using GAPPLE.Server.Data;
using GAPPLE.Shared.Model;

namespace GAPPLE.Server.Helpers
{
    /// <summary>
    /// Cartera de clientes de un usuario para las listas de precios: los clientes que tiene asignados en "Vendedores por
    /// cliente" (VendedoresPorCliente). Los administradores (perfil 1) ven todos los clientes.
    /// Cada cliente trae su lista de Tango y la lista de precios vinculada a esa lista.
    /// </summary>
    internal static class CarteraClientes
    {
        public const int PerfilAdministrador = 1;

        /// <summary>Administradores habilitados (los dados de baja no cuentan: no ven clientes ni se usan para consultarlos).</summary>
        public static HashSet<int> IdsAdministradores(string connectionString)
        {
            DA_Seguridad daS = new(connectionString);
            using DataTable dt = daS.GetUsuarios(null, null, null, PerfilAdministrador, null);
            return dt.Rows.Cast<DataRow>()
                .Where(r => Convert.ToInt32(r["IdPerfil"]) == PerfilAdministrador
                         && r["Habilitado"] != DBNull.Value && Convert.ToBoolean(r["Habilitado"]))
                .Select(r => Convert.ToInt32(r["IdUsuario"]))
                .ToHashSet();
        }

        public static bool EsAdministrador(string connectionString, int idUsuario) =>
            IdsAdministradores(connectionString).Contains(idUsuario);

        /// <summary>Cartera del usuario: sus clientes, o todos si es administrador.</summary>
        public static List<ClienteListaPrecio> DelUsuario(string connectionString, int idUsuario) =>
            Obtener(connectionString, EsAdministrador(connectionString, idUsuario) ? null : idUsuario);

        /// <summary>Clientes asignados al usuario en VendedoresPorCliente, o todos con idUsuario null.</summary>
        public static List<ClienteListaPrecio> Obtener(string connectionString, int? idUsuario)
        {
            DA_ListasPrecio da = new(connectionString);
            using DataTable dt = da.ObtenerCartera(idUsuario);
            return dt.Rows.Cast<DataRow>().Select(r => new ClienteListaPrecio
            {
                IdCliente = Convert.ToInt32(r["IdCliente"]),
                CodigoCliente = Texto(r["CodigoCliente"]),
                RazonSocial = Texto(r["RazonSocial"]),
                CodListaTango = Texto(r["CodListaTango"])?.Trim(),
                DescripcionListaTango = Texto(r["DescripcionListaTango"]),
                IdListaPrecio = r["IdListaPrecio"] == DBNull.Value ? null : Convert.ToInt32(r["IdListaPrecio"]),
                NombreLista = Texto(r["NombreLista"]),
                VigenciaDesde = r["VigenciaDesde"] == DBNull.Value ? null : Convert.ToDateTime(r["VigenciaDesde"])
            }).ToList();
        }

        private static string Texto(object valor) => valor == DBNull.Value ? null : valor.ToString();
    }
}
