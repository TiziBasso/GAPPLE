using GAPPLE.Client.Entities;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using System.Net;
using System.Net.Http.Json;

namespace GAPPLE.Client.Services
{
    /// <summary>
    /// Etiquetas y Expedición: pedidos preparados / facturados, datos de envío, trazabilidad de impresión y factura de Tango.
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

        /// <summary>Pedidos de la fase (1 = Preparados, 2 = Facturados). null si falló la consulta.</summary>
        public async ValueTask<List<EnvioExpedicion>> GetEnvios(int fase, DateTime? desde, DateTime? hasta, string orden, string ordenCompra, string cliente)
        {
            Dictionary<string, object> query = new() { ["fase"] = fase };
            if (desde != null) query["desde"] = desde.Value.ToString("yyyy-MM-dd");
            if (hasta != null) query["hasta"] = hasta.Value.ToString("yyyy-MM-dd");
            if (!string.IsNullOrWhiteSpace(orden)) query["orden"] = orden.Trim();
            if (!string.IsNullOrWhiteSpace(ordenCompra)) query["ordenCompra"] = ordenCompra.Trim();
            if (!string.IsNullOrWhiteSpace(cliente)) query["cliente"] = cliente.Trim();

            string uri = $"{URI_BASE}?{string.Join("&", query.Select(x => $"{x.Key}={Uri.EscapeDataString(x.Value.ToString())}"))}";
            var response = await HttpClient.GetAsync(uri);
            return response.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<List<EnvioExpedicion>>() ?? new()
                : null;
        }

        /// <summary>La orden con sus bultos. Data: <see cref="EnvioExpedicion"/>; NotFound si ya no está preparada ni facturada.</summary>
        public async ValueTask<Response> GetEnvio(string orden)
        {
            var response = await HttpClient.GetAsync($"{URI_BASE}/{Uri.EscapeDataString(orden)}");
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<EnvioExpedicion>());
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new(response.StatusCode, $"El pedido {orden} ya no está preparado ni facturado. Se actualiza la lista.");
            return new(response.StatusCode);
        }

        /// <summary>Factura de Tango de la orden, o null si no se encontró (o falló la consulta).</summary>
        public async ValueTask<FacturaTango> GetFactura(string orden)
        {
            var response = await HttpClient.GetAsync($"{URI_BASE}/{Uri.EscapeDataString(orden)}/factura");
            return response.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<FacturaTango>()
                : null;
        }

        /// <summary>
        /// Guarda transporte, dirección y bultos. impresion: null = solo guardar, 'E' = etiquetas impresas, 'G' = guía impresa.
        /// Data: la orden actualizada.
        /// </summary>
        public async ValueTask<Response> Guardar(EnvioExpedicion envio, char? impresion)
        {
            var request = new EnvioExpedicionRequest
            {
                CodTransporte = envio.CodTransporte,
                DireccionEntrega = envio.DireccionEntrega,
                PesoTotalKg = envio.PesoTotalKg,
                Bultos = envio.DetalleBultos,
                Usuario = SesionDTO.Nombre
            };

            string uri = $"{URI_BASE}/{Uri.EscapeDataString(envio.Orden)}" + (impresion == null ? "" : $"?impresion={impresion}");
            var response = await HttpClient.PostAsJsonAsync(uri, request);
            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<EnvioExpedicion>());

            return await Response.CreateAsync(response);
        }

        /// <summary>Remitente de etiquetas y guías. Se pide una sola vez por sesión.</summary>
        public async ValueTask<DatosEmpresa> GetEmpresa()
        {
            if (empresa == null)
            {
                var response = await HttpClient.GetAsync($"{URI_BASE}/empresa");
                if (response.StatusCode == HttpStatusCode.OK)
                    empresa = await response.Content.ReadFromJsonAsync<DatosEmpresa>();
            }
            return empresa ?? new DatosEmpresa();
        }
    }
}
