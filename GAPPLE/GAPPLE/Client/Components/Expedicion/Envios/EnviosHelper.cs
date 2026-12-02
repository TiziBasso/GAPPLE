using System.Globalization;
using GAPPLE.Client.Entities;
using GAPPLE.Shared.Model;
using Radzen;

namespace GAPPLE.Client.Components.Expedicion.Envios
{
    /// <summary>Resultado de los modales de etiquetas y guía.</summary>
    /// <param name="Envio">La orden como quedó guardada.</param>
    /// <param name="PasarAGuia">Se eligió "Pasar a Guía": los datos quedaron guardados para la guía (se genera en Facturados).</param>
    /// <param name="Impresas">Se imprimieron etiquetas y se registró la impresión en este modal (no al cancelar).</param>
    public record ResultadoEnvioModal(EnvioExpedicion Envio, bool PasarAGuia = false, bool Impresas = false);

    /// <summary>Resultado del modal de guía cuando cambió algo: la pantalla lo notifica y refresca la grilla.</summary>
    public record ResultadoGuiaModal(NotificationSeverity Severidad, string Titulo, string Detalle);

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
        /// <summary>
        /// Lo más largo que entra completo en los 3 renglones de dirección de la etiqueta 10 x 10 (con la letra más chica, ver
        /// EtiquetaEnvio.TamanoDireccion). La guía la imprime completa.
        /// </summary>
        public const int MaxDireccionEtiqueta = 140;

        /// <summary>Errores a corregir antes de imprimir o pasar a la guía (el server vuelve a validar).</summary>
        /// <param name="requierePeso">La guía necesita los kg totales del pedido (los piden para circular).</param>
        /// <param name="etiqueta">Se van a imprimir etiquetas: la dirección tiene que entrar en la etiqueta.</param>
        public static List<string> Validar(EnvioExpedicion envio, bool requierePeso = false, bool etiqueta = false)
        {
            List<string> errores = new();
            if (string.IsNullOrWhiteSpace(envio.CodTransporte))
                errores.Add("Seleccioná el transporte.");
            if (string.IsNullOrWhiteSpace(envio.DireccionEntrega))
                errores.Add("Indicá la dirección de entrega.");
            else if (etiqueta && envio.DireccionEntrega.Trim().Length > MaxDireccionEtiqueta)
                errores.Add($"La dirección no entra en la etiqueta ({envio.DireccionEntrega.Trim().Length} caracteres, máximo {MaxDireccionEtiqueta}): abreviala.");
            if (requierePeso && envio.PesoTotalKg == null)
                errores.Add("Indicá los kg totales del pedido: se imprimen en la guía y son necesarios para circular.");
            if (envio.PesoTotalKg != null && envio.PesoTotalKg <= 0)
                errores.Add("Los kg totales del pedido deben ser mayores a 0.");
            else if (envio.PesoTotalKg > BultoExpedicion.MaxPesoKg)
                errores.Add("Los kg totales del pedido son demasiados: revisá el número.");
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

        /// <summary>
        /// Lo que le falta a un pedido para la guía, en pocas palabras ("kg", "transporte"...), para mostrarlo en la tabla de
        /// pedidos. Vacío si está completo. Los agregados a la caja de otro pedido toman todo del principal.
        /// </summary>
        public static List<string> Faltantes(EnvioExpedicion envio)
        {
            List<string> faltan = new();
            if (envio.EsAgregado)
                return faltan;
            if (string.IsNullOrWhiteSpace(envio.CodTransporte))
                faltan.Add("transporte");
            if (string.IsNullOrWhiteSpace(envio.DireccionEntrega))
                faltan.Add("dirección");
            if (envio.PesoTotalKg == null || envio.PesoTotalKg <= 0 || envio.PesoTotalKg > BultoExpedicion.MaxPesoKg)
                faltan.Add("kg");
            if (!envio.DetalleBultos.Any() || envio.DetalleBultos.Any(b => b.Cantidad <= 0 || string.IsNullOrWhiteSpace(b.TipoEmpaque))
                || envio.DetalleBultos.Sum(b => Math.Max(b.Cantidad, 0)) > BultoExpedicion.MaxBultos)
                faltan.Add("bultos");
            return faltan;
        }

        /// <summary>Errores devueltos por el server al guardar (o el mensaje de sin conexión, o porDefecto).</summary>
        public static List<string> Errores(Response response,
                                           string porDefecto = "No se pudieron guardar los datos del envío. Revisá la conexión y probá de nuevo; si sigue, avisá a sistemas.") =>
            response.IsBadRequest && response.Errors != null && response.Errors.Any()
                ? response.Errors.SelectMany(x => x.Value).ToList()
                // Un 404 llega sin mensaje: no es un problema de conexión sino que el pedido o la guía cambió
                : response.IsNotFound && string.IsNullOrWhiteSpace(response.Message)
                    ? new() { "El pedido o la guía ya no existe o cambió de estado. Cerrá esta ventana y volvé a buscar." }
                    : new() { !response.IsInternalServerError && !string.IsNullOrWhiteSpace(response.Message) ? response.Message : porDefecto };

        /// <summary>"11:15 hs" si es de hoy; si no, "17/11 11:15 hs".</summary>
        public static string Hora(DateTime? fecha) =>
            fecha is not DateTime f ? string.Empty
            : f.Date == DateTime.Today ? $"{f:HH:mm} hs"
            : $"{f:dd/MM HH:mm} hs";

        /// <summary>
        /// Sin los datos de la empresa no se imprime: etiquetas y guías saldrían con el remitente en blanco. null si están.
        /// </summary>
        public static string ErrorEmpresa(DatosEmpresa empresa) =>
            string.IsNullOrWhiteSpace(empresa?.Nombre)
                ? "No se pudieron cargar los datos de la empresa (remitente): no se puede imprimir. Cerrá esta ventana y recargá la pantalla."
                : null;

        /// <summary>
        /// Lo que se edita en los modales (transporte, dirección, kg, bultos y pedidos de la caja), para saber si al cancelar
        /// se pierde algo.
        /// </summary>
        public static string Huella(EnvioExpedicion envio) =>
            envio == null ? "" : string.Join("|",
                envio.Orden,
                envio.CodTransporte?.Trim(),
                envio.DireccionEntrega?.Trim(),
                envio.PesoTotalKg?.ToString("0.####", CultureInfo.InvariantCulture),
                string.Join(";", envio.DetalleBultos.Select(b => $"{b.TipoEmpaque}:{b.Cantidad}")),
                string.Join(";", envio.Agregados.Select(a => a.Orden)));

        /// <summary>Lo que sale impreso en las etiquetas y se puede cambiar en la guía: transporte, dirección y bultos (no los kg).</summary>
        public static string HuellaEtiqueta(EnvioExpedicion envio) =>
            envio == null ? "" : string.Join("|",
                envio.CodTransporte?.Trim(),
                envio.DireccionEntrega?.Trim(),
                string.Join(";", envio.DetalleBultos.Select(b => $"{b.TipoEmpaque}:{b.Cantidad}")));

        public static string Huella(IEnumerable<EnvioExpedicion> envios) => string.Join("\n", envios.Select(Huella));

        public static string NombreTransporte(IEnumerable<Transporte> transportes, string codTransporte, string porDefecto = null) =>
            transportes?.FirstOrDefault(t => string.Equals(t.CodigoTango?.Trim(), codTransporte?.Trim(), StringComparison.OrdinalIgnoreCase))?.Descripcion
            ?? porDefecto;
    }
}
