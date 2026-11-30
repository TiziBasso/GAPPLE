using GAPPLE.Client.Entities;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using System.Net;
using System.Net.Http.Json;

namespace GAPPLE.Client.Services
{
    /// <summary>
    /// Listas de precios cargadas desde Excel, vinculadas a listas de Tango, y "Mis listas" de cada vendedor.
    /// </summary>
    public class ListasPrecioService
    {
        private HttpClient HttpClient { get; }
        private SesionDTO SesionDTO { get; }
        private const string URI_BASE = "api/listasprecio";

        public ListasPrecioService(HttpClient httpClient, SesionDTO sesionDTO)
        {
            HttpClient = httpClient;
            SesionDTO = sesionDTO;
        }

        #region Listas
        public async ValueTask<List<ListaPrecioImportada>> GetListas()
        {
            return await HttpClient.GetFromJsonAsync<List<ListaPrecioImportada>>(URI_BASE) ?? new();
        }

        /// <summary>Lee el Excel en el server sin guardar. Data: <see cref="ListaPrecioPrevisualizacion"/>.</summary>
        public async ValueTask<Response> Previsualizar(string nombreArchivo, byte[] archivo)
        {
            var response = await HttpClient.PostAsJsonAsync($"{URI_BASE}/previsualizar",
                new ListaPrecioArchivoRequest { NombreArchivo = nombreArchivo, Archivo = archivo });

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<ListaPrecioPrevisualizacion>());

            return await Response.CreateAsync(response);
        }

        /// <summary>Crea la lista o, con IdListaPrecio, reemplaza sus precios. Data: id de la lista.</summary>
        public async ValueTask<Response> Guardar(ListaPrecioArchivoRequest request)
        {
            request.Usuario = SesionDTO.Nombre;
            var response = await HttpClient.PostAsJsonAsync(URI_BASE, request);

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<int>());

            return await Response.CreateAsync(response);
        }

        /// <summary>Vincula la lista con una lista de Tango, o quita el vinculo con null.</summary>
        public async ValueTask<Response> ActualizarTango(int idListaPrecio, int? codListaTango)
        {
            var response = await HttpClient.PutAsJsonAsync($"{URI_BASE}/{idListaPrecio}/tango",
                new ListaPrecioTangoRequest { CodListaTango = codListaTango, Usuario = SesionDTO.Nombre });

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode);

            return await Response.CreateAsync(response);
        }

        public async ValueTask<bool> Eliminar(int idListaPrecio)
        {
            var response = await HttpClient.DeleteAsync($"{URI_BASE}/{idListaPrecio}");
            return response.IsSuccessStatusCode;
        }

        /// <summary>Precios de la lista, o null si el usuario no la puede ver.</summary>
        public async ValueTask<List<ListaPrecioImportadaItem>> GetItems(int idListaPrecio)
        {
            var response = await HttpClient.GetAsync($"{URI_BASE}/{idListaPrecio}/items?idUsuario={SesionDTO.IdUsuario}");
            if (response.StatusCode == HttpStatusCode.OK)
                return await response.Content.ReadFromJsonAsync<List<ListaPrecioImportadaItem>>() ?? new();

            return null;
        }

        /// <summary>Excel original de la lista. DataBytes: el archivo; Message: su nombre.</summary>
        public async ValueTask<Response> GetArchivo(int idListaPrecio)
        {
            var response = await HttpClient.GetAsync($"{URI_BASE}/{idListaPrecio}/archivo?idUsuario={SesionDTO.IdUsuario}");
            if (response.StatusCode != HttpStatusCode.OK)
                return new(response.StatusCode);

            var disposition = response.Content.Headers.ContentDisposition;
            return new(response.StatusCode, await response.Content.ReadAsByteArrayAsync())
            {
                Message = (disposition?.FileNameStar ?? disposition?.FileName)?.Trim('"')
            };
        }
        #endregion

        #region Mis listas
        /// <summary>
        /// Clientes de la cartera del usuario logueado (todos si es administrador) con su lista de precios y su nota de pedido.
        /// </summary>
        public async ValueTask<List<ClienteListaPrecio>> GetMisListas()
        {
            return await HttpClient.GetFromJsonAsync<List<ClienteListaPrecio>>($"{URI_BASE}/vendedor?idUsuario={SesionDTO.IdUsuario}") ?? new();
        }
        #endregion
    }
}
