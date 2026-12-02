using GAPPLE.Client.Entities;
using GAPPLE.Client.Helpers;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using System.Net;
using System.Net.Http.Json;

namespace GAPPLE.Client.Services
{
    /// <summary>
    /// Etiquetas y Expedición: pedidos preparados / facturados, datos de envío, trazabilidad de impresión y factura de Tango.
    /// Los métodos no lanzan ante errores de conexión: devuelven null o un Response no OK, para que la pantalla no quede con
    /// un "Cargando..." abierto.
    /// </summary>
    public class ExpedicionEnviosService
    {
        private HttpClient HttpClient { get; }
        private SesionDTO SesionDTO { get; }
        private const string URI_BASE = "api/expedicionenvios";
        private DatosEmpresa empresa;

        public ExpedicionEnviosService(HttpClient httpClient, SesionDTO sesionDTO)
        {
            HttpClient = httpClient;
            SesionDTO = sesionDTO;
        }

        /// <summary>
        /// Pedidos de la fase (1 = Preparados, 2 = Facturados). guia: los de esa guía vigente. null si falló la consulta.
        /// </summary>
        public async ValueTask<List<EnvioExpedicion>> GetEnvios(int fase, DateTime? desde, DateTime? hasta, string orden, string ordenCompra, string cliente,
                                                                int? guia = null)
        {
            Dictionary<string, object> query = new() { ["fase"] = fase };
            if (desde != null) query["desde"] = desde.Value.ToString("yyyy-MM-dd");
            if (hasta != null) query["hasta"] = hasta.Value.ToString("yyyy-MM-dd");
            if (!string.IsNullOrWhiteSpace(orden)) query["orden"] = orden.Trim();
            if (!string.IsNullOrWhiteSpace(ordenCompra)) query["ordenCompra"] = ordenCompra.Trim();
            if (!string.IsNullOrWhiteSpace(cliente)) query["cliente"] = cliente.Trim();
            if (guia != null) query["guia"] = guia.Value;

            string uri = $"{URI_BASE}?{string.Join("&", query.Select(x => $"{x.Key}={Uri.EscapeDataString(x.Value.ToString())}"))}";
            var response = await Enviar(() => HttpClient.GetAsync(uri));
            if (response?.StatusCode != HttpStatusCode.OK)
                return null;
            try
            {
                return await response.Content.ReadFromJsonAsync<List<EnvioExpedicion>>() ?? new();
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or NotSupportedException)
            {
                // Un 200 que no es la lista (p. ej. una página de login o de un proxy): se trata como falla de la consulta
                return null;
            }
        }

        /// <summary>
        /// La orden con sus bultos, en la fase de la fila (si el pedido F y el X están en fases distintas, la orden aparece en
        /// las dos). Data: <see cref="EnvioExpedicion"/>; NotFound si ya no está en esa fase.
        /// </summary>
        public async ValueTask<Response> GetEnvio(string orden, int fase)
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/{Uri.EscapeDataString(orden.Trim())}?fase={fase}"));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<EnvioExpedicion>());
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new(response.StatusCode, fase == EnvioExpedicion.FaseFacturados
                    ? $"El pedido {orden} ya no está facturado. Se actualiza la lista."
                    : $"El pedido {orden} ya no está preparado (puede que ya se haya pasado a Tango). Se actualiza la lista.");
            return new(response.StatusCode);
        }

        /// <summary>
        /// Factura de Tango de la orden. OK con Data <see cref="FacturaTango"/>; NoContent si no se encontró; otro estado si
        /// falló la consulta.
        /// </summary>
        public async ValueTask<Response> GetFactura(string orden)
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/{Uri.EscapeDataString(orden.Trim())}/factura"));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<FacturaTango>());
            return new(response.StatusCode);
        }

        /// <summary>
        /// Guarda transporte, dirección, bultos y los pedidos de la misma caja. impresion: null = solo guardar, 'E' = etiquetas
        /// impresas. Data: la orden actualizada.
        /// </summary>
        public async ValueTask<Response> Guardar(EnvioExpedicion envio, char? impresion)
        {
            var request = new EnvioExpedicionRequest
            {
                CodTransporte = envio.CodTransporte,
                DireccionEntrega = envio.DireccionEntrega,
                PesoTotalKg = envio.PesoTotalKg,
                Bultos = envio.DetalleBultos,
                // Los pedidos de la caja se arman solo en Preparados: en Facturados null = no se cambian
                Agregados = envio.EsFacturado ? null : envio.Agregados.Select(a => a.Orden).ToList(),
                Usuario = SesionDTO.Nombre
            };

            string uri = $"{URI_BASE}/{Uri.EscapeDataString(envio.Orden.Trim())}?fase={envio.Fase}" + (impresion == null ? "" : $"&impresion={impresion}");
            var response = await Enviar(() => HttpClient.PostAsJsonAsync(uri, request));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<EnvioExpedicion>());

            return await Response.CreateAsync(response);
        }

        #region Misma caja
        /// <summary>Pedidos preparados del mismo cliente que se pueden agregar a la caja de la orden. null si falló la consulta.</summary>
        public async ValueTask<List<PedidoAgregado>> GetCandidatosCaja(string orden)
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/{Uri.EscapeDataString(orden.Trim())}/candidatos"));
            return response?.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<List<PedidoAgregado>>() ?? new()
                : null;
        }

        /// <summary>Saca el pedido de la caja en la que viaja (queda para rotularlo solo).</summary>
        public async ValueTask<Response> SacarDeCaja(string orden)
        {
            var response = await Enviar(() => HttpClient.PostAsync(
                $"{URI_BASE}/{Uri.EscapeDataString(orden.Trim())}/sacar-de-caja?usuario={Uri.EscapeDataString(SesionDTO.Nombre ?? "")}", null));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode);

            return await Response.CreateAsync(response);
        }
        #endregion

        #region Guías de remisión
        /// <summary>Guía con sus órdenes. Data: <see cref="GuiaExpedicion"/>; NotFound si no existe.</summary>
        public async ValueTask<Response> GetGuia(int idGuia)
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/guias/{idGuia}"));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<GuiaExpedicion>());
            return new(response.StatusCode);
        }

        /// <summary>
        /// Crea la guía con las órdenes (guarda también sus datos de envío). Data: la <see cref="GuiaExpedicion"/> con su número.
        /// </summary>
        public async ValueTask<Response> CrearGuia(IEnumerable<EnvioExpedicion> ordenes)
        {
            var request = new GuiaExpedicionRequest
            {
                Usuario = SesionDTO.Nombre,
                Ordenes = ordenes.Select(o => new GuiaOrdenRequest
                {
                    Orden = o.Orden,
                    CodTransporte = o.CodTransporte,
                    DireccionEntrega = o.DireccionEntrega,
                    PesoTotalKg = o.PesoTotalKg,
                    Bultos = o.DetalleBultos,
                    Usuario = SesionDTO.Nombre
                }).ToList()
            };

            var response = await Enviar(() => HttpClient.PostAsJsonAsync($"{URI_BASE}/guias", request));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<GuiaExpedicion>());

            return await Response.CreateAsync(response);
        }

        /// <summary>Registra que se imprimió la guía. Data: la guía actualizada.</summary>
        public async ValueTask<Response> RegistrarImpresionGuia(int idGuia)
        {
            var response = await Enviar(() => HttpClient.PostAsync($"{URI_BASE}/guias/{idGuia}/impresion?usuario={Uri.EscapeDataString(SesionDTO.Nombre ?? "")}", null));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<GuiaExpedicion>());

            return await Response.CreateAsync(response);
        }

        /// <summary>Anula la guía: sus órdenes quedan libres para otra guía.</summary>
        public async ValueTask<Response> AnularGuia(int idGuia)
        {
            var response = await Enviar(() => HttpClient.PostAsync($"{URI_BASE}/guias/{idGuia}/anular?usuario={Uri.EscapeDataString(SesionDTO.Nombre ?? "")}", null));
            if (response == null)
                return SinConexion();
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode);

            return await Response.CreateAsync(response);
        }
        #endregion

        /// <summary>
        /// Remitente de etiquetas y guías. Se pide una sola vez por sesión. null si no se pudo obtener (no se imprime nada sin
        /// remitente: antes salían etiquetas y guías con el remitente en blanco sin aviso).
        /// </summary>
        public async ValueTask<DatosEmpresa> GetEmpresa()
        {
            if (empresa == null)
            {
                var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/empresa"));
                if (response?.StatusCode == HttpStatusCode.OK)
                {
                    try
                    {
                        var leida = await response.Content.ReadFromJsonAsync<DatosEmpresa>();
                        // Se guarda solo si tiene datos: si no, se vuelve a pedir la próxima vez
                        if (!string.IsNullOrWhiteSpace(leida?.Nombre))
                            empresa = leida;
                    }
                    catch (System.Text.Json.JsonException) { }
                }
            }
            return empresa;
        }

        /// <summary>Ejecuta el request; null si no hubo conexión o se agotó el tiempo.</summary>
        private static async Task<HttpResponseMessage> Enviar(Func<Task<HttpResponseMessage>> request)
        {
            try
            {
                return await request();
            }
            catch (HttpRequestException) { return null; }
            catch (TaskCanceledException) { return null; }
        }

        private static Response SinConexion() => new(HttpStatusCode.ServiceUnavailable, MensajesHelper.HttpRequestException);
    }
}
