using GAPPLE.Client.Entities;
using GAPPLE.Server.Data;
using GAPPLE.Shared.Model;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using RestSharp;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Net;
using System.Text.Json;
using GAPPLE.Shared.Enums;

namespace GAPPLE.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OrdenesController : ControllerBase
    {
        private IConfiguration Configuration { get; }
        private Usuario Usuario { get; }

        public OrdenesController(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        [HttpGet("lista")]
        public List<Orden> GetOrdenes(string desdeStr, string hastaStr, int? idPedido, string codOrden, bool? presupuesto, string razonSocial,
                                        string linea, string zona, int? idEstado, string codTango, int idUsuario)
        {
            DateTime? desde = null, hasta = null;
            if (desdeStr != null && hastaStr != null)
            {
                desde = DateTime.Parse(WebUtility.UrlDecode(desdeStr));
                hasta = DateTime.Parse(WebUtility.UrlDecode(hastaStr));
            }
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<Orden> lstOrdenes = new();
            using (DataTable dt = daO.ObtenerOrdenes(desde, hasta, idPedido, codOrden, presupuesto, razonSocial, linea, zona, idEstado, codTango, idUsuario))
            {
                foreach (DataRow row in dt.Rows)
                {
                    Orden o = new()
                    {
                        Id = (int)row["IdPedido"],
                        CodigoOrden = row["CodigoOrden"].ToString()!,
                        Presupuesto = (bool)row["Presupuesto"],
                        Cliente = row["RazonSocial"].ToString(),
                        CodCliente = row["CodigoCliente"].ToString(),
                        Linea = row["Linea"].ToString(),
                        Creacion = (DateTime)row["AltaRegistro"],
                        Zona = row["Zona"].ToString(),
                        ZonaDescripcion = row["DescripcionZona"].ToString(),
                        IdEstado = int.Parse(row["IdEstado"].ToString()!),
                        DescripcionEstado = row["DescripcionEstado"].ToString(),
                        NumeroFactura = row["NumFactura"].ToString(),
                        Unidades = (int)row["CantidadLineas"],
                        CodListaPrecio = row["IdListaDePrecio"].ToString()!,
                        Transporte = row["DescripcionTransporte"].ToString(),
                        CodTransporte = row["CodigoTransporte"].ToString(),
                        AprobadoContaduria = bool.Parse(row["AprobadoContaduria"].ToString()),
                        AprobadoVentas = bool.Parse(row["AprobadoVentas"].ToString()),
                        AprobadoFinanzas = bool.Parse(row["AprobadoContaduria"].ToString()),
                        Usuario = row["AltaUsuario"].ToString()
                    };
                    o.ImporteTotal = LeerDecimal(row, "ImporteTotal");
                    o.CantidadProbadores = LeerEntero(row, "CantidadProbadores");
                    if (row["NroPedidoTango"] != DBNull.Value) o.NROTANGO = row["NroPedidoTango"].ToString();
                    if (row["Observaciones"] != DBNull.Value) o.Notas = row["Observaciones"].ToString();
                    if (row["ObservacionesZentra"] != DBNull.Value) o.ObservacionesZentra = row["ObservacionesZentra"].ToString();
                    if (row["ObservacionesCancelacion"] != DBNull.Value) o.ObservacionesCancelacion = row["ObservacionesCancelacion"].ToString();
                    if (row["CodigoTangoNormal"] != DBNull.Value) o.CodigoTangoNormal = row["CodigoTangoNormal"].ToString();
                    if (row["CodigoTangoObsequio"] != DBNull.Value) o.CodigoTangoObsequio = row["CodigoTangoObsequio"].ToString();
                    if (row["CodigoTangoProbador"] != DBNull.Value) o.CodigoTangoProbador = row["CodigoTangoProbador"].ToString();

                    lstOrdenes.Add(o);
                }
            }
            return lstOrdenes;
        }

        [HttpGet("listaconpendientes")]
        public List<Orden> GetOrdenesConPendientes(string? desdeStr, string? hastaStr, int idUsuario)
        {
            DateTime? desde = null, hasta = null;
            if (desdeStr != null && hastaStr != null)
            {
                desde = DateTime.Parse(WebUtility.UrlDecode(desdeStr));
                hasta = DateTime.Parse(WebUtility.UrlDecode(hastaStr));
            }
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<Orden> lstOrdenes = new();
            using (DataTable dt = daO.ObtenerOrdenesConPendientes(desde, hasta, idUsuario))
            {
                foreach (DataRow row in dt.Rows)
                {
                    Orden o = new()
                    {
                        Id = (int)row["IdPedido"],
                        CodigoOrden = row["CodigoOrden"].ToString()!,
                        Presupuesto = (bool)row["Presupuesto"],
                        CodCliente = row["CodigoCliente"].ToString(),
                        Cliente = row["RazonSocial"].ToString(),
                        Linea = row["Linea"].ToString(),
                        Creacion = (DateTime)row["AltaRegistro"],
                        NumeroFactura = row["NumFactura"].ToString(),
                        Unidades = (int)row["CantidadLineas"]
                    };
                    if (row["NroPedidoTango"] != DBNull.Value) o.NROTANGO = row["NroPedidoTango"].ToString();
                    if (row["FechaAprobacion"] != DBNull.Value) o.FechaEntrega = DateTime.Parse(row["FechaAprobacion"].ToString());
                    lstOrdenes.Add(o);
                }
            }
            return lstOrdenes;
        }

        [HttpGet]
        public Orden GetOrden(string? codOrden, bool conDetalle, int? idPedido = null, SqlTransaction trans = null)
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            Orden? orden = null;
            using (DataTable dt = daO.ObtenerOrden(codOrden, idPedido, trans))
            {
                if (dt.Rows.Count > 0)
                {
                    var row = dt.Rows[0];
                    orden = new()
                    {
                        Id = (int)row["IdPedido"],
                        CodigoOrden = row["CodigoOrden"].ToString()!,
                        Presupuesto = (bool)row["Presupuesto"],
                        Cliente = row["RazonSocial"].ToString(),
                        CodListaPrecio = row["IdListaDePrecio"].ToString()!,
                        CodCliente = row["CodigoCliente"].ToString(),
                        CUITCliente = row["CUIT"].ToString(),
                        DomicilioCliente = row["DomicilioCliente"].ToString(),
                        CondicionVenta = row["CondicionVenta"].ToString(),
                        Entrega = row["EntregarEn"].ToString(),
                        Notas = row["Observaciones"].ToString(),
                        Linea = row["Linea"].ToString(),
                        Creacion = DateTime.Parse(row["AltaRegistro"].ToString()!),
                        Zona = row["Zona"].ToString(),
                        ZonaDescripcion = row["DescripcionZona"].ToString(),
                        IdEstado = (int)row["IdEstado"],
                        DescripcionEstado = row["DescripcionEstado"].ToString(),
                        NROTANGO = row["NroPedidoTango"].ToString(),
                        NumeroFactura = row["NumFactura"].ToString(),
                        Usuario = row["AltaUsuario"].ToString()
                    };
                    if (row["Ofertas"] != DBNull.Value)
                    {
                        orden.Ofertas = row["Ofertas"].ToString()
                            .Split(',')
                            .Select(x => int.TryParse(x.Trim(), out int num) ? num : 0) // Valores inválidos serán 0
                            .ToList();
                    }
                    if (row["ObservacionesZentra"] != DBNull.Value) orden.ObservacionesZentra = row["ObservacionesZentra"].ToString();
                    if (row["FechaEntrega"] != DBNull.Value) orden.FechaEntrega = DateTime.Parse(row["FechaEntrega"].ToString());
                    if (row["GVA_CONDVENTA"] != DBNull.Value) orden.ID_GVA01 = int.Parse(row["GVA_CONDVENTA"].ToString());
                    if (row["GVA_LISTAPRECIO"] != DBNull.Value) orden.ID_GVA10 = int.Parse(row["GVA_LISTAPRECIO"].ToString());
                    if (row["GVA_CLIENTE"] != DBNull.Value) orden.ID_GVA14 = int.Parse(row["GVA_CLIENTE"].ToString());
                    if (row["GVA_VENDEDOR"] != DBNull.Value) orden.ID_GVA23 = int.Parse(row["GVA_VENDEDOR"].ToString());
                    if (row["GVA_TRANSPORTE"] != DBNull.Value) orden.ID_GVA24 = int.Parse(row["GVA_TRANSPORTE"].ToString());
                    else orden.ID_GVA24 = 8;
                    if (row["CodTransporte"] != DBNull.Value) orden.CodTransporte = row["CodTransporte"].ToString();
                    if (row["DescripcionTransporte"] != DBNull.Value) orden.Transporte = row["DescripcionTransporte"].ToString();
                }
                if (orden != null)
                {
                    using (DataTable dt2 = daO.ObtenerOrden(codOrden.StartsWith("X-") ? "F" + codOrden.Substring(1) : "X" + codOrden.Substring(1), idPedido, trans))
                    {
                        if (dt2.Rows.Count > 0)
                        {
                            var row = dt2.Rows[0];
                            if (row["IdEstado"].ToString() == "1")
                                orden.TieneOrdenDoble = dt2.Rows.Count > 0;
                        }
                    }
                }
            }

            if (orden != null && conDetalle)
            {
                using (DataTable dt = daO.ObtenerOrdenDetalle(orden.CodigoOrden))
                {
                    if (dt.Rows.Count > 0) //siempre deberia tener pero por las dudas
                    {
                        orden.Detalle = new();
                        foreach (DataRow dr in dt.Rows)
                        {
                            OrdenDetalle detalle = new()
                            {
                                Id = orden.Id,
                                NumeroLinea = (int)dr["NLinea"],
                                Descuento = (decimal)dr["descuento"],
                                IdProducto = (int)dr["IdProducto"],
                                CodProducto = dr["CodProducto"].ToString(),
                                Descripcion = dr["Descripcion"].ToString(),
                                Cantidad = (int)dr["Cantidad"],
                                CantidadAprobada = (int)dr["CantidadAprobada"]
                            };
                            if (dr["precio"] != DBNull.Value) detalle.Precio = (decimal)dr["Precio"];
                            if (dr["CantidadProbador"] != DBNull.Value) detalle.CantidadProbador = int.Parse(dr["CantidadProbador"].ToString());
                            detalle.Probador = detalle.CantidadProbador > 0;
                            if (dr["CantidadProbadorAprobada"] != DBNull.Value) detalle.CantidadProbadorAprobada = int.Parse(dr["CantidadProbadorAprobada"].ToString());
                            if (dr["CantidadObsequios"] != DBNull.Value) detalle.CantidadObsequio = int.Parse(dr["CantidadObsequios"].ToString());
                            if (dr["CantidadObsequiosAprobados"] != DBNull.Value) detalle.CantidadObsequioAprobada = int.Parse(dr["CantidadObsequiosAprobados"].ToString());
                            if (dr["ID_STA"] != DBNull.Value) detalle.ID_STA11 = int.Parse(dr["ID_STA"].ToString());
                            orden.Detalle.Add(detalle);
                        }
                    }
                }
            }

            return orden;
        }

        [HttpGet("ordenconpendiente/{codOrden}")]
        public List<OrdenDetalle> GetOrdenConPendienteDetalle(string? codOrden)
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<OrdenDetalle> orden = new();
            using (DataTable dt = daO.ObtenerOrdenConPendienteDetalle(codOrden))
            {
                if (dt.Rows.Count > 0) //siempre deberia tener pero por las dudas
                {
                    foreach (DataRow dr in dt.Rows)
                    {
                        OrdenDetalle detalle = new()
                        {
                            CodProducto = dr["CodProducto"].ToString(),
                            Cantidad = (int)dr["Cantidad"],
                            CantidadAprobada = (int)dr["CantidadAprobada"],
                        };
                        orden.Add(detalle);
                    }
                }
            }

            return orden;
        }

        [HttpGet("transportes")]
        public List<Transporte> GetTransportes()
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<Transporte> transportes = new List<Transporte>();
            using (DataTable dt = daO.ObtenerTransportes())
            {
                foreach (DataRow row in dt.Rows)
                {
                    Transporte transporte = new Transporte();

                    transporte.CodigoTango = row["CodigoTango"].ToString()!;
                    transporte.Descripcion = row["Descripcion"].ToString()!;
                    transporte.CUIT = row["CUIT"].ToString()!;
                    transportes.Add(transporte);
                }
                return transportes;
            }
        }

        [HttpGet("ordenDashboard")]
        public List<OrdenDashboard> GetOrdenesDashboard(int idUsuario)
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<OrdenDashboard> oDashs = new List<OrdenDashboard>();
            using (DataTable dt = daO.ObtenerOrdenesDashboard(idUsuario))
            {
                foreach (DataRow row in dt.Rows)
                {
                    OrdenDashboard oDash = new OrdenDashboard();
                    oDash.CodigoOrden = row["CodigoOrden"].ToString()!;
                    if (row["AltaRegistro"] != DBNull.Value) oDash.AltaRegistro = DateTime.Parse(row["AltaRegistro"].ToString()!);
                    if (row["FechaAprobacion"] != DBNull.Value) oDash.FechaAprobacion = DateTime.Parse(row["FechaAprobacion"].ToString()!);
                    oDashs.Add(oDash);
                }
                return oDashs;
            }
        }

        [HttpGet("condicionesdeventa")]
        public List<CondicionDeVenta> GetCondicionesDeVenta()
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<CondicionDeVenta> Condiciones = new List<CondicionDeVenta>();
            using (DataTable dt = daO.ObtenerCondicionesDeVenta())
            {
                foreach (DataRow row in dt.Rows)
                {
                    CondicionDeVenta condicion = new CondicionDeVenta();
                    condicion.CodigoTango = row["CodigoTango"].ToString()!;
                    condicion.Descripcion = row["Descripcion"].ToString()!;
                    Condiciones.Add(condicion);
                }
                return Condiciones;
            }
        }

        [HttpGet("listasdeprecio")]
        public List<ListaDePrecios> GetListasDePrecio()
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<ListaDePrecios> listas = new List<ListaDePrecios>();
            using (DataTable dt = daO.ObtenerListasDePrecio())
            {
                foreach (DataRow row in dt.Rows)
                {
                    ListaDePrecios lista = new ListaDePrecios();
                    lista.IdLista = Convert.ToInt32(row["IdLista"]);
                    lista.CodigoTango = row["CodLista"].ToString()!;
                    lista.Descripcion = row["Descripcion"].ToString()!;
                    listas.Add(lista);
                }
                return listas;
            }
        }

        [HttpGet("zonas")]
        public List<Zonas> GetZonas()
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            List<Zonas> zonas = new List<Zonas>();
            using (DataTable dt = daO.ObtenerZonas())
            {
                foreach (DataRow row in dt.Rows)
                {
                    Zonas zona = new Zonas();
                    zona.CodigoTango = row["CodigoTango"].ToString()!;
                    zona.Descripcion = row["Descripcion"].ToString()!;
                    zonas.Add(zona);
                }
                return zonas;
            }
        }

        /// <summary>
        /// Genera el .xlsx de la grilla de órdenes con las filas y columnas que el usuario tiene
        /// filtradas/visibles en pantalla (las arma el cliente).
        /// </summary>
        [HttpPost("excel")]
        public IActionResult ExportarExcel(GAPPLE.Shared.Requests.ExportarGrillaRequest request)
        {
            try
            {
                if (request?.Columnas == null || request.Columnas.Count == 0)
                    return BadRequest("No hay columnas visibles para exportar");

                var archivo = GAPPLE.Server.Helpers.ExcelGrilla.Generar(request);
                return File(archivo, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPost]
        public IActionResult PostPedido(Orden pedido)
        {
            SqlTransaction? trans = null;
            try
            {
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
                using (SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection")))
                {
                    cnn.Open();
                    trans = cnn.BeginTransaction();
                    pedido.CodigoOrden = daO.ObtenerCodigoOrden().ToString().PadLeft(8, '0');

                    if (pedido.Factura)
                    {
                        daO.PersistirPedidoCabecera("F-" + pedido.CodigoOrden, pedido.Linea!, pedido.CodCliente!, pedido.Detalle!.Sum(x => x.Cantidad), (int)pedido.IdEstado!,
                                                            pedido.Zona!, pedido.CodListaPrecio, pedido.Factura, false,
                                                            pedido.CodTransporte! == null ? "01" : pedido.CodTransporte, pedido.CondicionVenta!, pedido.Entrega!,
                                                            pedido.Notas!, pedido.FechaEntrega != null ? pedido.FechaEntrega!.Value : null, string.Join(",", pedido.Ofertas), pedido.Usuario, pedido.ObservacionesZentra, trans);
                        int numLinea = 0;
                        foreach (var item in pedido.Detalle!)
                        {
                            numLinea++;
                            daO.PersistirPedidoDetalle("F-" + pedido.CodigoOrden, numLinea, item.CodProducto!, item.Cantidad, item.CantidadProbador, item.CantidadObsequio, item.Descuento, trans);
                            item.CantidadProbador = 0;
                            item.CantidadObsequio = 0;
                        }
                    }

                    if (pedido.Presupuesto)
                    {
                        daO.PersistirPedidoCabecera("X-" + pedido.CodigoOrden, pedido.Linea!, pedido.CodCliente!, pedido.Detalle!.Sum(x => x.Cantidad), (int)pedido.IdEstado!,
                                                                pedido.Zona!, pedido.CodListaPrecio, false, pedido.Presupuesto,
                                                                pedido.CodTransporte! == null ? "01" : pedido.CodTransporte, pedido.CondicionVenta!, pedido.Entrega!,
                                                                pedido.Notas!, pedido.FechaEntrega != null ? pedido.FechaEntrega!.Value : null, string.Join(",", pedido.Ofertas), pedido.Usuario, pedido.ObservacionesZentra, trans);
                        int numLinea = 0;
                        foreach (var item in pedido.Detalle!)
                        {
                            numLinea++;
                            daO.PersistirPedidoDetalle("X-" + pedido.CodigoOrden, numLinea, item.CodProducto!, item.Cantidad, item.CantidadProbador, item.CantidadObsequio, item.Descuento, trans);
                        }
                    }

                    trans.Commit();
                    cnn.Close();
                }

                return Ok(pedido);
            }
            catch (Exception ex)
            {
                if (trans != null && trans.Connection != null)
                    trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPut]
        public IActionResult PutPedido(Orden pedido)
        {
            SqlTransaction? trans = null;
            try
            {
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
                using (SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection")))
                {
                    cnn.Open();
                    trans = cnn.BeginTransaction();

                    string codOrdenAux = null;

                    if (pedido.Factura)
                    {
                        if (pedido.CodigoOrdenOriginal.Contains("X")) codOrdenAux = "F" + pedido.CodigoOrdenOriginal.Substring(1);
                        daO.UpdatePedidoCabecera(pedido.CodigoOrdenOriginal, pedido.Linea!, pedido.CodCliente!, pedido.Detalle!.Sum(x => x.Cantidad), (int)pedido.IdEstado!,
                                                            pedido.Zona!, pedido.CodListaPrecio, pedido.Factura, false,
                                                            pedido.CodTransporte!, pedido.CondicionVenta!, pedido.Entrega!,
                                                            pedido.Notas!, pedido.FechaEntrega != null ? pedido.FechaEntrega!.Value : null, pedido.Usuario, pedido.ObservacionesZentra, codOrdenAux, trans);
                    }
                    else
                    {
                        if (pedido.CodigoOrdenOriginal.Contains("F")) codOrdenAux = "X" + pedido.CodigoOrdenOriginal.Substring(1);
                        daO.UpdatePedidoCabecera(pedido.CodigoOrdenOriginal, pedido.Linea!, pedido.CodCliente!, pedido.Detalle!.Sum(x => x.Cantidad), (int)pedido.IdEstado!,
                                                            pedido.Zona!, pedido.CodListaPrecio, false, pedido.Presupuesto,
                                                            pedido.CodTransporte!, pedido.CondicionVenta!, pedido.Entrega!,
                                                            pedido.Notas!, pedido.FechaEntrega != null ? pedido.FechaEntrega!.Value : null, pedido.Usuario, pedido.ObservacionesZentra, codOrdenAux, trans);
                    }

                    daO.EliminarPedidoDetalle(pedido.CodigoOrden, trans);
                    int numLinea = 0;
                    foreach (var item in pedido.Detalle!)
                    {
                        numLinea++;
                        daO.PersistirPedidoDetalle(codOrdenAux != null ? codOrdenAux : pedido.CodigoOrden, numLinea, item.CodProducto!, item.Cantidad,
                                                    item.Probador ? item.CantidadProbador : 0, item.CantidadObsequio, item.Descuento, trans);
                        item.CantidadProbador = 0;
                    }

                    trans.Commit();
                    cnn.Close();
                }

                return Ok(pedido);
            }
            catch (Exception ex)
            {
                if (trans != null && trans.Connection != null)
                    trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        /// <summary>
        /// SCRUM-130: un acuerdo activo y vigente del cliente (de la linea del pedido, o sin linea) solo aplica
        /// si el importe del pedido alcanza su monto a alcanzar. Los acuerdos sin monto aplican siempre.
        /// </summary>
        private void EvaluarAcuerdos(OrdenDTO pedido, decimal importePedido)
        {
            var acuerdos = new AcuerdosController(Configuration)
                .ObtenerAcuerdos(new() { CodCliente = pedido.CodigoCliente, IdEstado = AcuerdosEstadoEnum.Activo })
                .Where(x => x.CodigoCliente == pedido.CodigoCliente) // el filtro por codigo es LIKE
                .SelectMany(x => x.Acuerdos)
                .Where(a => a.Vigente && (string.IsNullOrEmpty(a.Linea) || a.Linea == pedido.Linea))
                .ToList();

            if (!acuerdos.Any())
                return;

            var ar = new System.Globalization.CultureInfo("es-AR");
            var alcanzados = acuerdos.Where(a => a.MontoAAlcanzar == null || importePedido >= a.MontoAAlcanzar).ToList();
            var noAlcanzados = acuerdos.Except(alcanzados).ToList();

            pedido.TieneAcuerdoActivo = alcanzados.Any();

            var lineas = new List<string>();
            if (alcanzados.Any())
                lineas.Add("El pedido alcanza el monto del acuerdo, revisar si corresponde ingresarle un monto:");
            lineas.AddRange(alcanzados.Select(a => a.MontoAAlcanzar == null
                ? $"• {a.Condicion} (sin monto a alcanzar)"
                : $"• {a.Condicion}: pedido $ {importePedido.ToString("N2", ar)} / monto a alcanzar $ {a.MontoAAlcanzar.Value.ToString("N2", ar)}"));
            if (noAlcanzados.Any())
                lineas.Add("No alcanza el monto (no corresponde aplicar el acuerdo):");
            lineas.AddRange(noAlcanzados.Select(a =>
                $"• {a.Condicion}: pedido $ {importePedido.ToString("N2", ar)} / monto a alcanzar $ {a.MontoAAlcanzar!.Value.ToString("N2", ar)}"));

            pedido.MensajeAcuerdo = string.Join("\n", lineas);
        }

        [HttpPut("aprobacion/{idUsuario:int}")]
        public IActionResult PutPedidoAprobacion(int idUsuario, [FromBody] OrdenDTO pedido)
        {
            SqlTransaction trans = null;
            try
            {
                IEnumerable<Orden> pedidos;
                using (SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection")))
                {

                    DA_Ordenes daO = new(cnn.ConnectionString);
                    pedidos = GetOrdenes(null, null, null, "%" + pedido.CodigoOrden.Substring(2) + "%", null, null, null, null, null, null, idUsuario).AsEnumerable();
                    var pedidosPendientes = pedidos.Where(x => x.IdEstado == 1).ToList();
                    bool aprueba = pedido.AprobadoContaduria && pedido.AprobadoFinanzas && pedido.AprobadoVentas;

                    // SCRUM-167: ajustes hechos en Expedición antes de una reversión. Se leen antes de abrir
                    // la transacción (usan conexiones propias) y se re-aplican después de pasar a APROBADO,
                    // para que el recálculo de pendientes de la aprobación no los pise.
                    var ajustes = aprueba
                        ? pedidosPendientes.ToDictionary(x => x.Id, x => ObtenerAjustesExpedicion(daO, x.CodigoOrden))
                        : new Dictionary<int, AjustesExpedicionOrden>();

                    cnn.Open();
                    trans = cnn.BeginTransaction();
                    foreach (var p in pedidosPendientes)
                    {
                        daO.PersistirPedidoAprobacion(p.Id, pedido.AprobadoFinanzas, pedido.AprobadoVentas, pedido.AprobadoContaduria, pedido.Usuario, trans);

                        if (aprueba)
                        {
                            pedido.IdEstado = 3;
                            pedido.DescripcionEstado = "APROBADO";
                            daO.PersistirPedidoEstado(p.Id.ToString(), (int)pedido.IdEstado, pedido.Usuario, trans);
                            AplicarAjustesExpedicion(daO, p.CodigoOrden, ajustes[p.Id], trans);
                        }
                    }

                    trans.Commit();
                    cnn.Close();
                }
                // Importe de la orden completa (pedido F y X), sin los cancelados
                decimal importePedido = pedidos.Where(x => x.IdEstado != 2 && x.CodigoOrden.Substring(2) == pedido.CodigoOrden.Substring(2))
                                               .Sum(x => x.ImporteTotal ?? 0);
                EvaluarAcuerdos(pedido, importePedido);
                return Ok(pedido);
            }
            catch (Exception ex)
            {
                if (trans != null && trans.Connection != null)
                    trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPut("tango/obsequios")]
        public IActionResult PasarATangoObsequios(OrdenDTO pedido)
        {
            try
            {
                var response = PostTangoObsequios(pedido, null);
                if (!response.IsOk)
                {
                    if (response.Message != null)
                        return BadRequest(response.Message);
                    else
                        throw new Exception();
                }
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPut("tango/probadores")]
        public IActionResult PasarATangoProbadores(OrdenDTO pedido)
        {
            try
            {
                var response = PostTangoProbadores(pedido, null);
                if (!response.IsOk)
                {
                    if (response.Message != null)
                        return BadRequest(response.Message);
                    else
                        throw new Exception();
                }
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPut("tango")]
        public IActionResult PasarATango(OrdenDTO pedido)
        {
            SqlTransaction? trans = null;
            try
            {
                SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection"));
                DA_Ordenes daO = new(cnn.ConnectionString);
                cnn.Open();
                trans = cnn.BeginTransaction();

                var response = PostTango(pedido, trans);
                if (!response.IsOk)
                {
                    if (response.Message != null)
                        return BadRequest(response.Message);
                    else
                        throw new Exception();
                }
                else
                {
                    pedido.IdEstado = 5;
                    pedido.DescripcionEstado = "EN TANGO";
                    daO.PersistirPedidoEstado(pedido.Id.ToString(), (int)pedido.IdEstado, pedido.Usuario, trans);
                    daO.PersistirPedidoTango(pedido.CodigoOrden, response.Message, trans);
                    if (!string.IsNullOrEmpty(response.Message))
                        daO.PersistirPedidoTangoZentra(pedido.CodigoOrden, response.Message, "N", trans);
                }

                if (ModelState.ErrorCount > 0)
                {
                    trans.Rollback();
                    cnn.Close();
                    return BadRequest(ModelState);
                }
                else
                {
                    trans.Commit();
                    cnn.Close();
                    cnn.Open();
                    trans = cnn.BeginTransaction();
                    PostTangoProbadores(pedido, trans);
                    PostTangoObsequios(pedido, trans);
                    trans.Commit();
                    cnn.Close();
                    return Ok(pedido);
                }
            }
            catch (Exception ex)
            {
                if (trans != null && trans.Connection != null)
                    trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        private Response PostTango(OrdenDTO orden, SqlTransaction trans)
        {
            var options = new RestClientOptions("http://192.168.10.10:17000/Api")
            {
                ThrowOnAnyError = true,
                MaxTimeout = 300000
            };
            RestClient restClient = new RestClient(options);

            restClient.AddDefaultHeader("ApiAuthorization", "35639960-b67a-41f0-bb7b-b38b1355ff0d");
            restClient.AddDefaultHeader("Company", "7");

            RestRequest request = new RestRequest("Create?process=19845", Method.Post);

            PedidoDTO pedido = new PedidoDTO();

            Orden ordenFull = GetOrden(orden.CodigoOrden, true, null, trans)!;

            if (!ordenFull.Detalle.Any())
                return new(HttpStatusCode.BadRequest, "La orden debe poseer al menos 1 producto");

            if (!ordenFull.Detalle.Exists(x => x.CantidadAprobada > 0))
            {
                if (!ordenFull.Detalle.Exists(x => x.CantidadProbadorAprobada > 0))
                {
                    return new(HttpStatusCode.OK, string.Empty);
                }
                else
                {
                    return new(HttpStatusCode.OK, string.Empty);
                }
            }

            pedido.NRO_ORDEN_COMPRA = ordenFull.Id.ToString();
            pedido.FECHA_ORDEN_COMPRA = orden.Creacion.Value.AddDays(-1);
            pedido.ID_GVA43_TALON_PED = ordenFull.Presupuesto ? 23 : 26;
            pedido.ESTADO = 2;
            pedido.ES_CLIENTE_HABITUAL = true;
            pedido.ID_GVA01 = ordenFull.ID_GVA01;
            pedido.ID_GVA14 = ordenFull.ID_GVA14;
            pedido.ID_GVA24 = ordenFull.ID_GVA24;
            pedido.ID_GVA10 = ordenFull.ID_GVA10;
            pedido.ID_GVA23 = ordenFull.ID_GVA23.HasValue ? ordenFull.ID_GVA23 : 1;
            pedido.ID_STA22 = 47;
            pedido.FECHA_PEDIDO = orden.Creacion.Value;
            pedido.FECHA_ENTREGA = orden.FechaEntrega != null ? orden.FechaEntrega.Value.AddDays(1) : null;
            pedido.ID_MONEDA = "1";
            pedido.COTIZACION = 1;
            pedido.ID_ASIENTO_MODELO_GV = "14";
            pedido.LEYENDA_1 = ordenFull.Entrega!;
            pedido.LEYENDA_2 = ordenFull.Notas!;

            pedido.RENGLON_DTO = new();
            foreach (var detalle in ordenFull.Detalle)
            {
                if (detalle.CantidadAprobada > 0)
                {
                    RenglonDTO renglonDTO = new();
                    renglonDTO.CANTIDAD_PEDIDA = detalle.CantidadAprobada;
                    renglonDTO.ID_STA11 = detalle.ID_STA11;
                    renglonDTO.PORCENTAJE_BONIFICACION = detalle.Descuento;
                    pedido.RENGLON_DTO.Add(renglonDTO);
                }
            }

            request.AddBody(pedido);

            var response = restClient.Execute(request);
            using JsonDocument doc = JsonDocument.Parse(response.Content);
            JsonElement root = doc.RootElement;
            if (response.IsSuccessStatusCode)
            {
                if (root.TryGetProperty("exceptionInfo", out var exceptionInfo) && exceptionInfo.ValueKind != JsonValueKind.Null)
                {
                    var messages = exceptionInfo.GetProperty("messages");
                    if (messages.ValueKind == JsonValueKind.Array && messages.GetArrayLength() > 0)
                    {
                        string? firstErrorMessage = messages[0].GetString();
                        return new(HttpStatusCode.BadRequest, firstErrorMessage);
                    }
                }

                if (root.TryGetProperty("savedId", out JsonElement savedIdElement) && savedIdElement.ValueKind == JsonValueKind.Number)
                {
                    int savedId = savedIdElement.GetInt32();
                    return new(HttpStatusCode.OK, savedId.ToString());
                }
            }
            else
            {
                return new(HttpStatusCode.BadRequest, "Error inesperado");
            }

            return new(HttpStatusCode.OK);
        }

        private Response PostTangoProbadores(OrdenDTO orden, SqlTransaction? trans)
        {
            SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection"));
            DA_Ordenes daO = new(cnn.ConnectionString);
            var options = new RestClientOptions("http://192.168.10.10:17000/Api")
            {
                ThrowOnAnyError = true,
                MaxTimeout = 300000
            };
            RestClient restClient = new RestClient(options);

            restClient.AddDefaultHeader("ApiAuthorization", "35639960-b67a-41f0-bb7b-b38b1355ff0d");
            restClient.AddDefaultHeader("Company", "7");

            RestRequest request = new RestRequest("Create?process=19845", Method.Post);

            PedidoDTO pedido = new PedidoDTO();

            Orden ordenFull = GetOrden(orden.CodigoOrden, true, null, trans)!;

            if (ordenFull.Detalle.Exists(x => x.Probador))
            {
                if (!ordenFull.Detalle.Any())
                    return new(HttpStatusCode.BadRequest, "La orden debe poseer al menos 1 producto");

                pedido.NRO_ORDEN_COMPRA = ordenFull.Id.ToString();
                pedido.FECHA_ORDEN_COMPRA = orden.Creacion.Value.AddDays(-1);
                pedido.ID_GVA43_TALON_PED = 35;
                pedido.ESTADO = 2;
                pedido.ES_CLIENTE_HABITUAL = true;
                pedido.ID_GVA01 = ordenFull.ID_GVA01;
                pedido.ID_GVA14 = ordenFull.ID_GVA14;
                pedido.ID_GVA24 = ordenFull.ID_GVA24;
                pedido.ID_GVA10 = ordenFull.ID_GVA10;
                pedido.ID_GVA23 = ordenFull.ID_GVA23.HasValue ? ordenFull.ID_GVA23 : 1;
                pedido.ID_STA22 = 47;
                pedido.FECHA_PEDIDO = orden.Creacion.Value;
                pedido.FECHA_ENTREGA = orden.FechaEntrega != null ? orden.FechaEntrega.Value.AddDays(1) : null;
                pedido.ID_MONEDA = "1";
                pedido.COTIZACION = 1;
                pedido.ID_ASIENTO_MODELO_GV = "14";
                pedido.LEYENDA_1 = "Probadores";
                pedido.LEYENDA_2 = ordenFull.Notas!;

                pedido.RENGLON_DTO = new();
                foreach (var detalle in ordenFull.Detalle)
                {
                    if (detalle.Probador && detalle.CantidadProbadorAprobada > 0)
                    {
                        RenglonDTO renglonDTO = new();
                        renglonDTO.CANTIDAD_PEDIDA = detalle.CantidadProbadorAprobada;
                        renglonDTO.ID_STA11 = detalle.ID_STA11;
                        renglonDTO.PORCENTAJE_BONIFICACION = 100;
                        pedido.RENGLON_DTO.Add(renglonDTO);
                    }
                }

                request.AddBody(pedido);

                var response = restClient.Execute(request);
                using JsonDocument doc = JsonDocument.Parse(response.Content);
                JsonElement root = doc.RootElement;
                if (response.IsSuccessStatusCode)
                {
                    if (root.TryGetProperty("exceptionInfo", out var exceptionInfo) && exceptionInfo.ValueKind != JsonValueKind.Null)
                    {
                        var messages = exceptionInfo.GetProperty("messages");
                        if (messages.ValueKind == JsonValueKind.Array && messages.GetArrayLength() > 0)
                        {
                            string? firstErrorMessage = messages[0].GetString();
                            return new(HttpStatusCode.BadRequest, firstErrorMessage);
                        }
                    }

                    if (root.TryGetProperty("savedId", out JsonElement savedIdElement) && savedIdElement.ValueKind == JsonValueKind.Number)
                    {
                        int savedId = savedIdElement.GetInt32();
                        daO.PersistirPedidoTangoZentra(orden.CodigoOrden, savedId.ToString(), "P", trans);
                        return new(HttpStatusCode.OK, savedId.ToString());
                    }
                }
                else
                {
                    return new(HttpStatusCode.BadRequest, "Error inesperado");
                }
            }

            return new(HttpStatusCode.OK);
        }

        private Response PostTangoObsequios(OrdenDTO orden, SqlTransaction? trans)
        {
            SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection"));
            DA_Ordenes daO = new(cnn.ConnectionString);
            var options = new RestClientOptions("http://192.168.10.10:17000/Api")
            {
                ThrowOnAnyError = true,
                MaxTimeout = 300000
            };
            RestClient restClient = new RestClient(options);

            restClient.AddDefaultHeader("ApiAuthorization", "35639960-b67a-41f0-bb7b-b38b1355ff0d");
            restClient.AddDefaultHeader("Company", "7");

            RestRequest request = new RestRequest("Create?process=19845", Method.Post);

            PedidoDTO pedido = new PedidoDTO();

            Orden ordenFull = GetOrden(orden.CodigoOrden, true, null, trans)!;

            if (ordenFull.Detalle.Exists(x => x.CantidadObsequioAprobada > 0))
            {
                if (!ordenFull.Detalle.Any())
                    return new(HttpStatusCode.BadRequest, "La orden debe poseer al menos 1 producto");

                pedido.NRO_ORDEN_COMPRA = ordenFull.Id.ToString();
                pedido.FECHA_ORDEN_COMPRA = orden.Creacion.Value.AddDays(-1);
                pedido.ID_GVA43_TALON_PED = 35;
                pedido.ESTADO = 2;
                pedido.ES_CLIENTE_HABITUAL = true;
                pedido.ID_GVA01 = ordenFull.ID_GVA01;
                pedido.ID_GVA14 = ordenFull.ID_GVA14;
                pedido.ID_GVA24 = ordenFull.ID_GVA24;
                pedido.ID_GVA10 = ordenFull.ID_GVA10;
                pedido.ID_GVA23 = ordenFull.ID_GVA23.HasValue ? ordenFull.ID_GVA23 : 1;
                pedido.ID_STA22 = 47;
                pedido.FECHA_PEDIDO = orden.Creacion.Value;
                pedido.FECHA_ENTREGA = orden.FechaEntrega != null ? orden.FechaEntrega.Value.AddDays(1) : null;
                pedido.ID_MONEDA = "1";
                pedido.COTIZACION = 1;
                pedido.ID_ASIENTO_MODELO_GV = "14";
                pedido.LEYENDA_1 = "Obsequios";
                pedido.LEYENDA_2 = ordenFull.Notas!;

                pedido.RENGLON_DTO = new();
                foreach (var detalle in ordenFull.Detalle)
                {
                    if (detalle.CantidadObsequioAprobada > 0)
                    {
                        RenglonDTO renglonDTO = new();
                        renglonDTO.CANTIDAD_PEDIDA = detalle.CantidadObsequioAprobada;
                        renglonDTO.ID_STA11 = detalle.ID_STA11;
                        renglonDTO.PORCENTAJE_BONIFICACION = 100;
                        pedido.RENGLON_DTO.Add(renglonDTO);
                    }
                }

                request.AddBody(pedido);

                var response = restClient.Execute(request);
                using JsonDocument doc = JsonDocument.Parse(response.Content);
                JsonElement root = doc.RootElement;
                if (response.IsSuccessStatusCode)
                {
                    if (root.TryGetProperty("exceptionInfo", out var exceptionInfo) && exceptionInfo.ValueKind != JsonValueKind.Null)
                    {
                        var messages = exceptionInfo.GetProperty("messages");
                        if (messages.ValueKind == JsonValueKind.Array && messages.GetArrayLength() > 0)
                        {
                            string? firstErrorMessage = messages[0].GetString();
                            return new(HttpStatusCode.BadRequest, firstErrorMessage);
                        }
                    }

                    if (root.TryGetProperty("savedId", out JsonElement savedIdElement) && savedIdElement.ValueKind == JsonValueKind.Number)
                    {
                        int savedId = savedIdElement.GetInt32();
                        daO.PersistirPedidoTangoZentra(orden.CodigoOrden, savedId.ToString(), "O", trans);
                        return new(HttpStatusCode.OK, savedId.ToString());
                    }
                }
                else
                {
                    return new(HttpStatusCode.BadRequest, "Error inesperado");
                }
            }

            return new(HttpStatusCode.OK);
        }

        [HttpPut("estado")]
        public IActionResult CambioEstadoPedido(OrdenDTO orden)
        {
            SqlTransaction? trans = null;
            try
            {
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
                using (SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection")))
                {
                    cnn.Open();
                    trans = cnn.BeginTransaction();
                    daO.PersistirPedidoEstado(orden.Id.ToString(), (int)orden.IdEstado, orden.ObservacionCancelacion, orden.EdicionUsuario, trans);
                    trans.Commit();
                    cnn.Close();
                }

                return Ok();
            }
            catch (Exception ex)
            {
                if (trans != null)
                    trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        [HttpGet("expediciones")]
        public List<OrdenExpedicion> GetOrdenesExpediciones()
        {
            List<OrdenExpedicion> ordenes = new();
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));

            using (DataTable dt = daO.ObtenerOrdenExpediciones())
            {
                foreach (DataRow row in dt.Rows)
                {
                    var orden = new OrdenExpedicion()
                    {
                        IdPedidos = row["IdPedidos"].ToString(),
                        Orden = row["Orden"].ToString(),
                        Fecha = DateTime.Parse(row["AltaRegistro"].ToString()),
                        Linea = row["Linea"].ToString(),
                        CodCliente = row["CodigoCliente"].ToString(),
                        RazonSocial = row["RazonSocial"].ToString(),
                        Articulos = int.Parse(row["Articulos"].ToString()),
                        Impreso = bool.Parse(row["Impreso"].ToString())
                    };
                    if (row["FechaEntrega"] != DBNull.Value) orden.FechaEntrega = DateTime.Parse(row["FechaEntrega"].ToString());
                    if (row["ObservacionesZentra"] != DBNull.Value) orden.ObservacionesZentra = row["ObservacionesZentra"].ToString();
                    orden.CantidadProbadores = LeerEntero(row, "CantidadProbadores");
                    orden.Armado = EstaArmada(row);
                    ordenes.Add(orden);
                }
            }

            return ordenes;
        }

        /// <summary>
        /// Lee una columna entera del DataRow solo si el SP la devuelve. Evita romper si la base
        /// todavia no tiene aplicado el script del stored procedure.
        /// </summary>
        private static int LeerEntero(DataRow row, string columna)
        {
            if (!row.Table.Columns.Contains(columna)) return 0;
            if (row[columna] == DBNull.Value) return 0;
            return int.TryParse(row[columna].ToString(), out int valor) ? valor : 0;
        }

        /// <summary>
        /// SCRUM-149: false si el SP todavia no devuelve la columna Armado.
        /// </summary>
        private static bool EstaArmada(DataRow row) =>
            row.Table.Columns.Contains("Armado") && row["Armado"] != DBNull.Value && Convert.ToBoolean(row["Armado"]);

        private static bool EstaImpresa(DataRow row) =>
            row["Impreso"] != DBNull.Value && Convert.ToBoolean(row["Impreso"]);

        /// <summary>
        /// Verifica que la orden siga aprobada en la base con los mismos pedidos que tiene el cliente.
        /// prc_get_PedidosCabeceraExpedicion solo devuelve pedidos aprobados, así que si se revirtió la orden
        /// no vuelve nada, y si se revirtió solo el pedido F o el X cambian los IdPedidos. En ambos casos se
        /// rechaza (agrega el error al ModelState) para no operar sobre un pedido que ya no está aprobado.
        /// </summary>
        private bool ValidarEstadoExpedicion(OrdenExpedicion orden, DataTable dtCab, out DataRow? cab)
        {
            cab = dtCab.Rows.Count > 0 ? dtCab.Rows[0] : null;
            static HashSet<string> Ids(string? ids) =>
                (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();

            if (cab == null || !Ids(cab["IdPedidos"].ToString()).SetEquals(Ids(orden.IdPedidos)))
            {
                ModelState.AddModelError("error", $"La orden {orden.Orden} cambió de estado. Refresque la pantalla.");
                return false;
            }
            return true;
        }

        /// <summary>
        /// Igual que <see cref="LeerEntero"/> pero para importes: devuelve null cuando el SP
        /// todavia no expone la columna, para que la grilla muestre el guion en vez de un 0 falso.
        /// </summary>
        private static decimal? LeerDecimal(DataRow row, string columna)
        {
            if (!row.Table.Columns.Contains(columna)) return null;
            if (row[columna] == DBNull.Value) return null;
            return decimal.TryParse(row[columna].ToString(), out decimal valor) ? valor : null;
        }

        [HttpGet("expedicion")]
        public OrdenExpedicion GetOrdenExpedicion(string idOrden, int? idEstado = null, SqlTransaction? trans = null)
        {
            OrdenExpedicion orden = new()
            {
                Detalle = []
            };
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            using (DataTable dt = daO.ObtenerOrdenExpediciones(idOrden, idEstado, trans))
            {
                DataRow row = dt.Rows[0];
                orden.IdPedidos = row["IdPedidos"].ToString();
                orden.Orden = idOrden;
                if (row["CodigoTango"] != DBNull.Value) orden.CodTango = row["CodigoTango"].ToString();
                if (row["FechaEntrega"] != DBNull.Value) orden.FechaEntrega = DateTime.Parse(row["FechaEntrega"].ToString());
                orden.Fecha = DateTime.Parse(row["AltaRegistro"].ToString());
                orden.Linea = row["Linea"].ToString();
                orden.LetrasOrden = row["LetrasOrdenes"].ToString();
                orden.CodCliente = row["CodigoCliente"].ToString();
                orden.RazonSocial = row["RazonSocial"].ToString();
                orden.CUIT = row["CUIT"].ToString();
                orden.CondicionIVA = row["CondicionIVA"].ToString();
                orden.Articulos = int.Parse(row["Articulos"].ToString());
                orden.EntregarEn = row["EntregarEn"].ToString();
                if (row["Transporte"] != DBNull.Value) orden.Transporte = row["Transporte"].ToString();
                if (row["Zona"] != DBNull.Value) orden.Zona = row["Zona"].ToString();
                if (row["Observaciones"] != DBNull.Value) orden.OrdenCompra = row["Observaciones"].ToString();
                orden.Vendedor = row["Vendedor"].ToString();
                orden.Impreso = bool.Parse(row["Impreso"].ToString());
                if (row["ObservacionesZentra"] != DBNull.Value) orden.ObservacionesZentra = row["ObservacionesZentra"].ToString();
            }

            using (DataTable dt = daO.ObtenerOrdenDetalleExpedicion(idOrden))
            {
                int i = 1;
                foreach (DataRow row in dt.Rows)
                {
                    OrdenExpedicionDetalle linea = new()
                    {
                        IdProducto = row["IdProducto"].ToString(),
                        CodProducto = row["CodProducto"].ToString(),
                        DescripcionProducto = row["Descripcion"].ToString(),
                        NumLinea = i,
                        CantidadF = int.Parse(row["CantidadF"].ToString()),
                        CantidadX = int.Parse(row["CantidadX"].ToString()),
                        CantidadAprobadaF = int.Parse(row["CantidadAprobadaF"].ToString()),
                        CantidadAprobadaX = int.Parse(row["CantidadAprobadaX"].ToString()),
                        CantidadProbadorF = int.Parse(row["CantidadProbadorF"].ToString()),
                        CantidadProbadorX = int.Parse(row["CantidadProbadorX"].ToString()),
                        CantidadProbadorAprobadaF = int.Parse(row["CantidadProbadorAprobadaF"].ToString()),
                        CantidadProbadorAprobadaX = int.Parse(row["CantidadProbadorAprobadaX"].ToString()),
                        CantidadObsequioF = int.Parse(row["CantidadObsequiosF"].ToString()),
                        CantidadObsequioX = int.Parse(row["CantidadObsequiosX"].ToString()),
                        CantidadObsequioAprobadaF = int.Parse(row["CantidadObsequiosAprobadoF"].ToString()),
                        CantidadObsequioAprobadaX = int.Parse(row["CantidadObsequiosAprobadoX"].ToString()),
                    };

                    orden.Detalle.Add(linea);
                    i++;
                }
            }

            orden.CantidadProbadores = orden.Detalle.Sum(x => x.CantidadProbador);

            return orden;
        }

        [HttpPost("expediciondetalle")]
        public IActionResult PostExpedicionDetalle(OrdenExpedicion orden, [FromQuery] string? nombreUsuario = null)
        {
            SqlTransaction? trans = null;
            try
            {
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));

                // SCRUM-167: además de actualizar PedidosDetalle se guarda una copia de cómo quedó la orden
                // en Expedición (todas las líneas, no solo las modificadas) para poder restaurarla si el pedido
                // se revierte a Pendiente y se vuelve a aprobar. Las cantidades pedidas se leen antes de abrir
                // la transacción porque usan conexiones propias.
                var letras = new[] { "F", "X" }.Where(l => orden.LetrasOrden?.Contains(l) == true).ToList();
                var pedidasPorOrden = new Dictionary<string, Dictionary<string, (int Cantidad, int Probador, int Obsequio)>>();
                if (orden.Detalle.Any(x => x.HuboCambios) && daO.AjustesExpedicionDisponibles())
                {
                    foreach (var letra in letras)
                        pedidasPorOrden[letra] = LeerCantidadesPedidas(daO, $"{letra}-{orden.Orden}");
                }

                using (SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection")))
                {
                    cnn.Open();
                    trans = cnn.BeginTransaction();

                    foreach (var linea in orden.Detalle.Where(x => x.HuboCambios))
                    {
                        if (orden.LetrasOrden.Contains("F"))
                            daO.UpdatePedidoDetalle("F-" + orden.Orden, linea.CodProducto, linea.CantidadAprobadaF, linea.CantidadProbadorAprobadaF, linea.CantidadObsequioAprobadaF, trans);

                        if (orden.LetrasOrden.Contains("X"))
                            daO.UpdatePedidoDetalle("X-" + orden.Orden, linea.CodProducto, linea.CantidadAprobadaX, linea.CantidadProbadorAprobadaX, linea.CantidadObsequioAprobadaX, trans);
                    }

                    foreach (var (letra, pedidas) in pedidasPorOrden)
                    {
                        bool esF = letra == "F";
                        foreach (var linea in orden.Detalle)
                        {
                            // Solo las líneas que existen en esa orden (F o X)
                            if (linea.CodProducto == null || !pedidas.TryGetValue(linea.CodProducto.Trim(), out var pedida))
                                continue;

                            daO.GuardarAjusteExpedicion($"{letra}-{orden.Orden}", linea.CodProducto,
                                pedida.Cantidad, pedida.Probador, pedida.Obsequio,
                                esF ? linea.CantidadAprobadaF : linea.CantidadAprobadaX,
                                esF ? linea.CantidadProbadorAprobadaF : linea.CantidadProbadorAprobadaX,
                                esF ? linea.CantidadObsequioAprobadaF : linea.CantidadObsequioAprobadaX,
                                nombreUsuario, trans);
                        }
                    }
                    trans.Commit();
                    cnn.Close();
                }

                return Ok();
            }
            catch (Exception ex)
            {
                if (trans != null)
                    trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPost("despachar/{nombreUsuario}")]
        public IActionResult DespacharOrdenes(List<OrdenExpedicion> ordenes, string nombreUsuario)
        {
            SqlTransaction? trans = null;
            try
            {
                List<OrdenExpedicion> ordenesAux = new();
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
                foreach (var orden in ordenes)
                {
                    // SCRUM-149: solo se despachan ordenes aprobadas y armadas. Se valida contra la base, no contra
                    // lo que manda el cliente, que puede tener la grilla desactualizada.
                    using (DataTable dtCab = daO.ObtenerOrdenExpediciones(orden.Orden))
                    {
                        if (!ValidarEstadoExpedicion(orden, dtCab, out DataRow? cab))
                            continue;
                        if (!EstaArmada(cab!))
                        {
                            ModelState.AddModelError("error", $"La orden {orden.Orden} no está armada");
                            continue;
                        }
                    }

                    var detalle = daO.ObtenerOrdenDetalleExpedicion(orden.Orden);
                    if (detalle.AsEnumerable().Any(x => int.Parse(x["CantidadAprobadaF"].ToString()) != 0 ||
                                                        int.Parse(x["CantidadAprobadaX"].ToString()) != 0 ||
                                                        int.Parse(x["CantidadProbadorAprobadaF"].ToString()) != 0 ||
                                                        int.Parse(x["CantidadProbadorAprobadaX"].ToString()) != 0 ||
                                                        int.Parse(x["CantidadObsequiosAprobadoF"].ToString()) != 0 ||
                                                        int.Parse(x["CantidadObsequiosAprobadoX"].ToString()) != 0))
                        ordenesAux.Add(orden);
                    else
                    {
                        ModelState.AddModelError("error", $"Todos los productos de la orden {orden.Orden} están pendientes");
                    }
                }

                if (ordenesAux.Any())
                {
                    SqlConnection cnn = new SqlConnection(Configuration.GetConnectionString("DefaultConnection"));
                    cnn.Open();
                    trans = cnn.BeginTransaction();
                    foreach (var orden in ordenesAux)
                    {
                        foreach (var id in orden.IdPedidos.Split(","))
                        {
                            daO.PersistirPedidoEstado(id, 4, nombreUsuario, trans);
                        }
                    }
                    trans.Commit();
                    cnn.Close();
                }

                if (ModelState.ErrorCount == 0)
                    return Ok();
                else
                    return BadRequest(ModelState);
            }
            catch (Exception ex)
            {
                if (trans != null && trans.Connection != null) trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        /// <summary>
        /// SCRUM-149: marca (o desmarca) como armados todos los pedidos (F y X) de las ordenes recibidas.
        /// </summary>
        [HttpPost("armado/{nombreUsuario}")]
        public IActionResult PostOrdenesArmado(List<OrdenExpedicion> ordenes, string nombreUsuario, bool armado = true)
        {
            SqlTransaction? trans = null;
            try
            {
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));

                // Solo ordenes que en la base siguen aprobadas con los mismos pedidos (y, para marcar, impresas)
                var validas = new List<OrdenExpedicion>();
                foreach (var orden in ordenes)
                {
                    using DataTable dtCab = daO.ObtenerOrdenExpediciones(orden.Orden);
                    if (!ValidarEstadoExpedicion(orden, dtCab, out DataRow? cab))
                        continue;
                    if (armado && !EstaImpresa(cab!))
                    {
                        ModelState.AddModelError("error", $"La orden {orden.Orden} no está impresa. Refresque la pantalla.");
                        continue;
                    }
                    validas.Add(orden);
                }

                if (validas.Any())
                {
                    using SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection"));
                    cnn.Open();
                    trans = cnn.BeginTransaction();
                    foreach (var orden in validas)
                        foreach (var id in orden.IdPedidos.Split(","))
                            daO.PersistirPedidoArmado(id.Trim(), armado, nombreUsuario, trans);
                    trans.Commit();
                }

                if (ModelState.ErrorCount == 0)
                    return Ok();
                else
                    return BadRequest(ModelState);
            }
            catch (Exception ex)
            {
                if (trans != null && trans.Connection != null) trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }

        [HttpGet("expedicionImprimir/{nombreUsuario}")]
        public IActionResult GetOrdenExpedicionImprimir(string idOrden, string nombreUsuario, [FromQuery] string? idPedidos = null)
        {
            try
            {
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));

                // Solo se imprime (y marca como impresa) si la orden sigue aprobada con los mismos pedidos que ve el cliente
                using (DataTable dtCab = daO.ObtenerOrdenExpediciones(idOrden))
                {
                    var esperada = new OrdenExpedicion { Orden = idOrden, IdPedidos = idPedidos };
                    if (idPedidos == null && dtCab.Rows.Count == 0)
                        ModelState.AddModelError("error", $"La orden {idOrden} cambió de estado. Refresque la pantalla.");
                    else if (idPedidos != null)
                        ValidarEstadoExpedicion(esperada, dtCab, out _);
                    if (ModelState.ErrorCount > 0)
                        return BadRequest(ModelState);
                }

                OrdenExpedicion orden = GetOrdenExpedicion(idOrden);
                foreach (var idPedido in orden.IdPedidos.Split(","))
                    daO.PersistirPedidoImpresion(idPedido.Trim(), nombreUsuario);
                return Ok(orden);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpGet("cantidadesproductos")]
        public CantidadesProductosDashboard GetCantidadesDeProductos(int idUsuario)
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            CantidadesProductosDashboard c = new();
            using (DataTable dt = daO.GetCantidadesProductos(idUsuario))
            {
                foreach (DataRow row in dt.Rows)
                {
                    if (row["TotalCantidadAprobada"] != DBNull.Value) c.CantidadAprobada = int.Parse(row["TotalCantidadAprobada"].ToString());
                    else c.CantidadAprobada = 0;
                    if (row["TotalCantidadPendiente"] != DBNull.Value) c.CantidadPendiente = int.Parse(row["TotalCantidadPendiente"].ToString());
                    else c.CantidadPendiente = 0;
                }
            }

            return c;
        }

        [HttpPut("revertirorden/{idOrden}/{nombreUsuario}")]
        public IActionResult RevertirOrden(string idOrden, string nombreUsuario, [FromQuery] string? codigoOrden = null)
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            try
            {
                // SCRUM-167: los ajustes de Expedición se leen antes de revertir y se vuelven a aplicar después,
                // por si la reversión resetea las cantidades aprobadas.
                codigoOrden ??= BuscarCodigoOrden(daO, idOrden);
                var ajustes = codigoOrden != null ? ObtenerAjustesExpedicion(daO, codigoOrden) : AjustesExpedicionOrden.Ninguno;

                daO.RevertirOrden(idOrden, nombreUsuario);
                // Al revertir, la impresion previa deja de ser valida: al re-aprobar hay que volver a imprimir.
                daO.PersistirPedidoImpresion(idOrden, nombreUsuario, false);

                if (codigoOrden != null && ajustes.HayCambios)
                {
                    using SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection"));
                    cnn.Open();
                    using SqlTransaction trans = cnn.BeginTransaction();
                    AplicarAjustesExpedicion(daO, codigoOrden, ajustes, trans);
                    trans.Commit();
                }
                return Ok();
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>Código de orden (F-xxx / X-xxx) a partir del IdPedido. Null si no se puede resolver.</summary>
        private static string? BuscarCodigoOrden(DA_Ordenes daO, string idOrden)
        {
            if (!int.TryParse(idOrden, out int idPedido)) return null;
            try
            {
                using DataTable dt = daO.ObtenerOrden(null, idPedido);
                return dt.Rows.Count > 0 ? dt.Rows[0]["CodigoOrden"].ToString() : null;
            }
            catch
            {
                // No debe impedir la reversión: en el peor caso no se re-aplican los ajustes
                return null;
            }
        }

        #region Ajustes de Expedición (SCRUM-167)

        /// <summary>Cantidades aprobadas que se definieron en Expedición para una línea de la orden.</summary>
        private sealed record AjusteExpedicion(string CodProducto, int CantidadAprobada, int ProbadorAprobada, int ObsequioAprobado);

        /// <summary>
        /// Ajustes de una orden: los vigentes se re-aplican; los obsoletos (la línea ya no existe o se
        /// editaron sus cantidades pedidas) se borran.
        /// </summary>
        private sealed record AjustesExpedicionOrden(List<AjusteExpedicion> Vigentes, List<string> Obsoletos)
        {
            public static AjustesExpedicionOrden Ninguno => new(new(), new());
            public bool HayCambios => Vigentes.Count > 0 || Obsoletos.Count > 0;
        }

        /// <summary>Cantidades pedidas por producto de una orden (F-xxx / X-xxx), según prc_get_PedidosDetalle.</summary>
        private static Dictionary<string, (int Cantidad, int Probador, int Obsequio)> LeerCantidadesPedidas(DA_Ordenes daO, string codigoOrden)
        {
            Dictionary<string, (int Cantidad, int Probador, int Obsequio)> pedidas = new(StringComparer.OrdinalIgnoreCase);
            using DataTable dt = daO.ObtenerOrdenDetalle(codigoOrden);
            foreach (DataRow dr in dt.Rows)
            {
                string codProducto = dr["CodProducto"].ToString()!.Trim();
                pedidas.TryGetValue(codProducto, out var acumulado);
                pedidas[codProducto] = (acumulado.Cantidad + LeerEntero(dr, "Cantidad"),
                                        acumulado.Probador + LeerEntero(dr, "CantidadProbador"),
                                        acumulado.Obsequio + LeerEntero(dr, "CantidadObsequios"));
            }
            return pedidas;
        }

        /// <summary>
        /// Lee los ajustes guardados de la orden y los separa en vigentes / obsoletos comparando con las
        /// cantidades pedidas actuales. Usa conexiones propias: llamarlo ANTES de abrir la transacción.
        /// </summary>
        private static AjustesExpedicionOrden ObtenerAjustesExpedicion(DA_Ordenes daO, string codigoOrden)
        {
            if (string.IsNullOrEmpty(codigoOrden) || !daO.AjustesExpedicionDisponibles())
                return AjustesExpedicionOrden.Ninguno;

            using DataTable dtAjustes = daO.ObtenerAjustesExpedicion(codigoOrden);
            if (dtAjustes.Rows.Count == 0)
                return AjustesExpedicionOrden.Ninguno;

            var pedidas = LeerCantidadesPedidas(daO, codigoOrden);
            var resultado = AjustesExpedicionOrden.Ninguno;
            foreach (DataRow a in dtAjustes.Rows)
            {
                string codProducto = a["CodProducto"].ToString()!;
                bool vigente = pedidas.TryGetValue(codProducto.Trim(), out var pedida)
                               && pedida.Cantidad == LeerEntero(a, "Cantidad")
                               && pedida.Probador == LeerEntero(a, "CantidadProbador")
                               && pedida.Obsequio == LeerEntero(a, "CantidadObsequios");
                if (vigente)
                    resultado.Vigentes.Add(new(codProducto, LeerEntero(a, "CantidadAprobada"),
                                               LeerEntero(a, "CantidadProbadorAprobada"), LeerEntero(a, "CantidadObsequiosAprobados")));
                else
                    resultado.Obsoletos.Add(codProducto);
            }
            return resultado;
        }

        /// <summary>Re-aplica sobre PedidosDetalle los ajustes vigentes y borra los obsoletos.</summary>
        private static void AplicarAjustesExpedicion(DA_Ordenes daO, string codigoOrden, AjustesExpedicionOrden ajustes, SqlTransaction trans)
        {
            foreach (var a in ajustes.Vigentes)
                daO.UpdatePedidoDetalle(codigoOrden, a.CodProducto, a.CantidadAprobada, a.ProbadorAprobada, a.ObsequioAprobado, trans);

            foreach (var codProducto in ajustes.Obsoletos)
                daO.EliminarAjusteExpedicion(codigoOrden, codProducto, trans);
        }

        #endregion

        [HttpGet("indicadores")]
        public Indicadores GetIndicadores(int idUsuario)
        {
            DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
            using (DataTable dt = daO.ObtenerIndicadores(idUsuario))
            {
                Indicadores oDash = new Indicadores();
                foreach (DataRow row in dt.Rows)
                {
                    if (row["PedidosIngresados"] != DBNull.Value) oDash.PedidosIngresados = int.Parse(row["PedidosIngresados"].ToString());
                    if (row["PedidosAprobados"] != DBNull.Value) oDash.PedidosAprobados = int.Parse(row["PedidosAprobados"].ToString());
                    if (row["PedidosPreparados"] != DBNull.Value) oDash.PedidosPreparados = int.Parse(row["PedidosPreparados"].ToString());
                    if (row["CantidadesIngresadas"] != DBNull.Value) oDash.CantidadesIngresadas = int.Parse(row["CantidadesIngresadas"].ToString());
                    if (row["CantidadesAprobadas"] != DBNull.Value) oDash.CantidadesAprobadas = int.Parse(row["CantidadesAprobadas"].ToString());
                    if (row["CantidadesPendientes"] != DBNull.Value) oDash.CantidadesPendientes = int.Parse(row["CantidadesPendientes"].ToString());
                    if (row["TotalPrecioConPendientes"] != DBNull.Value) oDash.TotalPrecioConPendientes = decimal.Parse(row["TotalPrecioConPendientes"].ToString());
                    if (row["TotalPrecioPendientes"] != DBNull.Value) oDash.TotalPrecioPendientes = decimal.Parse(row["TotalPrecioPendientes"].ToString());
                    if (row["TotalPrecioNoPendientes"] != DBNull.Value) oDash.TotalPrecioNoPendientes = decimal.Parse(row["TotalPrecioNoPendientes"].ToString());
                    if (row["TotalPrecioEnTango"] != DBNull.Value) oDash.TotalPrecioEnTango = decimal.Parse(row["TotalPrecioEnTango"].ToString());
                }
                return oDash;
            }
        }

        [HttpPut("lista")]
        public IActionResult CambiarListaPrecio(OrdenDTO orden)
        {
            try
            {
                DA_Ordenes daO = new(Configuration.GetConnectionString("DefaultConnection"));
                daO.UpdatePedidoCabecera(orden.CodigoOrden, orden.Linea, null, (int)orden.IdEstado, orden.CodListaPrecio, orden.Factura, orden.Presupuesto, orden.Usuario);
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPut("revertirestado")]
        public IActionResult RevertirEstadoOrden(OrdenDTO orden)
        {
            SqlTransaction trans = null;
            try
            {
                var aux = GetOrden(orden.CodigoOrden, true, null, null);
                if (aux == null)
                    ModelState.AddModelError("Realice la busqueda nuevamente.", "No se encontró la orden");
                else if (aux.IdEstado != orden.IdEstado)
                    ModelState.AddModelError("Realice la busqueda nuevamente.", "El estado de la orden ha cambiado");

                if (ModelState.ErrorCount == 0)
                {
                    aux.IdEstado = 1;
                    aux.DescripcionEstado = "PENDIENTE";
                    using (SqlConnection cnn = new(Configuration.GetConnectionString("DefaultConnection")))
                    {
                        DA_Ordenes daO = new(cnn.ConnectionString);
                        // SCRUM-167: leídos antes de abrir la transacción (usan conexiones propias)
                        var ajustes = ObtenerAjustesExpedicion(daO, aux.CodigoOrden);

                        cnn.Open();
                        trans = cnn.BeginTransaction();
                        daO.PersistirPedidoEstado(aux.Id.ToString(), (int)aux.IdEstado, orden.Usuario, trans);
                        // Al revertir, la impresion previa deja de ser valida: al re-aprobar hay que volver a imprimir.
                        daO.PersistirPedidoImpresion(aux.Id.ToString(), orden.Usuario, false, trans);
                        foreach (var linea in aux.Detalle)
                        {
                            daO.UpdatePedidoDetalle(aux.CodigoOrden, linea.CodProducto, linea.Cantidad, linea.CantidadProbador, linea.CantidadObsequio, trans);
                        }
                        // Las líneas ajustadas en Expedición conservan ese ajuste en lugar de volver al total pedido
                        AplicarAjustesExpedicion(daO, aux.CodigoOrden, ajustes, trans);
                        trans.Commit();
                        cnn.Close();
                    }

                    return Ok(aux);
                }
                else
                    return BadRequest(ModelState);
            }
            catch (Exception ex)
            {
                if (trans != null && trans.Connection != null) trans.Rollback();
                return StatusCode(500, ex.Message);
            }
        }
    }
}
