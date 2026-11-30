using System.Globalization;
using GAPPLE.Client.Entities;
using GAPPLE.Shared.Model;

namespace GAPPLE.Client.Components.Expedicion.Envios
{
    /// <summary>Resultado de los modales de etiquetas y guía.</summary>
    /// <param name="Envio">La orden como quedó guardada.</param>
    /// <param name="PasarAGuia">Se eligió "Pasar a Guía": hay que abrir la guía con estos datos.</param>
    public record ResultadoEnvioModal(EnvioExpedicion Envio, bool PasarAGuia = false);

    internal static class Formato
    {
        // Separadores argentinos explícitos: el Client corre con globalización recortada (igual que la pantalla de Stock)
        private static readonly NumberFormatInfo FormatoAR = new()
        {
            NumberGroupSeparator = ".",
            NumberDecimalSeparator = ",",
            NumberGroupSizes = [3]
        };

        public static string Pesos(decimal valor) => "$" + valor.ToString("N2", FormatoAR);

        /// <summary>"125,5 kg" / "1.200 kg": hasta 2 decimales, sin ceros de más.</summary>
        public static string Kilos(decimal valor) => valor.ToString("#,##0.##", FormatoAR) + " kg";
    }

    internal static class EnviosHelper
    {
        /// <summary>Errores a corregir antes de imprimir o pasar a la guía (el server vuelve a validar).</summary>
        /// <param name="requierePeso">La guía necesita los kg totales del pedido (los piden para circular).</param>
        public static List<string> Validar(EnvioExpedicion envio, bool requierePeso = false)
        {
            List<string> errores = new();
            if (string.IsNullOrWhiteSpace(envio.CodTransporte))
                errores.Add("Seleccioná el transporte.");
            if (string.IsNullOrWhiteSpace(envio.DireccionEntrega))
                errores.Add("Indicá la dirección de entrega.");
            if (requierePeso && envio.PesoTotalKg == null)
                errores.Add("Indicá los kg totales del pedido: se imprimen en la guía y son necesarios para circular.");
            if (envio.PesoTotalKg != null && (envio.PesoTotalKg <= 0 || envio.PesoTotalKg > BultoExpedicion.MaxPesoKg))
                errores.Add("Los kg totales del pedido deben ser mayores a 0.");
            if (!envio.DetalleBultos.Any())
                errores.Add("Cargá al menos un tipo de empaque.");
            if (envio.DetalleBultos.Any(x => string.IsNullOrWhiteSpace(x.TipoEmpaque)))
                errores.Add("Hay filas sin tipo de empaque.");
            if (envio.DetalleBultos.Any(x => x.Cantidad <= 0))
                errores.Add("La cantidad de cada tipo de empaque debe ser mayor a 0.");
            if (envio.DetalleBultos.Sum(x => Math.Max(x.Cantidad, 0)) > BultoExpedicion.MaxBultos)
                errores.Add($"No se pueden cargar más de {BultoExpedicion.MaxBultos} bultos.");
            return errores;
        }

        /// <summary>Errores devueltos por el server al guardar.</summary>
        public static List<string> Errores(Response response) =>
            response.IsBadRequest && response.Errors != null && response.Errors.Any()
                ? response.Errors.SelectMany(x => x.Value).ToList()
                : new() { "No se pudieron guardar los datos del envío. Intente nuevamente o contacte a sistemas." };

        /// <summary>"11:15 hs" si es de hoy; si no, "17/11 11:15 hs".</summary>
        public static string Hora(DateTime? fecha) =>
            fecha is not DateTime f ? string.Empty
            : f.Date == DateTime.Today ? $"{f:HH:mm} hs"
            : $"{f:dd/MM HH:mm} hs";

        public static string NombreTransporte(IEnumerable<Transporte> transportes, string codTransporte, string porDefecto = null) =>
            transportes?.FirstOrDefault(t => string.Equals(t.CodigoTango?.Trim(), codTransporte?.Trim(), StringComparison.OrdinalIgnoreCase))?.Descripcion
            ?? porDefecto;
    }
}
