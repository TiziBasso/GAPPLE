using GAPPLE.Server.Data;
using GAPPLE.Shared.Model;
using Microsoft.AspNetCore.Mvc;
using System.Data;
using System.Globalization;

namespace GAPPLE.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StockController : ControllerBase
    {
        private string DefaultConnection { get; }

        public StockController(IConfiguration configuration)
        {
            DefaultConnection = configuration.GetConnectionString("DefaultConnection");
        }

        // GET api/stock?codigo=...&descripcion=...&marca=...
        // Devuelve una fila por producto con los saldos de los depositos 01 y 6 ya
        // pivoteados. La pantalla trae todo el dataset y filtra en memoria.
        // Viene agrupado por marca (en el orden de prc_get_Lineas, como la carga de pedidos; las marcas que no
        // devuelve el SP van despues, alfabeticas, y "sin marca" al final) y dentro de cada marca por el Orden del
        // maestro de productos (no el de deposito) y despues por codigo, el mismo criterio que la carga de pedidos.
        // Los codigos que no estan en el maestro van al final de su marca, en el orden en que los devuelve el SP.
        [HttpGet]
        public IActionResult GetStock(string? codigo = null, string? descripcion = null, string? marca = null)
        {
            try
            {
                DA_Stock da = new(DefaultConnection);
                List<StockConsolidado> lista = [];
                DA_Producto daP = new(DefaultConnection);
                var ordenPorCodigo = daP.ObtenerOrdenPorCodigo();

                // Orden de las marcas: el mismo en que prc_get_Lineas las devuelve a la carga de pedidos
                Dictionary<string, int> ordenPorMarca = new(StringComparer.OrdinalIgnoreCase);
                using (DataTable dtLineas = daP.GetLineas())
                    foreach (DataRow row in dtLineas.Rows)
                        ordenPorMarca.TryAdd(row["Linea"].ToString().Trim(), ordenPorMarca.Count);

                using DataTable dt = da.ObtenerStock(codigo, descripcion, marca);

                foreach (DataRow row in dt.Rows)
                {
                    string marcaFila = LeerTexto(row, "Marca");

                    lista.Add(new StockConsolidado
                    {
                        Codigo = LeerTexto(row, "Codigo"),
                        Descripcion = LeerTexto(row, "Descripcion"),
                        Marca = string.IsNullOrWhiteSpace(marcaFila) ? StockConsolidado.SinMarca : marcaFila,
                        Dep01 = LeerDecimal(row, "Dep01"),
                        Dep06 = LeerDecimal(row, "Dep06"),
                        Pendientes = LeerDecimal(row, "Pendientes")
                    });
                }

                // El Orden del maestro se numera por linea (cada marca arranca de 0), por eso primero se agrupa
                // por marca y recien dentro de cada marca se aplica Orden + codigo, igual que la carga de pedidos.
                // OrderBy es estable: los que no estan en el maestro quedan con la misma clave y conservan el orden del SP
                var ordenados = lista
                    .Select(x => (Item: x, Orden: x.Codigo != null && ordenPorCodigo.TryGetValue(x.Codigo, out int orden) ? orden : (int?)null))
                    .OrderBy(x => x.Item.Marca == StockConsolidado.SinMarca)
                    .ThenBy(x => ordenPorMarca.TryGetValue(x.Item.Marca, out int posMarca) ? posMarca : int.MaxValue)
                    .ThenBy(x => x.Item.Marca, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.Orden == null)
                    .ThenBy(x => x.Orden ?? 0)
                    .ThenBy(x => x.Orden == null ? string.Empty : x.Item.Codigo, StringComparer.OrdinalIgnoreCase)
                    .Select(x => x.Item)
                    .ToList();

                return Ok(ordenados);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        // ─── Lectura defensiva: si el script del SP todavia no se aplico, la app no rompe ───
        private static string LeerTexto(DataRow row, string columna)
            => row.Table.Columns.Contains(columna) && row[columna] != DBNull.Value
                   ? row[columna].ToString().Trim()
                   : null;

        private static decimal LeerDecimal(DataRow row, string columna)
        {
            if (!row.Table.Columns.Contains(columna) || row[columna] == DBNull.Value)
                return 0;

            return decimal.TryParse(Convert.ToString(row[columna], CultureInfo.InvariantCulture),
                                    NumberStyles.Any, CultureInfo.InvariantCulture, out decimal valor)
                       ? valor
                       : 0;
        }
    }
}
