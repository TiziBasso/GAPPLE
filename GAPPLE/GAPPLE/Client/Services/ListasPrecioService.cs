using GAPPLE.Client.Entities;
using GAPPLE.Client.Helpers;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using System.Net;
using System.Net.Http.Json;

namespace GAPPLE.Client.Services
{
    /// <summary>
    /// Listas de precios cargadas desde Excel, vinculadas a listas de Tango, y "Mis listas" de cada vendedor.
    /// Los métodos no lanzan ante errores de conexión: devuelven null / false / un Response no OK, para que las pantallas
    /// no queden con un diálogo "Cargando..." abierto ni muestren una grilla vacía como si no hubiera datos.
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
        /// <summary>Listas cargadas. null si falló la consulta.</summary>
        public async ValueTask<List<ListaPrecioImportada>> GetListas()
        {
            var response = await Enviar(() => HttpClient.GetAsync(URI_BASE));
            return response?.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<List<ListaPrecioImportada>>() ?? new()
                : null;
        }

        /// <summary>Lee el Excel en el server sin guardar. Data: <see cref="ListaPrecioPrevisualizacion"/>.</summary>
        public async ValueTask<Response> Previsualizar(string nombreArchivo, byte[] archivo)
        {
            var response = await Enviar(() => HttpClient.PostAsJsonAsync($"{URI_BASE}/previsualizar",
                new ListaPrecioArchivoRequest { NombreArchivo = nombreArchivo, Archivo = archivo }));
            if (response == null)
                return SinConexion();

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<ListaPrecioPrevisualizacion>());

            return await Response.CreateAsync(response);
        }

        /// <summary>Crea la lista o, con IdListaPrecio, reemplaza sus precios. Data: id de la lista.</summary>
        public async ValueTask<Response> Guardar(ListaPrecioArchivoRequest request)
        {
            request.Usuario = SesionDTO.Nombre;
            var response = await Enviar(() => HttpClient.PostAsJsonAsync(URI_BASE, request));
            if (response == null)
                return SinConexion();

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<int>());

            return await Response.CreateAsync(response);
        }

        /// <summary>Vincula la lista con una lista de Tango, o quita el vinculo con null.</summary>
        public async ValueTask<Response> ActualizarTango(int idListaPrecio, int? codListaTango)
        {
            var response = await Enviar(() => HttpClient.PutAsJsonAsync($"{URI_BASE}/{idListaPrecio}/tango",
                new ListaPrecioTangoRequest { CodListaTango = codListaTango, Usuario = SesionDTO.Nombre }));
            if (response == null)
                return SinConexion();

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode);

            return await Response.CreateAsync(response);
        }

        public async ValueTask<bool> Eliminar(int idListaPrecio)
        {
            var response = await Enviar(() => HttpClient.DeleteAsync($"{URI_BASE}/{idListaPrecio}"));
            return response?.IsSuccessStatusCode == true;
        }

        /// <summary>
        /// Precios de la lista. Data: List&lt;ListaPrecioImportadaItem&gt;. 403/404 si el usuario no la puede ver o ya no existe;
        /// otro estado (o sin conexión) si falló la consulta.
        /// </summary>
        public async ValueTask<Response> GetItems(int idListaPrecio)
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/{idListaPrecio}/items?idUsuario={SesionDTO.IdUsuario}"));
            if (response == null)
                return SinConexion();

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)(await response.Content.ReadFromJsonAsync<List<ListaPrecioImportadaItem>>() ?? new()));

            return new(response.StatusCode);
        }

        /// <summary>Excel original de la lista. DataBytes: el archivo; Message: su nombre.</summary>
        public async ValueTask<Response> GetArchivo(int idListaPrecio)
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/{idListaPrecio}/archivo?idUsuario={SesionDTO.IdUsuario}"));
            if (response == null)
                return SinConexion();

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
        /// Clientes de la cartera del usuario logueado (todos si es administrador) con su lista de precios. null si falló la
        /// consulta.
        /// </summary>
        public async ValueTask<List<ClienteListaPrecio>> GetMisListas()
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/vendedor?idUsuario={SesionDTO.IdUsuario}"));
            return response?.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<List<ClienteListaPrecio>>() ?? new()
                : null;
        }
        #endregion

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
