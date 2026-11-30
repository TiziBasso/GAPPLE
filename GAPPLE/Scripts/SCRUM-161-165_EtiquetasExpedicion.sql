-- SCRUM-161 / 163 / 164 / 165: pantalla "Etiquetas y Expedicion" (/expedicion/etiquetas)
--  * ExpedicionEnvios: una fila por orden (los 8 digitos de CodigoOrden, compartidos por el pedido F y el X) con el transporte
--    y la direccion confirmados en Expedicion, y la trazabilidad de impresion de etiquetas y de guia (usuario, hora y bultos).
--  * ExpedicionBultos: tipos de empaque y cantidades de la orden. De aca salen las etiquetas correlativas (1/N) y la guia.
--  * Fases de la pantalla: 1 - Preparados = pedidos despachados en Expedicion (estado 4, pendientes de pasar a Tango);
--    2 - Facturados = pedidos en Tango (estado 5). Se definen solo en prc_get_ExpedicionEnvios.
-- Aplicar ANTES de desplegar la version de la app que usa /expedicion/etiquetas. Se puede volver a correr.

IF OBJECT_ID('dbo.ExpedicionEnvios', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExpedicionEnvios
    (
        Orden             NVARCHAR(20)  NOT NULL CONSTRAINT PK_ExpedicionEnvios PRIMARY KEY,
        CodTransporte     NVARCHAR(20)  NULL,
        DireccionEntrega  NVARCHAR(300) NULL,
        PesoTotalKg       DECIMAL(10,2) NULL,
        EtiquetasUsuario  NVARCHAR(50)  NULL,
        EtiquetasFecha    DATETIME      NULL,
        EtiquetasBultos   INT           NULL,
        GuiaUsuario       NVARCHAR(50)  NULL,
        GuiaFecha         DATETIME      NULL,
        GuiaBultos        INT           NULL,
        AltaUsuario       NVARCHAR(50)  NULL,
        AltaRegistro      DATETIME      NOT NULL CONSTRAINT DF_ExpedicionEnvios_AltaRegistro DEFAULT GETDATE(),
        EdicionUsuario    NVARCHAR(50)  NULL,
        EdicionRegistro   DATETIME      NULL
    );
END
GO

-- Kg totales del pedido: se cargan en la guia y se imprimen (los piden para circular)
IF COL_LENGTH('dbo.ExpedicionEnvios', 'PesoTotalKg') IS NULL
    ALTER TABLE dbo.ExpedicionEnvios ADD PesoTotalKg DECIMAL(10,2) NULL;
GO

IF OBJECT_ID('dbo.ExpedicionBultos', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExpedicionBultos
    (
        Orden        NVARCHAR(20) NOT NULL,
        Renglon      INT          NOT NULL,
        TipoEmpaque  NVARCHAR(50) NOT NULL,
        Cantidad     INT          NOT NULL CONSTRAINT CK_ExpedicionBultos_Cantidad CHECK (Cantidad > 0),
        CONSTRAINT PK_ExpedicionBultos PRIMARY KEY (Orden, Renglon),
        CONSTRAINT FK_ExpedicionBultos_Envio FOREIGN KEY (Orden) REFERENCES dbo.ExpedicionEnvios (Orden) ON DELETE CASCADE
    );
END
GO

-- Pedidos de la pantalla, una fila por orden (el pedido F y el X juntos, igual que prc_get_PedidosCabeceraExpedicion).
-- Transporte y direccion: los confirmados en Expedicion; si todavia no se cargaron, los del pedido.
-- @pFase: 1 = Preparados, 2 = Facturados, NULL = las dos. Desde / Hasta filtran por la fecha de alta del pedido.
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ExpedicionEnvios]
    @pFase         INT = NULL,
    @pDesde        DATE = NULL,
    @pHasta        DATE = NULL,
    @pOrden        NVARCHAR(20) = NULL,
    @pOrdenCompra  NVARCHAR(100) = NULL,
    @pCliente      NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Estado del pedido de cada fase. Para sumar a Preparados los pedidos armados se cambia solo aca.
    DECLARE @EstadoPreparado INT = 4, @EstadoFacturado INT = 5;

    SELECT CASE WHEN PC2.IdPedido IS NULL THEN CAST(PC1.IdPedido AS NVARCHAR)
                ELSE CAST(PC1.IdPedido AS NVARCHAR) + ', ' + CAST(PC2.IdPedido AS NVARCHAR) END AS IdPedidos,
           RIGHT(PC1.CodigoOrden, 8) AS Orden,
           CASE WHEN PC1.IdEstado = @EstadoFacturado THEN 2 ELSE 1 END AS Fase,
           PC1.AltaRegistro AS Fecha,
           PC1.Observaciones AS OrdenCompra,
           PC1.CodigoCliente,
           C.RazonSocial,
           ISNULL(E.CodTransporte, PC1.CodTransporte) AS CodTransporte,
           T.Descripcion AS Transporte,
           ISNULL(E.DireccionEntrega, PC1.EntregarEn) AS DireccionEntrega,
           E.PesoTotalKg,
           ISNULL((SELECT SUM(B.Cantidad) FROM dbo.ExpedicionBultos B WHERE B.Orden = RIGHT(PC1.CodigoOrden, 8)), 0) AS Bultos,
           CAST(CASE WHEN E.Orden IS NULL THEN 0 ELSE 1 END AS BIT) AS DatosGuardados,
           E.EtiquetasUsuario, E.EtiquetasFecha, E.EtiquetasBultos,
           E.GuiaUsuario, E.GuiaFecha, E.GuiaBultos
    FROM dbo.PedidosCabecera PC1
    INNER JOIN dbo.Clientes C ON C.CodigoCliente = PC1.CodigoCliente
    LEFT JOIN dbo.PedidosCabecera PC2 ON RIGHT(PC1.CodigoOrden, 8) = RIGHT(PC2.CodigoOrden, 8)
                                     AND PC1.IdPedido <> PC2.IdPedido AND PC1.IdEstado = PC2.IdEstado
    LEFT JOIN dbo.ExpedicionEnvios E ON E.Orden = RIGHT(PC1.CodigoOrden, 8)
    LEFT JOIN dbo.Transportes T ON T.CodigoTango = ISNULL(E.CodTransporte, PC1.CodTransporte)
    WHERE (PC2.IdPedido IS NULL OR PC1.IdPedido < PC2.IdPedido)
      AND (   (@pFase IS NULL AND PC1.IdEstado IN (@EstadoPreparado, @EstadoFacturado))
           OR (@pFase = 1 AND PC1.IdEstado = @EstadoPreparado)
           OR (@pFase = 2 AND PC1.IdEstado = @EstadoFacturado))
      AND (@pDesde IS NULL OR PC1.AltaRegistro >= @pDesde)
      AND (@pHasta IS NULL OR PC1.AltaRegistro < DATEADD(DAY, 1, @pHasta))
      AND (@pOrden IS NULL OR RIGHT(PC1.CodigoOrden, 8) LIKE '%' + @pOrden + '%')
      AND (@pOrdenCompra IS NULL OR PC1.Observaciones LIKE '%' + @pOrdenCompra + '%')
      AND (@pCliente IS NULL OR C.RazonSocial LIKE '%' + @pCliente + '%' OR PC1.CodigoCliente LIKE '%' + @pCliente + '%')
    ORDER BY PC1.IdPedido DESC;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_get_ExpedicionBultos]
    @pOrden NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Renglon, TipoEmpaque, Cantidad
    FROM dbo.ExpedicionBultos
    WHERE Orden = @pOrden
    ORDER BY Renglon;
END
GO

-- Alta o modificacion del transporte y la direccion de la orden. Borra sus bultos: la aplicacion los vuelve a insertar
-- (prc_ins_ExpedicionBulto) en la misma transaccion.
-- @pImpresion: NULL = solo guardar, 'E' = se imprimieron las etiquetas, 'G' = se imprimio la guia.
CREATE OR ALTER PROCEDURE [dbo].[prc_upd_ExpedicionEnvio]
    @pOrden             NVARCHAR(20),
    @pCodTransporte     NVARCHAR(20) = NULL,
    @pDireccionEntrega  NVARCHAR(300) = NULL,
    @pPesoTotalKg       DECIMAL(10,2) = NULL,
    @pTotalBultos       INT,
    @pImpresion         CHAR(1) = NULL,
    @pUsuario           NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM dbo.ExpedicionEnvios WHERE Orden = @pOrden)
        UPDATE dbo.ExpedicionEnvios
        SET CodTransporte    = @pCodTransporte,
            DireccionEntrega = @pDireccionEntrega,
            PesoTotalKg      = @pPesoTotalKg,
            EtiquetasUsuario = CASE WHEN @pImpresion = 'E' THEN @pUsuario ELSE EtiquetasUsuario END,
            EtiquetasFecha   = CASE WHEN @pImpresion = 'E' THEN GETDATE() ELSE EtiquetasFecha END,
            EtiquetasBultos  = CASE WHEN @pImpresion = 'E' THEN @pTotalBultos ELSE EtiquetasBultos END,
            GuiaUsuario      = CASE WHEN @pImpresion = 'G' THEN @pUsuario ELSE GuiaUsuario END,
            GuiaFecha        = CASE WHEN @pImpresion = 'G' THEN GETDATE() ELSE GuiaFecha END,
            GuiaBultos       = CASE WHEN @pImpresion = 'G' THEN @pTotalBultos ELSE GuiaBultos END,
            EdicionUsuario   = @pUsuario,
            EdicionRegistro  = GETDATE()
        WHERE Orden = @pOrden;
    ELSE
        INSERT INTO dbo.ExpedicionEnvios
            (Orden, CodTransporte, DireccionEntrega, PesoTotalKg,
             EtiquetasUsuario, EtiquetasFecha, EtiquetasBultos,
             GuiaUsuario, GuiaFecha, GuiaBultos, AltaUsuario)
        VALUES
            (@pOrden, @pCodTransporte, @pDireccionEntrega, @pPesoTotalKg,
             CASE WHEN @pImpresion = 'E' THEN @pUsuario END, CASE WHEN @pImpresion = 'E' THEN GETDATE() END,
             CASE WHEN @pImpresion = 'E' THEN @pTotalBultos END,
             CASE WHEN @pImpresion = 'G' THEN @pUsuario END, CASE WHEN @pImpresion = 'G' THEN GETDATE() END,
             CASE WHEN @pImpresion = 'G' THEN @pTotalBultos END,
             @pUsuario);

    DELETE FROM dbo.ExpedicionBultos WHERE Orden = @pOrden;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_ins_ExpedicionBulto]
    @pOrden        NVARCHAR(20),
    @pRenglon      INT,
    @pTipoEmpaque  NVARCHAR(50),
    @pCantidad     INT
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.ExpedicionBultos (Orden, Renglon, TipoEmpaque, Cantidad)
    VALUES (@pOrden, @pRenglon, @pTipoEmpaque, @pCantidad);
END
GO

/* ------------------------------------------------------------------------------------------------------------------
   SCRUM-165: factura de Tango de cada orden  ***  A COMPLETAR  ***
   Recibe los numeros de orden (los 8 digitos, separados por coma) y tiene que devolver una fila por orden facturada:
       Orden NVARCHAR(20), Comprobante NVARCHAR(40) (ej. 'FC-A 0004-00615267'), Importe DECIMAL(18,2), Fecha DATE
   PedidosCabecera.NroPedidoTango guarda el numero de pedido que devolvio Tango al pasar el pedido (OrdenesController.PasarATango).
   Con ese numero hay que buscar la factura en las tablas de Tango (las de comprobantes de facturacion; verificar cuales
   vinculan el pedido con la factura). Para recibir la lista: STRING_SPLIT(@pOrdenes, ',').
   Mientras no se complete no devuelve filas y la pantalla muestra "Sin factura en Tango".
   Se crea solo si no existe, para que volver a correr este script no pise la version completada.
------------------------------------------------------------------------------------------------------------------ */
IF OBJECT_ID('dbo.prc_get_ExpedicionFacturasTango', 'P') IS NULL
    EXEC('
CREATE PROCEDURE [dbo].[prc_get_ExpedicionFacturasTango]
    @pOrdenes NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(NULL AS NVARCHAR(20)) AS Orden,
           CAST(NULL AS NVARCHAR(40)) AS Comprobante,
           CAST(NULL AS DECIMAL(18, 2)) AS Importe,
           CAST(NULL AS DATE) AS Fecha
    WHERE 1 = 0;
END');
GO
