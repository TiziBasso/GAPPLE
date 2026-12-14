-- SCRUM-171: Carga manual de Órdenes en formato grilla.
-- Devuelve en UNA sola consulta el catálogo completo de SKUs activos que se pueden cargar
-- en una orden manual (mismas líneas que prc_get_Lineas), con precio de la lista indicada,
-- en el orden comercial. El filtro por Marca/Línea se hace en el cliente.
-- Orden: DOROTHY GRAY primero, después cada marca alfabéticamente y dentro de ella Productos.Orden
-- (se numera por marca: ordenar solo por Orden mezclaba las marcas). La orden se guarda en este
-- orden (NLinea) y así sale en la impresión desde Órdenes, que lee por NLinea (prc_get_PedidosDetalle).
-- Es el mismo criterio que prc_get_PedidosDetalleExpedicion, con Orden en vez de OrdenDeposito.
-- Una fila por SKU: ROW_NUMBER / TOP 1 evitan duplicados por clasificaciones,
-- complementos o precios cargados más de una vez.
-- La familia se resuelve en una sola pasada (CTE con ROW_NUMBER): ProductosPorClasificacion no tiene
-- índice y un APPLY correlacionado por producto tardaba ~570 ms contra ~20 ms así.
-- Aplicar ANTES de desplegar la versión de la app que llama a api/productos/catalogoorden.

CREATE OR ALTER PROCEDURE [dbo].[prc_get_ProductosCatalogoOrden]
    @pCodListaPrecio NVARCHAR(10)
AS
BEGIN
    SET NOCOUNT ON;

    WITH fam AS (
        SELECT ppc.CodProducto, cv.Descripcion AS Familia,
               ROW_NUMBER() OVER (PARTITION BY ppc.CodProducto ORDER BY cv.Descripcion) AS rn
        FROM ProductosPorClasificacion ppc
        INNER JOIN ClasificacionesV2 cv ON cv.CodigoTango = ppc.CodClasificacion
        WHERE cv.Descripcion NOT LIKE 'DESCUENTOS'
    )
    SELECT p.IdProducto, p.CodigoProducto, p.Descripcion, p.Linea, fam.Familia, p.Orden,
           comp.CodigoRelacionado AS CodigoComplemento, pr.Precio
    FROM Productos p
    INNER JOIN fam ON fam.CodProducto = p.CodigoProducto AND fam.rn = 1
    OUTER APPLY (SELECT TOP 1 pc.CodigoRelacionado
                 FROM ProductoComplemento pc
                 WHERE pc.CodigoPrincipal = p.CodigoProducto) comp
    OUTER APPLY (SELECT TOP 1 x.Precio
                 FROM Precios x
                 WHERE x.CodLista = @pCodListaPrecio AND x.CodigoProducto = p.CodigoProducto) pr
    WHERE p.Pasivo = 0
      AND p.Linea IN (SELECT Descripcion FROM ClasificacionesV2
                      WHERE CodigoTangoPadre = 1 AND Descripcion NOT IN ('FADELCOS', 'COMPRAS'))
    ORDER BY CASE WHEN p.Linea = 'DOROTHY GRAY' THEN 0 ELSE 1 END,
             p.Linea,
             p.Orden,
             p.CodigoProducto;
END
GO
