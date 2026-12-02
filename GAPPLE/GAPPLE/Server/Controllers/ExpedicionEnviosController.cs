using System.Data;
using GAPPLE.Server.Data;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace GAPPLE.Server.Controllers
{
    /// <summary>
    /// Etiquetas y Expedición (SCRUM-161/163/164/165): pedidos preparados y facturados, datos de envío (transporte,
    /// dirección y bultos) para las etiquetas 10x10, trazabilidad de impresión, factura de Tango y guías de remisión
    /// (una guía agrupa una o varias órdenes facturadas de un mismo cliente, con número correlativo).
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

        /// <summary>
        /// Pedidos de la fase indicada. A los facturados se les agrega la factura de Tango. guia: número de una guía vigente
        /// (para encontrarla sin saber sus pedidos).
        /// </summary>
        [HttpGet]
        public IActionResult GetEnvios(int? fase, DateTime? desde, DateTime? hasta, string orden, string ordenCompra, string cliente, int? guia = null)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                List<EnvioExpedicion> envios;
                using (DataTable dt = da.ObtenerEnvios(fase, desde, hasta, orden, ordenCompra, cliente, guia))
                    envios = dt.Rows.Cast<DataRow>().Select(Mapear).ToList();

                AgregarFacturas(da, envios.Where(x => x.EsFacturado).ToList());
                return Ok(envios);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Una orden con sus bultos, para abrir las etiquetas o la guía. 404 si ya no está en la fase.
        /// fase: la de la fila de la grilla. Si el pedido F y el X de una orden están en estados distintos, la orden aparece en
        /// las dos fases y sin la fase se podría abrir la fila equivocada (la preparada en lugar de la facturada o al revés).
        /// </summary>
        [HttpGet("{orden}")]
        public IActionResult GetEnvio(string orden, int? fase = null)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var envio = ObtenerEnvio(da, orden, fase);
                if (envio == null)
                    return NotFound();

                if (envio.EsFacturado)
                    AgregarFacturas(da, new() { envio });
                return Ok(envio);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Factura de Tango de la orden (re-sincronización manual en la guía). 204 si no se encontró.</summary>
        [HttpGet("{orden}/factura")]
        public IActionResult GetFactura(string orden)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var envio = new EnvioExpedicion { Orden = orden?.Trim() };
                AgregarFacturas(da, new() { envio });
                return envio.Factura == null ? NoContent() : Ok(envio.Factura);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Guarda transporte, dirección y bultos. impresion: vacío = solo guardar (Pasar a Guía), "E" = etiquetas impresas.
        /// fase: la de la fila (ver GetEnvio). Devuelve la orden actualizada.
        /// </summary>
        [HttpPost("{orden}")]
        public IActionResult PostEnvio(string orden, [FromBody] EnvioExpedicionRequest request, [FromQuery] string impresion = null,
                                       [FromQuery] int? fase = null)
        {
            try
            {
                orden = orden?.Trim();
                char? tipoImpresion = impresion?.Trim().ToUpperInvariant() switch
                {
                    null or "" => null,
                    "E" => 'E',
                    _ => '?'
                };
                if (tipoImpresion == '?')
                    ModelState.AddModelError("Impresion", "Tipo de impresión inválido");

                Validar(request);
                if (ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var actual = ObtenerEnvio(da, orden, fase);
                if (actual == null)
                {
                    ModelState.AddModelError("Orden", fase == EnvioExpedicion.FaseFacturados
                        ? $"El pedido {orden} ya no está facturado. Cerrá esta ventana y volvé a buscar."
                        : $"El pedido {orden} ya no está {(fase == EnvioExpedicion.FasePreparados ? "preparado (puede que ya se haya pasado a Tango)" : "preparado ni facturado")}. Cerrá esta ventana y volvé a buscar.");
                    return BadRequest(ModelState);
                }

                if (actual.EsAgregado)
                {
                    ModelState.AddModelError("Orden", $"El pedido {actual.Orden} va en la caja del pedido {actual.OrdenPrincipal}: sus etiquetas se imprimen desde ese pedido.");
                    return BadRequest(ModelState);
                }

                bool cambianAgregados = request.Agregados != null && ValidarAgregados(da, actual, request);
                if (ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                Normalizar(request);
                // En una guía vigente los datos ya salieron impresos en la guía: se pueden reimprimir las etiquetas (pedidos
                // facturados), pero no cambiar lo que dice la guía
                if (actual.EnGuia && CambianDatos(actual, request))
                {
                    ModelState.AddModelError("Orden", $"El pedido {actual.Orden} está en la guía N° {actual.GuiaNumero:D6}: para cambiar transporte, dirección, kg o bultos anulá la guía.");
                    return BadRequest(ModelState);
                }
                // Se guarda con el número tal como está en la base (no con lo que vino en la URL)
                try
                {
                    da.Guardar(actual.Orden, request, tipoImpresion, cambianAgregados);
                }
                catch (SqlException ex) when (ex.Number == 50000)
                {
                    // Otra persona armó la caja con el mismo pedido mientras tanto
                    ModelState.AddModelError("Agregados", ex.Message);
                    return BadRequest(ModelState);
                }

                var envio = ObtenerEnvio(da, actual.Orden, actual.Fase) ?? ObtenerEnvio(da, actual.Orden, null);
                if (envio == null)
                    return NotFound();
                if (envio.EsFacturado)
                    AgregarFacturas(da, new() { envio });
                return Ok(envio);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        #region Misma caja
        /// <summary>
        /// Pedidos preparados del mismo cliente que se pueden agregar a la caja de la orden: no van en otra caja ni llevan otros
        /// pedidos en la suya. 404 si la orden ya no está preparada.
        /// </summary>
        [HttpGet("{orden}/candidatos")]
        public IActionResult GetCandidatosCaja(string orden)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var envio = ObtenerEnvio(da, orden, EnvioExpedicion.FasePreparados);
                if (envio == null)
                    return NotFound();

                List<PedidoAgregado> candidatos;
                using (DataTable dt = da.ObtenerEnvios(EnvioExpedicion.FasePreparados, null, null, null, null, envio.CodCliente))
                    candidatos = dt.Rows.Cast<DataRow>().Select(Mapear)
                        .Where(e => string.Equals(e.CodCliente?.Trim(), envio.CodCliente?.Trim(), StringComparison.OrdinalIgnoreCase)
                                    && !string.Equals(e.Orden, envio.Orden, StringComparison.OrdinalIgnoreCase)
                                    && !e.EsAgregado && !e.Agregados.Any() && !e.EnGuia)
                        .DistinctBy(e => e.Orden)
                        .Select(e => new PedidoAgregado { Orden = e.Orden, OrdenCompra = e.OrdenCompra, Fecha = e.Fecha, Fase = e.Fase })
                        .ToList();
                return Ok(candidatos);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Saca el pedido de la caja en la que viaja: queda sin etiquetas (hay que rotularlo solo) y las de la caja también,
        /// porque lo nombraban. No se puede si alguno de los dos está en una guía vigente.
        /// </summary>
        [HttpPost("{orden}/sacar-de-caja")]
        public IActionResult PostSacarDeCaja(string orden, [FromQuery] string usuario)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var envio = ObtenerEnvio(da, orden, null);
                if (envio == null)
                    return NotFound();
                if (!envio.EsAgregado)
                    return BadRequest(Error("Orden", $"El pedido {envio.Orden} ya no va en la caja de otro pedido. Volvé a buscar para ver la lista actualizada."));

                var principal = ObtenerEnvio(da, envio.OrdenPrincipal, null);
                var enGuia = envio.EnGuia ? envio : principal?.EnGuia == true ? principal : null;
                if (enGuia != null)
                    return BadRequest(Error("Orden", $"El pedido {enGuia.Orden} está en la guía N° {enGuia.GuiaNumero:D6}. Anulá la guía para sacar el pedido {envio.Orden} de la caja."));

                da.SacarDeCaja(envio.OrdenPrincipal, envio.Orden, usuario);
                return Ok();
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Valida los pedidos de la misma caja (request.Agregados) y los deja con el número tal como está en la base.
        /// Los nuevos tienen que estar preparados, ser del mismo cliente y no ir en otra caja ni llevar otros pedidos en la suya.
        /// </summary>
        /// <returns>Si cambiaron respecto de lo guardado.</returns>
        private bool ValidarAgregados(DA_ExpedicionEnvios da, EnvioExpedicion principal, EnvioExpedicionRequest request)
        {
            var pedidos = request.Agregados.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim())
                                           .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (pedidos.Count > EnvioExpedicion.MaxAgregados)
            {
                ModelState.AddModelError("Agregados", $"En una caja pueden ir hasta {EnvioExpedicion.MaxAgregados} pedidos además del principal");
                return false;
            }

            var actuales = principal.Agregados.ToDictionary(a => a.Orden, StringComparer.OrdinalIgnoreCase);
            var normalizados = new List<string>();
            foreach (var pedido in pedidos)
            {
                if (actuales.TryGetValue(pedido, out var actual))
                {
                    normalizados.Add(actual.Orden);
                    continue;
                }
                if (string.Equals(pedido, principal.Orden, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("Agregados", $"El pedido {pedido} no puede ir en su propia caja");
                    continue;
                }

                var envio = ObtenerEnvio(da, pedido, EnvioExpedicion.FasePreparados);
                if (envio == null)
                    ModelState.AddModelError("Agregados", $"El pedido {pedido} ya no está preparado: sacalo de la lista. Si recién cambió, cerrá esta ventana y volvé a buscar.");
                else if (!string.Equals(envio.CodCliente?.Trim(), principal.CodCliente?.Trim(), StringComparison.OrdinalIgnoreCase))
                    ModelState.AddModelError("Agregados", $"El pedido {envio.Orden} es de otro cliente ({envio.RazonSocial}): en una caja solo van pedidos del mismo cliente");
                else if (envio.EsAgregado)
                    ModelState.AddModelError("Agregados", $"El pedido {envio.Orden} ya va en la caja del pedido {envio.OrdenPrincipal}");
                else if (envio.Agregados.Any())
                    ModelState.AddModelError("Agregados", $"El pedido {envio.Orden} tiene otros pedidos en su caja");
                else if (envio.EnGuia)
                    ModelState.AddModelError("Agregados", $"El pedido {envio.Orden} está en la guía N° {envio.GuiaNumero:D6}");
                else
                    normalizados.Add(envio.Orden);
            }

            bool cambian = !normalizados.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(actuales.Keys);
            if (cambian)
            {
                // Lo que ya salió en una guía no se cambia de caja
                if (principal.EnGuia)
                    ModelState.AddModelError("Agregados", $"El pedido {principal.Orden} está en la guía N° {principal.GuiaNumero:D6}: anulala para cambiar los pedidos de la caja");
                foreach (var quitado in actuales.Values.Where(a => !normalizados.Contains(a.Orden, StringComparer.OrdinalIgnoreCase)))
                {
                    var envio = ObtenerEnvio(da, quitado.Orden, null);
                    if (envio?.EnGuia == true)
                        ModelState.AddModelError("Agregados", $"El pedido {envio.Orden} está en la guía N° {envio.GuiaNumero:D6}: anulala para sacarlo de la caja");
                }
            }

            request.Agregados = normalizados;
            return cambian;
        }
        #endregion

        /// <summary>Remitente de etiquetas y guías (sección "DatosEmpresa" del appsettings).</summary>
        [HttpGet("empresa")]
        public DatosEmpresa GetEmpresa() =>
            Configuration.GetSection("DatosEmpresa").Get<DatosEmpresa>() ?? new DatosEmpresa();

        #region Guías de remisión
        /// <summary>Guía con sus órdenes (datos de envío actuales y la factura con la que salió cada una). 404 si no existe.</summary>
        [HttpGet("guias/{idGuia:int}")]
        public IActionResult GetGuia(int idGuia)
        {
            try
            {
                var guia = ObtenerGuia(new DA_ExpedicionEnvios(DefaultConnectionString), idGuia);
                return guia == null ? NotFound() : Ok(guia);
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>
        /// Crea una guía con una o varias órdenes facturadas de un mismo cliente. Guarda los datos de envío de
        /// cada orden y la factura de Tango con la que sale. Cada orden puede estar en una sola guía vigente. Devuelve la guía
        /// con su número; la impresión se registra aparte, después de imprimir (POST guias/{id}/impresion).
        /// </summary>
        [HttpPost("guias")]
        public IActionResult PostGuia([FromBody] GuiaExpedicionRequest request)
        {
            try
            {
                var ordenes = request?.Ordenes?.Where(o => o != null).ToList() ?? new();
                if (ordenes.Count == 0)
                    ModelState.AddModelError("Ordenes", "Tildá al menos un pedido facturado");
                else if (ordenes.Count > GuiaExpedicion.MaxOrdenes)
                    ModelState.AddModelError("Ordenes", $"Una guía puede tener hasta {GuiaExpedicion.MaxOrdenes} pedidos");

                foreach (var o in ordenes)
                    o.Orden = o.Orden?.Trim();
                foreach (var repetida in ordenes.GroupBy(o => o.Orden, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                    ModelState.AddModelError("Ordenes", $"El pedido {repetida.Key} está más de una vez");

                if (ordenes.Any(o => string.IsNullOrWhiteSpace(o.Orden)))
                    ModelState.AddModelError("Ordenes", "Hay un pedido sin número");
                if (ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var envios = new List<(GuiaOrdenRequest Datos, EnvioExpedicion Envio)>();
                foreach (var o in ordenes)
                {
                    var envio = ObtenerEnvio(da, o.Orden, EnvioExpedicion.FaseFacturados);
                    if (envio == null)
                        ModelState.AddModelError("Ordenes", $"El pedido {o.Orden} ya no está facturado. Cerrá esta ventana y volvé a buscar.");
                    else if (envio.EnGuia)
                        ModelState.AddModelError("Ordenes", $"El pedido {o.Orden} ya está en la guía N° {envio.GuiaNumero:D6}. Anulá esa guía para incluirlo en otra.");
                    else
                        envios.Add((o, envio));
                }
                // Una guía es para un solo cliente
                var clientes = envios.GroupBy(x => x.Envio.CodCliente?.Trim(), StringComparer.OrdinalIgnoreCase).ToList();
                if (clientes.Count > 1)
                    ModelState.AddModelError("Ordenes", $"Una guía es para un solo cliente y estos pedidos son de {clientes.Count} clientes " +
                                                        $"({string.Join(", ", clientes.Select(g => g.First().Envio.RazonSocial))}). Generá una guía por cliente.");
                if (ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                var enLaGuia = envios.Select(x => x.Envio.Orden).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var (datos, envio) in envios)
                {
                    // Los agregados viajan en los bultos del principal: no tienen datos de envío propios
                    if (envio.EsAgregado)
                    {
                        if (!enLaGuia.Contains(envio.OrdenPrincipal))
                            ModelState.AddModelError("Ordenes", $"El pedido {envio.Orden} va en la caja del pedido {envio.OrdenPrincipal}: tienen que ir en la misma guía");
                        continue;
                    }

                    string prefijo = $"Pedido {envio.Orden}: ";
                    Validar(datos, prefijo);
                    // Los kg se imprimen en la guía y los piden para circular
                    if (datos?.PesoTotalKg == null)
                        ModelState.AddModelError("Peso", $"{prefijo}indicá los kg totales");

                    // Los pedidos de la misma caja van juntos. Si alguno todavía no está facturado hay que esperarlo o sacarlo de la caja.
                    foreach (var agregado in envio.Agregados.Where(a => !enLaGuia.Contains(a.Orden)))
                        if (agregado.Fase == EnvioExpedicion.FasePreparados)
                            ModelState.AddModelError("Ordenes", $"El pedido {agregado.Orden} va en la caja del pedido {envio.Orden} y todavía no está facturado. Esperá a que se facture o sacalo de la caja en «1 - Preparados».");
                        else if (agregado.Fase == EnvioExpedicion.FaseFacturados)
                            ModelState.AddModelError("Ordenes", $"El pedido {agregado.Orden} va en la caja del pedido {envio.Orden}: tienen que ir en la misma guía");
                }
                if (ModelState.ErrorCount > 0)
                    return BadRequest(ModelState);

                // Factura de Tango con la que sale cada orden (queda guardada en la guía para reimprimirla igual)
                AgregarFacturas(da, envios.Select(x => x.Envio).ToList());
                foreach (var (datos, envio) in envios)
                {
                    if (!envio.EsAgregado)
                        Normalizar(datos);
                    datos.Orden = envio.Orden;  // el número tal como está en la base
                    datos.Usuario = request.Usuario;
                }

                int idGuia;
                try
                {
                    idGuia = da.CrearGuia(envios.Select(x => (x.Datos, x.Envio.Factura, x.Envio.EsAgregado)).ToList(), request.Usuario).IdGuia;
                }
                catch (SqlException ex) when (ex.Number == 50000)
                {
                    // Otra persona incluyó la orden en una guía mientras tanto
                    ModelState.AddModelError("Ordenes", ex.Message);
                    return BadRequest(ModelState);
                }

                return Ok(ObtenerGuia(da, idGuia));
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Se imprimió la guía (se confirma después de imprimir). Devuelve la guía actualizada.</summary>
        [HttpPost("guias/{idGuia:int}/impresion")]
        public IActionResult PostGuiaImpresion(int idGuia, [FromQuery] string usuario)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var guia = ObtenerGuia(da, idGuia);
                if (guia == null)
                    return NotFound();
                if (guia.Anulada)
                    return BadRequest(Error("Guia", $"La guía N° {guia.NumeroTexto} está anulada"));

                da.RegistrarImpresionGuia(idGuia, usuario);
                return Ok(ObtenerGuia(da, idGuia));
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        /// <summary>Anula la guía: sus órdenes quedan libres para otra guía. El número no se reutiliza.</summary>
        [HttpPost("guias/{idGuia:int}/anular")]
        public IActionResult PostGuiaAnular(int idGuia, [FromQuery] string usuario)
        {
            try
            {
                DA_ExpedicionEnvios da = new(DefaultConnectionString);
                var guia = ObtenerGuia(da, idGuia);
                if (guia == null)
                    return NotFound();

                da.AnularGuia(idGuia, usuario);
                return Ok();
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }

        private static GuiaExpedicion ObtenerGuia(DA_ExpedicionEnvios da, int idGuia)
        {
            using DataSet ds = da.ObtenerGuia(idGuia);
            if (ds.Tables.Count < 2 || ds.Tables[0].Rows.Count == 0)
                return null;

            DataRow cab = ds.Tables[0].Rows[0];
            var guia = new GuiaExpedicion
            {
                IdGuia = Convert.ToInt32(cab["IdGuia"]),
                Numero = Convert.ToInt32(cab["Numero"]),
                Fecha = Convert.ToDateTime(cab["Fecha"]),
                ImpresionUsuario = Texto(cab, "ImpresionUsuario"),
                ImpresionFecha = Fecha(cab, "ImpresionFecha"),
                Impresiones = Convert.ToInt32(cab["Impresiones"]),
                Anulada = Convert.ToBoolean(cab["Anulada"])
            };

            var sinFactura = new List<EnvioExpedicion>();
            foreach (DataRow row in ds.Tables[1].Rows)
            {
                string orden = row["Orden"].ToString();
                // Datos de envío actuales de la orden; si ya no está preparada ni facturada, lo mínimo para reimprimir
                var envio = ObtenerEnvio(da, orden, null) ?? new EnvioExpedicion { Orden = orden, Fase = EnvioExpedicion.FaseFacturados };

                // La factura con la que salió en la guía. Si no se había encontrado, se vuelve a buscar en Tango.
                string comprobante = Texto(row, "Comprobante");
                envio.Factura = comprobante == null ? null : new FacturaTango
                {
                    Orden = orden,
                    Comprobante = comprobante,
                    Importe = row["Importe"] == DBNull.Value ? null : Convert.ToDecimal(row["Importe"])
                };
                if (envio.Factura == null)
                    sinFactura.Add(envio);
                guia.Ordenes.Add(envio);
            }
            AgregarFacturas(da, sinFactura);
            return guia;
        }
        #endregion

        /// <summary>Valida los datos de envío. prefijo: para identificar la orden en los mensajes de la guía.</summary>
        private void Validar(EnvioExpedicionRequest request, string prefijo = "")
        {
            if (request == null)
            {
                ModelState.AddModelError("Envio", $"{prefijo}No se recibieron los datos del envío");
                return;
            }

            if (string.IsNullOrWhiteSpace(request.CodTransporte))
                ModelState.AddModelError("Transporte", $"{prefijo}Seleccioná el transporte");
            else if (request.CodTransporte.Trim().Length > 20)
                ModelState.AddModelError("Transporte", $"{prefijo}Transporte inválido");

            if (string.IsNullOrWhiteSpace(request.DireccionEntrega))
                ModelState.AddModelError("Direccion", $"{prefijo}Indicá la dirección de entrega");
            else if (request.DireccionEntrega.Trim().Length > MaxLargoDireccion)
                ModelState.AddModelError("Direccion", $"{prefijo}La dirección no puede superar los {MaxLargoDireccion} caracteres");

            // Se valida el valor que se va a guardar (2 decimales): 0,004 kg se guardaría como 0 y la guía diría "0 kg"
            var kg = PesoRedondeado(request.PesoTotalKg);
            if (kg != null && (kg <= 0 || kg > BultoExpedicion.MaxPesoKg))
                ModelState.AddModelError("Peso", (kg <= 0 ? $"{prefijo}Los kg totales del pedido deben ser mayores a 0" : $"{prefijo}Los kg totales del pedido son demasiados: revisá el número"));

            if (request.Bultos == null || request.Bultos.Count == 0)
            {
                ModelState.AddModelError("Bultos", $"{prefijo}Cargá al menos un tipo de empaque");
                return;
            }

            if (request.Bultos.Any(b => b == null))
            {
                ModelState.AddModelError("Bultos", $"{prefijo}Hay filas de bultos inválidas");
                return;
            }

            if (request.Bultos.Any(b => !BultoExpedicion.TiposEmpaque.Contains(b.TipoEmpaque?.Trim(), StringComparer.OrdinalIgnoreCase)))
                ModelState.AddModelError("Bultos", $"{prefijo}Hay filas sin tipo de empaque o con un tipo inválido");
            if (request.Bultos.Any(b => b.Cantidad <= 0))
                ModelState.AddModelError("Bultos", $"{prefijo}La cantidad de cada tipo de empaque debe ser mayor a 0");
            // En long: con cantidades enormes la suma en int desborda y terminaba en un 500
            if (request.Bultos.Sum(b => (long)Math.Max(b.Cantidad, 0)) > BultoExpedicion.MaxBultos)
                ModelState.AddModelError("Bultos", $"{prefijo}No se pueden cargar más de {BultoExpedicion.MaxBultos} bultos");
        }

        /// <summary>Lo que se guarda: tipos de empaque tal como figuran en la lista, transporte recortado y kg con 2 decimales.</summary>
        private static void Normalizar(EnvioExpedicionRequest request)
        {
            request.Bultos = request.Bultos
                .Select(b => new BultoExpedicion
                {
                    TipoEmpaque = BultoExpedicion.TiposEmpaque.First(t => string.Equals(t, b.TipoEmpaque?.Trim(), StringComparison.OrdinalIgnoreCase)),
                    Cantidad = b.Cantidad
                })
                .ToList();
            request.CodTransporte = string.IsNullOrWhiteSpace(request.CodTransporte) ? null : request.CodTransporte.Trim();
            request.PesoTotalKg = PesoRedondeado(request.PesoTotalKg);
        }

        /// <summary>El request (ya normalizado) cambia transporte, dirección, kg o bultos de la orden guardada.</summary>
        private static bool CambianDatos(EnvioExpedicion actual, EnvioExpedicionRequest request) =>
            !string.Equals(actual.CodTransporte?.Trim(), request.CodTransporte?.Trim(), StringComparison.OrdinalIgnoreCase)
            || !string.Equals(actual.DireccionEntrega?.Trim(), request.DireccionEntrega?.Trim(), StringComparison.Ordinal)
            || actual.PesoTotalKg != request.PesoTotalKg
            || !actual.DetalleBultos.Select(b => (Tipo: b.TipoEmpaque?.Trim().ToUpperInvariant(), b.Cantidad))
                     .SequenceEqual(request.Bultos.Select(b => (Tipo: b.TipoEmpaque?.Trim().ToUpperInvariant(), b.Cantidad)));

        private static decimal? PesoRedondeado(decimal? kg) =>
            kg == null ? null : Math.Round(kg.Value, 2, MidpointRounding.AwayFromZero);

        private static Dictionary<string, string[]> Error(string clave, string mensaje) => new() { [clave] = new[] { mensaje } };

        /// <summary>
        /// La orden (coincidencia exacta del número) con sus bultos, o null si no está en la fase indicada (o en ninguna de las
        /// dos con fase null).
        /// </summary>
        private static EnvioExpedicion ObtenerEnvio(DA_ExpedicionEnvios da, string orden, int? fase)
        {
            if (string.IsNullOrWhiteSpace(orden))
                return null;

            EnvioExpedicion envio;
            using (DataTable dt = da.ObtenerEnvios(fase, null, null, orden.Trim(), null, null))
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

            // Pedidos de la misma caja: OC para las etiquetas y fase para la guía (si el F y el X están en fases distintas, la mayor)
            foreach (var agregado in envio.Agregados)
            {
                using DataTable dt = da.ObtenerEnvios(null, null, null, agregado.Orden, null, null);
                var row = dt.Rows.Cast<DataRow>()
                    .Where(r => string.Equals(r["Orden"].ToString(), agregado.Orden, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(r => Convert.ToInt32(r["Fase"]))
                    .FirstOrDefault();
                if (row == null)
                    continue;   // ya no está preparado ni facturado: Fase 0
                agregado.OrdenCompra = Texto(row, "OrdenCompra");
                agregado.Fecha = Fecha(row, "Fecha");
                agregado.Fase = Convert.ToInt32(row["Fase"]);
            }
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
            Bultos = row["Bultos"] == DBNull.Value ? 0 : Convert.ToInt32(row["Bultos"]),
            DatosGuardados = row["DatosGuardados"] != DBNull.Value && Convert.ToBoolean(row["DatosGuardados"]),
            EtiquetasUsuario = Texto(row, "EtiquetasUsuario"),
            EtiquetasFecha = Fecha(row, "EtiquetasFecha"),
            EtiquetasBultos = row["EtiquetasBultos"] == DBNull.Value ? null : Convert.ToInt32(row["EtiquetasBultos"]),
            IdGuia = Entero(row, "IdGuia"),
            GuiaNumero = Entero(row, "GuiaNumero"),
            GuiaUsuario = Texto(row, "GuiaUsuario"),
            GuiaFecha = Fecha(row, "GuiaFecha"),
            OrdenPrincipal = Texto(row, "OrdenPrincipal"),
            Agregados = (Texto(row, "Agregados") ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(o => new PedidoAgregado { Orden = o })
                .ToList()
        };

        private static string Texto(DataRow row, string columna) =>
            row.Table.Columns.Contains(columna) && row[columna] != DBNull.Value ? row[columna].ToString() : null;

        private static DateTime? Fecha(DataRow row, string columna) =>
            row.Table.Columns.Contains(columna) && row[columna] != DBNull.Value ? Convert.ToDateTime(row[columna]) : null;

        private static int? Entero(DataRow row, string columna) =>
            row.Table.Columns.Contains(columna) && row[columna] != DBNull.Value ? Convert.ToInt32(row[columna]) : null;
    }
}
