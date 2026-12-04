using GAPPLE.Client.Entities;
using GAPPLE.Client.Helpers;
using GAPPLE.Shared.Model;
using GAPPLE.Shared.Requests;
using System.Net;
using System.Net.Http.Json;

namespace GAPPLE.Client.Services
{
    /// <summary>
    /// Notas de pedido en PDF que los vendedores mandan a sus clientes. Las mismas para todos: las cargan los administradores y
    /// las descargan los vendedores sin restricción.
    /// Los métodos no lanzan ante errores de conexión: devuelven null / false / un Response no OK.
    /// </summary>
    public class NotasPedidoService
    {
        private HttpClient HttpClient { get; }
        private SesionDTO SesionDTO { get; }
        private const string URI_BASE = "api/notaspedido";

        public NotasPedidoService(HttpClient httpClient, SesionDTO sesionDTO)
        {
            HttpClient = httpClient;
            SesionDTO = sesionDTO;
        }

        /// <summary>Todas las notas (sin el PDF). null si falló la consulta.</summary>
        public async ValueTask<List<NotaPedido>> GetNotas()
        {
            var response = await Enviar(() => HttpClient.GetAsync(URI_BASE));
            return response?.StatusCode == HttpStatusCode.OK
                ? await response.Content.ReadFromJsonAsync<List<NotaPedido>>() ?? new()
                : null;
        }

        /// <summary>Crea la nota o, con IdNotaPedido, reemplaza su PDF. Data: id de la nota.</summary>
        public async ValueTask<Response> Guardar(NotaPedidoArchivoRequest request)
        {
            request.Usuario = SesionDTO.Nombre;
            var response = await Enviar(() => HttpClient.PostAsJsonAsync(URI_BASE, request));
            if (response == null)
                return new(HttpStatusCode.ServiceUnavailable, MensajesHelper.HttpRequestException);

            if (response.StatusCode == HttpStatusCode.OK)
                return new(response.StatusCode, (object)await response.Content.ReadFromJsonAsync<int>());

            return await Response.CreateAsync(response);
        }

        public async ValueTask<bool> Eliminar(int idNotaPedido)
        {
            var response = await Enviar(() => HttpClient.DeleteAsync($"{URI_BASE}/{idNotaPedido}"));
            return response?.IsSuccessStatusCode == true;
        }

        /// <summary>El PDF. DataBytes: el archivo; Message: su nombre.</summary>
        public async ValueTask<Response> GetArchivo(int idNotaPedido)
        {
            var response = await Enviar(() => HttpClient.GetAsync($"{URI_BASE}/{idNotaPedido}/archivo"));
            if (response == null)
                return new(HttpStatusCode.ServiceUnavailable, MensajesHelper.HttpRequestException);

            if (response.StatusCode != HttpStatusCode.OK)
                return new(response.StatusCode);

            var disposition = response.Content.Headers.ContentDisposition;
            return new(response.StatusCode, await response.Content.ReadAsByteArrayAsync())
            {
                Message = (disposition?.FileNameStar ?? disposition?.FileName)?.Trim('"')
            };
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
    }
}
