using GAPPLE.Shared.Requests;
using NPOI.SS.UserModel;
using NPOI.SS.Util;
using NPOI.XSSF.UserModel;
using System.Globalization;

namespace GAPPLE.Server.Helpers
{
    /// <summary>
    /// Arma un .xlsx a partir de una grilla exportada desde el cliente (<see cref="ExportarGrillaRequest"/>),
    /// escribiendo números y fechas como celdas tipadas para que se pueda operar sobre ellas en Excel.
    /// </summary>
    public static class ExcelGrilla
    {
        const int MaxAnchoCaracteres = 60;

        public static byte[] Generar(ExportarGrillaRequest request)
        {
            using var workbook = new XSSFWorkbook();
            var sheet = workbook.CreateSheet(NombreHojaValido(request.NombreHoja));
            var formato = workbook.CreateDataFormat();

            var fuenteNegrita = workbook.CreateFont();
            fuenteNegrita.IsBold = true;

            var estiloHeader = workbook.CreateCellStyle();
            estiloHeader.SetFont(fuenteNegrita);
            estiloHeader.FillForegroundColor = IndexedColors.Grey25Percent.Index;
            estiloHeader.FillPattern = FillPattern.SolidForeground;

            var estiloFecha = workbook.CreateCellStyle();
            estiloFecha.DataFormat = formato.GetFormat("dd/mm/yyyy");

            var estiloImporte = workbook.CreateCellStyle();
            estiloImporte.DataFormat = formato.GetFormat("#,##0.00");

            var estiloEntero = workbook.CreateCellStyle();
            estiloEntero.DataFormat = formato.GetFormat("0");

            var columnas = request.Columnas;
            var anchos = new int[columnas.Count];

            var header = sheet.CreateRow(0);
            for (int c = 0; c < columnas.Count; c++)
            {
                var cell = header.CreateCell(c);
                cell.SetCellValue(columnas[c].Titulo);
                cell.CellStyle = estiloHeader;
                anchos[c] = columnas[c].Titulo.Length;
            }

            for (int f = 0; f < request.Filas.Count; f++)
            {
                var valores = request.Filas[f];
                var row = sheet.CreateRow(f + 1);

                for (int c = 0; c < columnas.Count && c < valores.Count; c++)
                {
                    var valor = valores[c];
                    if (string.IsNullOrEmpty(valor))
                        continue;

                    var cell = row.CreateCell(c);
                    switch (columnas[c].Tipo)
                    {
                        case TipoColumnaExcel.Entero when long.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var entero):
                            cell.SetCellValue(entero);
                            cell.CellStyle = estiloEntero;
                            break;

                        case TipoColumnaExcel.Importe when decimal.TryParse(valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var importe):
                            cell.SetCellValue((double)importe);
                            cell.CellStyle = estiloImporte;
                            break;

                        case TipoColumnaExcel.Fecha when DateTime.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha):
                            cell.SetCellValue(fecha);
                            cell.CellStyle = estiloFecha;
                            valor = "00/00/0000";
                            break;

                        default:
                            cell.SetCellValue(valor);
                            break;
                    }

                    if (valor.Length > anchos[c])
                        anchos[c] = valor.Length;
                }
            }

            // AutoSizeColumn de NPOI depende de las fuentes instaladas en el servidor: se estima por largo de texto.
            for (int c = 0; c < columnas.Count; c++)
                sheet.SetColumnWidth(c, (Math.Min(anchos[c], MaxAnchoCaracteres) + 3) * 256);

            sheet.CreateFreezePane(0, 1);
            if (columnas.Count > 0)
                sheet.SetAutoFilter(new CellRangeAddress(0, request.Filas.Count, 0, columnas.Count - 1));

            using var ms = new MemoryStream();
            workbook.Write(ms, leaveOpen: true);
            return ms.ToArray();
        }

        static string NombreHojaValido(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre))
                return "Hoja1";
            var limpio = WorkbookUtil.CreateSafeSheetName(nombre.Trim());
            return limpio.Length > 31 ? limpio[..31] : limpio;
        }
    }
}
