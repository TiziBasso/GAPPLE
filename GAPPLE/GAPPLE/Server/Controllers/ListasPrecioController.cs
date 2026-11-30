using System.Data;
using GAPPLE.Server.Data;
using GAPPLE.Server.Helpers;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace GAPPLE.Server.Controllers
{
    /// <summary>
    /// Listas de precios cargadas desde Excel (ej. "Lista 174"), vinculadas a una lista de precios de Tango. Un cliente tiene una
    /// sola lista de precios, la de Tango: su lista es la importada vinculada a esa lista. Un vendedor ve en "Mis listas" los
    /// clientes que tiene asignados en VendedoresPorCliente; los administradores (perfil 1), todos.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class ListasPrecioController : ControllerBase
    {
        private const int MAX_BYTES_ARCHIVO = 10 * 1024 * 1024;
        private const string TIPO_XLSX = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        private string DefaultConnectionString { get; }

        public ListasPrecioController(IConfiguration configuration)
        {
            DefaultConnectionString = configuration.GetConnectionString("DefaultConnection");
        }

        #region Listas
        [HttpGet]
        public IActionResult GetListas()
        {
            try
            {
                DA_ListasPrecio da = new(DefaultConnectionString);
                List<ListaPrecioImportada> listas = new();
                using DataTable dt = da.ObtenerListas();
                foreach (DataRow row in dt.Rows)
                {
                    listas.Add(new ListaPrecioImportada
                    {
                        IdListaPrecio = Convert.ToInt32(row["IdListaPrecio"]),
                        Nombre = row["Nombre"].ToString(),
                        VigenciaDesde = row["VigenciaDesde"] == DBNull.Value ? null : Convert.ToDateTime(row["VigenciaDesde"]),
                        NombreArchivo = row["NombreArchivo"].ToString(),
                        CodListaTango = row["CodListaTango"] == DBNull.Value ? null : Convert.ToInt32(row["CodListaTango"]),
                        DescripcionListaTango = Texto(row["DescripcionListaTango"]),
                        CantidadArticulos = Convert.ToInt32(row["CantidadArticulos"]),
                        CantidadClientes = Convert.ToInt32(row["CantidadClientes"]),
                        UsuarioActualizacion = row["UsuarioActualizacion"].ToString(),
                        FechaActualizacion = row["FechaActualizacion"] == DBNull.Value ? null : Convert.ToDateTime(row["FechaActualizacion"])
                    });
                }
                return Ok(listas);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Lee el Excel y devuelve lo que se guardaria, sin guardar nada.</summary>
        [HttpPost("previsualizar")]
        public IActionResult Previsualizar(ListaPrecioArchivoRequest request)
        {
            try
            {
                var lista = LeerArchivo(request);
                return lista == null ? BadRequest(ModelState) : Ok(lista);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Crea una lista nueva con los precios del Excel, o si viene IdListaPrecio reemplaza los precios y el archivo de esa lista
        /// (sus asignaciones a clientes se mantienen). El Excel se vuelve a leer aca: no se confia en lo que mande el navegador.
        /// </summary>
        [HttpPost]
        public IActionResult PostLista(ListaPrecioArchivoRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request?.Nombre))
                    ModelState.AddModelError("Nombre", "Debe indicar el nombre de la lista");
                else if (request.Nombre.Trim().Length > 150)
                    ModelState.AddModelError("Nombre", "El nombre no puede superar los 150 caracteres");

                var lista = LeerArchivo(request);
                if (lista == null || ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                DA_ListasPrecio da = new(DefaultConnectionString);
                int id = da.Guardar(request, lista.Items);
                return Ok(id);
            }
            catch (SqlException ex) when (ex.Number == 50000)
            {
                // Validaciones del SP (nombre repetido, lista inexistente)
                ModelState.AddModelError("Lista", ex.Message);
                return BadRequest(ModelState);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Vincula la lista con una lista de Tango, o quita el vinculo (CodListaTango null), sin subir de nuevo el Excel.
        /// Los clientes con esa lista de Tango pasan a verla solos para todos sus vendedores.
        /// </summary>
        [HttpPut("{idListaPrecio:int}/tango")]
        public IActionResult PutTango(int idListaPrecio, ListaPrecioTangoRequest request)
        {
            try
            {
                DA_ListasPrecio da = new(DefaultConnectionString);
                da.ActualizarTango(idListaPrecio, request?.CodListaTango, request?.Usuario);
                return Ok();
            }
            catch (SqlException ex) when (ex.Number == 50000)
            {
                // Validaciones del SP (lista de Tango inexistente o ya vinculada a otra lista)
                ModelState.AddModelError("Tango", ex.Message);
                return BadRequest(ModelState);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        [HttpDelete("{idListaPrecio:int}")]
        public IActionResult DeleteLista(int idListaPrecio)
        {
            try
            {
                DA_ListasPrecio da = new(DefaultConnectionString);
                da.Eliminar(idListaPrecio);
                return Ok();
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        [HttpGet("{idListaPrecio:int}/items")]
        public IActionResult GetItems(int idListaPrecio, int idUsuario)
        {
            try
            {
                if (!PuedeVerLista(idUsuario, idListaPrecio))
                    return StatusCode(StatusCodes.Status403Forbidden);

                DA_ListasPrecio da = new(DefaultConnectionString);
                List<ListaPrecioImportadaItem> items = new();
                using DataTable dt = da.ObtenerItems(idListaPrecio);
                foreach (DataRow row in dt.Rows)
                {
                    items.Add(new ListaPrecioImportadaItem
                    {
                        Orden = Convert.ToInt32(row["Orden"]),
                        Familia = Texto(row["Familia"]),
                        SKU = Texto(row["SKU"]),
                        Descripcion = Texto(row["Descripcion"]),
                        Tono = Texto(row["Tono"]),
                        EAN = Texto(row["EAN"]),
                        Contenido = Texto(row["Contenido"]),
                        UnidadesPorCaja = row["UnidadesPorCaja"] == DBNull.Value ? null : Convert.ToInt32(row["UnidadesPorCaja"]),
                        CostoNetoSinIva = Decimal(row["CostoNetoSinIva"]),
                        CostoNetoConIva = Decimal(row["CostoNetoConIva"]),
                        PrecioSugeridoPublico = Decimal(row["PrecioSugeridoPublico"])
                    });
                }
                return Ok(items);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Descarga el Excel tal cual se subio.</summary>
        [HttpGet("{idListaPrecio:int}/archivo")]
        public IActionResult GetArchivo(int idListaPrecio, int idUsuario)
        {
            try
            {
                if (!PuedeVerLista(idUsuario, idListaPrecio))
                    return StatusCode(StatusCodes.Status403Forbidden);

                DA_ListasPrecio da = new(DefaultConnectionString);
                using DataTable dt = da.ObtenerArchivo(idListaPrecio);
                if (dt.Rows.Count == 0 || dt.Rows[0]["Archivo"] == DBNull.Value)
                    return NotFound();

                var row = dt.Rows[0];
                string nombreArchivo = Texto(row["NombreArchivo"]) ?? $"{row["Nombre"]}.xlsx";
                return File((byte[])row["Archivo"], TIPO_XLSX, nombreArchivo);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }
        #endregion

        #region Mis listas
        /// <summary>
        /// Clientes de la cartera del usuario (VendedoresPorCliente; el administrador ve todos) con su lista de Tango, la lista
        /// de precios vinculada a esa lista y la nota de pedido de esa lista.
        /// </summary>
        [HttpGet("vendedor")]
        public IActionResult GetPorVendedor(int idUsuario)
        {
            try
            {
                return Ok(CarteraClientes.DelUsuario(DefaultConnectionString, idUsuario));
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }
        #endregion

        /// <summary>Valida el archivo y lo lee. Si no sirve devuelve null y deja los motivos en ModelState.</summary>
        private ListaPrecioPrevisualizacion LeerArchivo(ListaPrecioArchivoRequest request)
        {
            if (request?.Archivo == null || request.Archivo.Length == 0)
            {
                ModelState.AddModelError("Archivo", "Debe seleccionar un archivo");
                return null;
            }
            if (request.Archivo.Length > MAX_BYTES_ARCHIVO)
            {
                ModelState.AddModelError("Archivo", "El archivo no puede superar los 10 MB");
                return null;
            }

            List<string> errores = new();
            var lista = ListaPrecioExcelParser.Leer(request.Archivo, request.NombreArchivo, errores);
            foreach (var error in errores)
                ModelState.AddModelError("Archivo", error);
            return lista;
        }

        /// <summary>
        /// El administrador puede ver cualquier lista. Un vendedor, solo la de algun cliente de su cartera (la vinculada a la
        /// lista de Tango del cliente).
        /// </summary>
        private bool PuedeVerLista(int idUsuario, int idListaPrecio) =>
            CarteraClientes.EsAdministrador(DefaultConnectionString, idUsuario)
            || CarteraClientes.Obtener(DefaultConnectionString, idUsuario).Any(c => c.IdListaPrecio == idListaPrecio);

        private static string Texto(object valor) => valor == DBNull.Value ? null : valor.ToString();
        private static decimal? Decimal(object valor) => valor == DBNull.Value ? null : Convert.ToDecimal(valor);
    }
}
