using GAPPLE.Client.Entities;
using GAPPLE.Shared.Model;
using Microsoft.AspNetCore.Components;
using System.Net.Http.Json;
using System.Net;

namespace GAPPLE.Client.Services
{

    public class ClientesService
    {
        [Inject]
        private HttpClient HttpClient { get; set; }
        private SesionDTO SesionDTO { get; }
        private const string URI_BASE = "api/clientes";

        public ClientesService(HttpClient httpClient, SesionDTO sesionDTO)
        {
            HttpClient = httpClient;
            SesionDTO = sesionDTO;
        }

        public async ValueTask<List<Cliente>> GetClientes(string codCliente = null, string razonSocial = null, string cuit = null, bool? clienteEspecial = null, int? idCliente = null)
        {
            string uri = $"{URI_BASE}";
            Dictionary<string, object> query = new();
            if (clienteEspecial != null) query["clienteEspecial"] = clienteEspecial;
            if (!string.IsNullOrEmpty(codCliente)) query["codCliente"] = WebUtility.UrlEncode($"%{codCliente.Trim()}%");
            if (razonSocial != null) query["razonSocial"] = razonSocial.Trim();
            if (cuit != null) query["cuit"] = cuit;
            if (idCliente != null) query["idCliente"] = idCliente;
            query["idUsuario"] = SesionDTO.IdUsuario;

            uri += $"?{string.Join("&", query.Select(x => $"{x.Key}={x.Value}").ToArray())}";

            var response = await HttpClient.GetAsync(uri);

            if (response.StatusCode == HttpStatusCode.OK)
                return await response.Content.ReadFromJsonAsync<List<Cliente>>();

            return null;
        }

        /// <summary>
        /// Clientes de la pantalla Clientes: los asignados al usuario en "Asignación de vendedores por cliente"; el
        /// administrador ve todos. null si falló la consulta.
        /// </summary>
        public async ValueTask<List<Cliente>> GetCartera()
        {
            var response = await HttpClient.GetAsync($"{URI_BASE}/cartera?idUsuario={SesionDTO.IdUsuario}");
            return response.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<List<Cliente>>()
                : null;
        }

        public async ValueTask<Response> PostCLiente(Cliente cliente)
        {
            var response = await HttpClient.PostAsJsonAsync($"{URI_BASE}", cliente);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                return new(response.StatusCode);
            }
            else if (response.StatusCode == HttpStatusCode.BadRequest)
                return new(response.StatusCode, await response.Content.ReadFromJsonAsync<Dictionary<string, List<string>>>());
            else
                return new(response.StatusCode, "Ha ocurrido un error inesperado! Por favor contacte a sistemas!");
        }

        public async ValueTask<List<ArticulosPorCliente>> GetArticulosPorCliente(string? codCliente = null)
        {
            string uri = $"{URI_BASE}/articulos";
            Dictionary<string, object> query = new();
            if (codCliente != null) query["codCliente"] = codCliente;

            if (query.Any())
                uri += $"?{string.Join("&", query.Select(x => $"{x.Key}={x.Value}").ToArray())}";

            return await HttpClient.GetFromJsonAsync<List<ArticulosPorCliente>>(uri);
        }

        public async ValueTask<Response> GetListaPrecios(int idCliente)
        {
            var response = await HttpClient.GetAsync($"{URI_BASE}/{idCliente}/listaprecios?idUsuario={SesionDTO.IdUsuario}");

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, await response.Content.ReadAsByteArrayAsync());
            else if (response.StatusCode == HttpStatusCode.BadRequest)
                return new(response.StatusCode, await response.Content.ReadAsStringAsync());

            return new(response.StatusCode);
        }

        public async ValueTask<List<SucursalesPorCliente>> GetSucursalesPorCliente(string codCliente)
        {
            string uri = $"{URI_BASE}/sucursales";
            Dictionary<string, object> query = new();
            if (codCliente != null) query["codCliente"] = codCliente;

            if (query.Any())
                uri += $"?{string.Join("&", query.Select(x => $"{x.Key}={x.Value}").ToArray())}";

            return await HttpClient.GetFromJsonAsync<List<SucursalesPorCliente>>(uri);
        }
    }

}
