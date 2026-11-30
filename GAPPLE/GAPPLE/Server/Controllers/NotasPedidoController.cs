using System.Data;
using GAPPLE.Server.Data;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace GAPPLE.Server.Controllers
{
    /// <summary>
    /// Notas de pedido en PDF (ej. "Inecto + Reef Lista 174") que los vendedores mandan a sus clientes. Son las mismas para
    /// todos los clientes: los administradores las cargan en /notas-pedido/carga y los vendedores las descargan en
    /// /notas-pedido, sin restricción.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class NotasPedidoController : ControllerBase
    {
        private const string TIPO_PDF = "application/pdf";
        private string DefaultConnectionString { get; }

        public NotasPedidoController(IConfiguration configuration)
        {
            DefaultConnectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [HttpGet]
        public IActionResult GetNotas()
        {
            try
            {
                DA_NotasPedido da = new(DefaultConnectionString);
                using DataTable dt = da.ObtenerNotas();
                var notas = dt.Rows.Cast<DataRow>().Select(row => new NotaPedido
                {
                    IdNotaPedido = Convert.ToInt32(row["IdNotaPedido"]),
                    Nombre = row["Nombre"].ToString(),
                    NombreArchivo = row["NombreArchivo"].ToString(),
                    TamanoBytes = row["TamanoBytes"] == DBNull.Value ? 0 : Convert.ToInt64(row["TamanoBytes"]),
                    UsuarioActualizacion = row["UsuarioActualizacion"] == DBNull.Value ? null : row["UsuarioActualizacion"].ToString(),
                    FechaActualizacion = row["FechaActualizacion"] == DBNull.Value ? null : Convert.ToDateTime(row["FechaActualizacion"])
                }).ToList();
                return Ok(notas);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>El PDF tal cual se subió. Sin restricción: cualquier vendedor puede bajar cualquier nota.</summary>
        [HttpGet("{idNotaPedido:int}/archivo")]
        public IActionResult GetArchivo(int idNotaPedido)
        {
            try
            {
                DA_NotasPedido da = new(DefaultConnectionString);
                using DataTable dt = da.ObtenerArchivo(idNotaPedido);
                if (dt.Rows.Count == 0 || dt.Rows[0]["Archivo"] == DBNull.Value)
                    return NotFound();

                var row = dt.Rows[0];

                string nombreArchivo = row["NombreArchivo"] == DBNull.Value ? $"{row["Nombre"]}.pdf" : row["NombreArchivo"].ToString();
                return File((byte[])row["Archivo"], TIPO_PDF, nombreArchivo);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Crea una nota nueva o, con IdNotaPedido, reemplaza su PDF y su nombre. Devuelve el id.</summary>
        [HttpPost]
        public IActionResult PostNota(NotaPedidoArchivoRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request?.Nombre))
                    ModelState.AddModelError("Nombre", "Debe indicar el nombre de la nota de pedido");
                else if (request.Nombre.Trim().Length > 150)
                    ModelState.AddModelError("Nombre", "El nombre no puede superar los 150 caracteres");

                if (request?.Archivo == null || request.Archivo.Length == 0)
                    ModelState.AddModelError("Archivo", "Debe seleccionar el PDF");
                else if (request.Archivo.Length > NotaPedido.MaxBytesArchivo)
                    ModelState.AddModelError("Archivo", $"El PDF no puede superar los {NotaPedido.MaxBytesArchivo / 1024 / 1024} MB");
                else if (!EsPdf(request.Archivo))
                    ModelState.AddModelError("Archivo", "El archivo no es un PDF");

                if (ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                request.NombreArchivo = NombreArchivoPdf(request.NombreArchivo, request.Nombre);
                DA_NotasPedido da = new(DefaultConnectionString);
                return Ok(da.Guardar(request));
            }
            catch (SqlException ex) when (ex.Number == 50000)
            {
                // Validaciones del SP (nombre repetido, nota inexistente)
                ModelState.AddModelError("Nota", ex.Message);
                return BadRequest(ModelState);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        [HttpDelete("{idNotaPedido:int}")]
        public IActionResult DeleteNota(int idNotaPedido)
        {
            try
            {
                DA_NotasPedido da = new(DefaultConnectionString);
                da.Eliminar(idNotaPedido);
                return Ok();
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Los PDF empiezan con "%PDF-": no se confía en la extensión ni en el tipo que manda el navegador.</summary>
        private static bool EsPdf(byte[] archivo) =>
            archivo.Length > 5 && archivo[0] == '%' && archivo[1] == 'P' && archivo[2] == 'D' && archivo[3] == 'F' && archivo[4] == '-';

        /// <summary>Nombre con el que se descarga: el del archivo subido (sin ruta) o, si no vino, el de la nota.</summary>
        private static string NombreArchivoPdf(string nombreArchivo, string nombre)
        {
            string archivo = string.IsNullOrWhiteSpace(nombreArchivo) ? nombre.Trim() : Path.GetFileName(nombreArchivo.Trim());
            if (!archivo.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                archivo += ".pdf";
            return archivo.Length > 260 ? archivo[^260..] : archivo;
        }
    }
}
