using System.Data;
using GAPPLE.Server.Data;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using Microsoft.AspNetCore.Mvc;

namespace GAPPLE.Server.Controllers
{
    /// <summary>
    /// Etiquetas y Expedición (SCRUM-161/163/164/165): pedidos preparados y facturados, datos de envío (transporte,
    /// dirección y bultos) para las etiquetas 10x10 y la guía de remisión, trazabilidad de impresión y factura de Tango.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class ExpedicionEnviosController : ControllerBase
    {
        private const int MaxLargoDireccion = 300;
        private string DefaultConnectionString { get; }
        private IConfiguration Configuration { get; }

        public ExpedicionEnviosController(IConfiguration configuration)
        {
            Configuration = configuration;
            DefaultConnectionString = configuration.GetConnectionString("DefaultConnection");
        }

        /// <summary>Pedidos de la fase indicada. A los facturados se les agrega la factura de Tango.</summary>
        [HttpGet]
        public IActionResult GetEnvios(int? fase, DateTime? desde, DateTime? hasta, string orden, string ordenCompra, string cliente)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                List<EnvioExpedicion> envios;
                using (DataTable dt = da.ObtenerEnvios(fase, desde, hasta, orden, ordenCompra, cliente))
                    envios = dt.Rows.Cast<DataRow>().Select(Mapear).ToList();

                AgregarFacturas(da, envios.Where(x => x.EsFacturado).ToList());
                return Ok(envios);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Una orden con sus bultos, para abrir las etiquetas o la guía. 404 si ya no está preparada ni facturada.
        /// </summary>
        [HttpGet("{orden}")]
        public IActionResult GetEnvio(string orden)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var envio = ObtenerEnvio(da, orden);
                if (envio == null)
                    return NotFound();

                if (envio.EsFacturado)
                    AgregarFacturas(da, new() { envio });
                return Ok(envio);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Factura de Tango de la orden (re-sincronización manual de la guía). 204 si no se encontró.</summary>
        [HttpGet("{orden}/factura")]
        public IActionResult GetFactura(string orden)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var envio = new EnvioExpedicion { Orden = orden };
                AgregarFacturas(da, new() { envio });
                return envio.Factura == null ? NoContent() : Ok(envio.Factura);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Guarda transporte, dirección y bultos. impresion: vacío = solo guardar (Pasar a Guía), "E" = etiquetas impresas,
        /// "G" = guía impresa. Devuelve la orden actualizada.
        /// </summary>
        [HttpPost("{orden}")]
        public IActionResult PostEnvio(string orden, [FromBody] EnvioExpedicionRequest request, [FromQuery] string impresion = null)
        {
            try
            {
                char? tipoImpresion = impresion?.Trim().ToUpperInvariant() switch
                {
                    null or "" => null,
                    "E" => 'E',
                    "G" => 'G',
                    _ => '?'
                };
                if (tipoImpresion == '?')
                    ModelState.AddModelError("Impresion", "Tipo de impresión inválido");

                Validar(request);
                // Los kg totales se imprimen en la guía y los piden para circular: sin ellos no se imprime
                if (tipoImpresion == 'G' && request?.PesoTotalKg == null)
                    ModelState.AddModelError("Peso", "Debe indicar los kg totales del pedido para imprimir la guía");
                if (ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                if (ObtenerEnvio(da, orden) == null)
                {
                    ModelState.AddModelError("Orden", $"La orden {orden} ya no está preparada ni facturada. Refresque la pantalla.");
                    return BadRequest(ModelState);
                }

                // Se guarda solo lo que se va a usar: filas con cantidad y el tipo tal como figura en la lista
                request.Bultos = request.Bultos
                    .Select(b => new BultoExpedicion
                    {
                        TipoEmpaque = BultoExpedicion.TiposEmpaque.First(t => string.Equals(t, b.TipoEmpaque?.Trim(), StringComparison.OrdinalIgnoreCase)),
                        Cantidad = b.Cantidad
                    })
                    .ToList();
                request.CodTransporte = string.IsNullOrWhiteSpace(request.CodTransporte) ? null : request.CodTransporte.Trim();

                da.Guardar(orden, request, tipoImpresion);

                var envio = ObtenerEnvio(da, orden);
                if (envio.EsFacturado)
                    AgregarFacturas(da, new() { envio });
                return Ok(envio);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Remitente de etiquetas y guías (sección "DatosEmpresa" del appsettings).</summary>
        [HttpGet("empresa")]
        public DatosEmpresa GetEmpresa() =>
            Configuration.GetSection("DatosEmpresa").Get<DatosEmpresa>() ?? new DatosEmpresa();

        private void Validar(EnvioExpedicionRequest request)
        {
            if (request == null)
            {
                ModelState.AddModelError("Envio", "No se recibieron los datos del envío");
                return;
            }

            if (string.IsNullOrWhiteSpace(request.CodTransporte))
                ModelState.AddModelError("Transporte", "Debe seleccionar el transporte");
            else if (request.CodTransporte.Trim().Length > 20)
                ModelState.AddModelError("Transporte", "Transporte inválido");

            if (string.IsNullOrWhiteSpace(request.DireccionEntrega))
                ModelState.AddModelError("Direccion", "Debe indicar la dirección de entrega");
            else if (request.DireccionEntrega.Trim().Length > MaxLargoDireccion)
                ModelState.AddModelError("Direccion", $"La dirección no puede superar los {MaxLargoDireccion} caracteres");

            if (request.PesoTotalKg != null && (request.PesoTotalKg <= 0 || request.PesoTotalKg > BultoExpedicion.MaxPesoKg))
                ModelState.AddModelError("Peso", "Los kg totales del pedido deben ser mayores a 0");

            if (request.Bultos == null || request.Bultos.Count == 0)
            {
                ModelState.AddModelError("Bultos", "Debe cargar al menos un tipo de empaque");
                return;
            }

            if (request.Bultos.Any(b => !BultoExpedicion.TiposEmpaque.Contains(b.TipoEmpaque?.Trim(), StringComparer.OrdinalIgnoreCase)))
                ModelState.AddModelError("Bultos", "Hay filas sin tipo de empaque o con un tipo inválido");
            if (request.Bultos.Any(b => b.Cantidad <= 0))
                ModelState.AddModelError("Bultos", "La cantidad de cada tipo de empaque debe ser mayor a 0");
            if (request.Bultos.Sum(b => Math.Max(b.Cantidad, 0)) > BultoExpedicion.MaxBultos)
                ModelState.AddModelError("Bultos", $"No se pueden cargar más de {BultoExpedicion.MaxBultos} bultos");
        }

        /// <summary>La orden (coincidencia exacta del número) con sus bultos, o null si no está en ninguna de las dos fases.</summary>
        private static EnvioExpedicion ObtenerEnvio(DA_ExpedicionEnvios da, string orden)
        {
            if (string.IsNullOrWhiteSpace(orden))
                return null;

            EnvioExpedicion envio;
            using (DataTable dt = da.ObtenerEnvios(null, null, null, orden, null, null))
                envio = dt.Rows.Cast<DataRow>()
                    .Where(r => string.Equals(r["Orden"].ToString(), orden.Trim(), StringComparison.OrdinalIgnoreCase))
                    .Select(Mapear)
                    .FirstOrDefault();

            if (envio == null)
                return null;

            using (DataTable dt = da.ObtenerBultos(envio.Orden))
                envio.DetalleBultos = dt.Rows.Cast<DataRow>()
                    .Select(r => new BultoExpedicion { TipoEmpaque = r["TipoEmpaque"].ToString(), Cantidad = Convert.ToInt32(r["Cantidad"]) })
                    .ToList();
            return envio;
        }

        private static void AgregarFacturas(DA_ExpedicionEnvios da, List<EnvioExpedicion> envios)
        {
            if (envios.Count == 0)
                return;

            var porOrden = envios.ToLookup(x => x.Orden?.Trim(), StringComparer.OrdinalIgnoreCase);
            using DataTable dt = da.ObtenerFacturasTango(envios.Select(x => x.Orden));
            foreach (DataRow row in dt.Rows)
            {
                string orden = Texto(row, "Orden")?.Trim();
                if (orden == null)
                    continue;

                foreach (var envio in porOrden[orden])
                    envio.Factura ??= new FacturaTango
                    {
                        Orden = orden,
                        Comprobante = Texto(row, "Comprobante"),
                        Importe = row.Table.Columns.Contains("Importe") && row["Importe"] != DBNull.Value ? Convert.ToDecimal(row["Importe"]) : null,
                        Fecha = row.Table.Columns.Contains("Fecha") && row["Fecha"] != DBNull.Value ? Convert.ToDateTime(row["Fecha"]) : null
                    };
            }
        }

        private static EnvioExpedicion Mapear(DataRow row) => new()
        {
            IdPedidos = Texto(row, "IdPedidos"),
            Orden = Texto(row, "Orden"),
            Fase = Convert.ToInt32(row["Fase"]),
            Fecha = Fecha(row, "Fecha"),
            OrdenCompra = Texto(row, "OrdenCompra"),
            CodCliente = Texto(row, "CodigoCliente"),
            RazonSocial = Texto(row, "RazonSocial"),
            CodTransporte = Texto(row, "CodTransporte")?.Trim(),
            Transporte = Texto(row, "Transporte"),
            DireccionEntrega = Texto(row, "DireccionEntrega"),
            PesoTotalKg = row.Table.Columns.Contains("PesoTotalKg") && row["PesoTotalKg"] != DBNull.Value ? Convert.ToDecimal(row["PesoTotalKg"]) : null,
            Bultos =row["Bultos"] == DBNull.Value ? 0 : Convert.ToInt32(row["Bultos"]),
            DatosGuardados = row["DatosGuardados"] != DBNull.Value && Convert.ToBoolean(row["DatosGuardados"]),
            EtiquetasUsuario = Texto(row, "EtiquetasUsuario"),
            EtiquetasFecha = Fecha(row, "EtiquetasFecha"),
            EtiquetasBultos = row["EtiquetasBultos"] == DBNull.Value ? null : Convert.ToInt32(row["EtiquetasBultos"]),
            GuiaUsuario = Texto(row, "GuiaUsuario"),
            GuiaFecha = Fecha(row, "GuiaFecha"),
            GuiaBultos = row["GuiaBultos"] == DBNull.Value ? null : Convert.ToInt32(row["GuiaBultos"])
        };

        private static string Texto(DataRow row, string columna) =>
            row.Table.Columns.Contains(columna) && row[columna] != DBNull.Value ? row[columna].ToString() : null;

        private static DateTime? Fecha(DataRow row, string columna) =>
            row.Table.Columns.Contains(columna) && row[columna] != DBNull.Value ? Convert.ToDateTime(row[columna]) : null;
    }
}
