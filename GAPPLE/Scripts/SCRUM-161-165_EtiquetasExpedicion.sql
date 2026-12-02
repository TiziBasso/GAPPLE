-- SCRUM-161 / 163 / 164 / 165: pantalla "Etiquetas y Expedicion" (/expedicion/etiquetas)
--  * ExpedicionEnvios: una fila por orden (los 8 digitos de CodigoOrden, compartidos por el pedido F y el X) con el transporte
--    y la direccion confirmados en Expedicion, y la trazabilidad de impresion de etiquetas y de guia (usuario, hora y bultos).
--  * ExpedicionBultos: tipos de empaque y cantidades de la orden. De aca salen las etiquetas correlativas (1/N) y la guia.
--  * Misma caja: varios pedidos del mismo cliente pueden viajar en los mismos bultos (ej. un complemento). El principal tiene
--    los bultos y los kg; los otros (ExpedicionEnvios.OrdenPrincipal) no tienen bultos propios, salen en sus etiquetas y van
--    en la misma guia.
--  * ExpedicionGuias / ExpedicionGuiaOrdenes: guias de remision con numero correlativo; cada una agrupa una o varias
--    ordenes facturadas de un mismo cliente (lo valida la aplicacion).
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
        OrdenPrincipal    NVARCHAR(20)  NULL,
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

-- Misma caja: pedido en cuyos bultos viaja este (NULL = tiene bultos propios). Transporte, direccion e impresion de
-- etiquetas se copian del principal.
IF COL_LENGTH('dbo.ExpedicionEnvios', 'OrdenPrincipal') IS NULL
    ALTER TABLE dbo.ExpedicionEnvios ADD OrdenPrincipal NVARCHAR(20) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ExpedicionEnvios_OrdenPrincipal' AND object_id = OBJECT_ID('dbo.ExpedicionEnvios'))
    CREATE INDEX IX_ExpedicionEnvios_OrdenPrincipal ON dbo.ExpedicionEnvios (OrdenPrincipal);
GO

-- Guias de remision: una guia agrupa una o varias ordenes facturadas de un mismo cliente (lo valida la aplicacion). Numero
-- correlativo propio. Una orden puede estar en una sola guia vigente (no anulada); para cambiarla se anula la guia y se
-- genera otra. Las columnas Guia* de ExpedicionEnvios quedan sin uso (eran de la guia de una sola orden).
IF OBJECT_ID('dbo.ExpedicionGuias', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExpedicionGuias
    (
        IdGuia            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ExpedicionGuias PRIMARY KEY,
        Numero            INT           NOT NULL CONSTRAINT UQ_ExpedicionGuias_Numero UNIQUE,
        Fecha             DATE          NOT NULL,
        ImpresionUsuario  NVARCHAR(50)  NULL,
        ImpresionFecha    DATETIME      NULL,
        Impresiones       INT           NOT NULL CONSTRAINT DF_ExpedicionGuias_Impresiones DEFAULT 0,
        Anulada           BIT           NOT NULL CONSTRAINT DF_ExpedicionGuias_Anulada DEFAULT 0,
        AnulacionUsuario  NVARCHAR(50)  NULL,
        AnulacionFecha    DATETIME      NULL,
        AltaUsuario       NVARCHAR(50)  NULL,
        AltaRegistro      DATETIME      NOT NULL CONSTRAINT DF_ExpedicionGuias_AltaRegistro DEFAULT GETDATE()
    );
END
GO

-- Ordenes de cada guia, con la factura de Tango tal como salio impresa (comprobante e importe = valor declarado)
IF OBJECT_ID('dbo.ExpedicionGuiaOrdenes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExpedicionGuiaOrdenes
    (
        IdGuia       INT           NOT NULL,
        Orden        NVARCHAR(20)  NOT NULL,
        Renglon      INT           NOT NULL,
        Comprobante  NVARCHAR(40)  NULL,
        Importe      DECIMAL(18,2) NULL,
        CONSTRAINT PK_ExpedicionGuiaOrdenes PRIMARY KEY (IdGuia, Orden),
        CONSTRAINT FK_ExpedicionGuiaOrdenes_Guia FOREIGN KEY (IdGuia) REFERENCES dbo.ExpedicionGuias (IdGuia)
    );
    CREATE INDEX IX_ExpedicionGuiaOrdenes_Orden ON dbo.ExpedicionGuiaOrdenes (Orden);
END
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
-- @pGuia: numero de una guia vigente (para encontrarla sin saber sus pedidos).
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ExpedicionEnvios]
    @pFase         INT = NULL,
    @pDesde        DATE = NULL,
    @pHasta        DATE = NULL,
    @pOrden        NVARCHAR(20) = NULL,
    @pOrdenCompra  NVARCHAR(100) = NULL,
    @pCliente      NVARCHAR(100) = NULL,
    @pGuia         INT = NULL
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
           E.OrdenPrincipal,
           -- Pedidos que viajan en los bultos de este, separados por coma
           STUFF((SELECT ',' + A.Orden FROM dbo.ExpedicionEnvios A WHERE A.OrdenPrincipal = RIGHT(PC1.CodigoOrden, 8)
                  ORDER BY A.Orden FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 1, '') AS Agregados,
           G.IdGuia, G.Numero AS GuiaNumero, G.ImpresionUsuario AS GuiaUsuario, G.ImpresionFecha AS GuiaFecha
    FROM dbo.PedidosCabecera PC1
    INNER JOIN dbo.Clientes C ON C.CodigoCliente = PC1.CodigoCliente
    LEFT JOIN dbo.PedidosCabecera PC2 ON RIGHT(PC1.CodigoOrden, 8) = RIGHT(PC2.CodigoOrden, 8)
                                     AND PC1.IdPedido <> PC2.IdPedido AND PC1.IdEstado = PC2.IdEstado
    LEFT JOIN dbo.ExpedicionEnvios E ON E.Orden = RIGHT(PC1.CodigoOrden, 8)
    LEFT JOIN dbo.Transportes T ON T.CodigoTango = ISNULL(E.CodTransporte, PC1.CodTransporte)
    -- Guia vigente de la orden (a lo sumo una)
    OUTER APPLY (SELECT TOP 1 EG.IdGuia, EG.Numero, EG.ImpresionUsuario, EG.ImpresionFecha
                 FROM dbo.ExpedicionGuiaOrdenes GOR INNER JOIN dbo.ExpedicionGuias EG ON EG.IdGuia = GOR.IdGuia
                 WHERE GOR.Orden = RIGHT(PC1.CodigoOrden, 8) AND EG.Anulada = 0
                 ORDER BY EG.IdGuia DESC) G
    WHERE (PC2.IdPedido IS NULL OR PC1.IdPedido < PC2.IdPedido)
      AND (   (@pFase IS NULL AND PC1.IdEstado IN (@EstadoPreparado, @EstadoFacturado))
           OR (@pFase = 1 AND PC1.IdEstado = @EstadoPreparado)
           OR (@pFase = 2 AND PC1.IdEstado = @EstadoFacturado))
      AND (@pDesde IS NULL OR PC1.AltaRegistro >= @pDesde)
      AND (@pHasta IS NULL OR PC1.AltaRegistro < DATEADD(DAY, 1, @pHasta))
      AND (@pOrden IS NULL OR RIGHT(PC1.CodigoOrden, 8) LIKE '%' + @pOrden + '%')
      AND (@pOrdenCompra IS NULL OR PC1.Observaciones LIKE '%' + @pOrdenCompra + '%')
      AND (@pCliente IS NULL OR C.RazonSocial LIKE '%' + @pCliente + '%' OR PC1.CodigoCliente LIKE '%' + @pCliente + '%')
      AND (@pGuia IS NULL OR G.Numero = @pGuia)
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
-- (prc_ins_ExpedicionBulto) en la misma transaccion. Transporte, direccion e impresion se copian a los pedidos que viajan
-- en la misma caja.
-- @pImpresion: NULL = solo guardar, 'E' = se imprimieron las etiquetas ('G' quedo de la guia por orden: ya no se usa).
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

    UPDATE dbo.ExpedicionEnvios
    SET CodTransporte    = @pCodTransporte,
        DireccionEntrega = @pDireccionEntrega,
        EtiquetasUsuario = CASE WHEN @pImpresion = 'E' THEN @pUsuario ELSE EtiquetasUsuario END,
        EtiquetasFecha   = CASE WHEN @pImpresion = 'E' THEN GETDATE() ELSE EtiquetasFecha END,
        EtiquetasBultos  = CASE WHEN @pImpresion = 'E' THEN @pTotalBultos ELSE EtiquetasBultos END,
        EdicionUsuario   = @pUsuario,
        EdicionRegistro  = GETDATE()
    WHERE OrdenPrincipal = @pOrden;

    DELETE FROM dbo.ExpedicionBultos WHERE Orden = @pOrden;
END
GO

-- Misma caja: el pedido @pOrden pasa a viajar en los bultos de @pOrdenPrincipal (el principal ya tiene que estar guardado).
-- Toma transporte, direccion e impresion de etiquetas del principal y pierde sus bultos y kg propios.
CREATE OR ALTER PROCEDURE [dbo].[prc_upd_ExpedicionEnvioAgregar]
    @pOrden           NVARCHAR(20),
    @pOrdenPrincipal  NVARCHAR(20),
    @pUsuario         NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Mensaje NVARCHAR(200);
    DECLARE @Otro NVARCHAR(20) = (SELECT OrdenPrincipal FROM dbo.ExpedicionEnvios WITH (UPDLOCK, HOLDLOCK) WHERE Orden = @pOrden);
    IF @Otro IS NOT NULL AND @Otro <> @pOrdenPrincipal
    BEGIN
        SET @Mensaje = CONCAT('El pedido ', @pOrden, ' ya va en la caja del pedido ', @Otro, '.');
        RAISERROR(@Mensaje, 16, 1);
        RETURN;
    END
    IF EXISTS (SELECT 1 FROM dbo.ExpedicionEnvios WITH (UPDLOCK, HOLDLOCK) WHERE OrdenPrincipal = @pOrden)
    BEGIN
        SET @Mensaje = CONCAT('El pedido ', @pOrden, ' tiene otros pedidos en su caja.');
        RAISERROR(@Mensaje, 16, 1);
        RETURN;
    END
    IF NOT EXISTS (SELECT 1 FROM dbo.ExpedicionEnvios WHERE Orden = @pOrdenPrincipal AND OrdenPrincipal IS NULL)
    BEGIN
        SET @Mensaje = CONCAT('El pedido ', @pOrdenPrincipal, ' no puede llevar otros pedidos en su caja.');
        RAISERROR(@Mensaje, 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.ExpedicionEnvios WHERE Orden = @pOrden)
        UPDATE E
        SET OrdenPrincipal   = @pOrdenPrincipal,
            CodTransporte    = P.CodTransporte,
            DireccionEntrega = P.DireccionEntrega,
            PesoTotalKg      = NULL,
            EtiquetasUsuario = P.EtiquetasUsuario,
            EtiquetasFecha   = P.EtiquetasFecha,
            EtiquetasBultos  = P.EtiquetasBultos,
            EdicionUsuario   = @pUsuario,
            EdicionRegistro  = GETDATE()
        FROM dbo.ExpedicionEnvios E
        CROSS JOIN dbo.ExpedicionEnvios P
        WHERE E.Orden = @pOrden AND P.Orden = @pOrdenPrincipal;
    ELSE
        INSERT INTO dbo.ExpedicionEnvios
            (Orden, OrdenPrincipal, CodTransporte, DireccionEntrega, EtiquetasUsuario, EtiquetasFecha, EtiquetasBultos, AltaUsuario)
        SELECT @pOrden, @pOrdenPrincipal, P.CodTransporte, P.DireccionEntrega, P.EtiquetasUsuario, P.EtiquetasFecha, P.EtiquetasBultos, @pUsuario
        FROM dbo.ExpedicionEnvios P
        WHERE P.Orden = @pOrdenPrincipal;

    DELETE FROM dbo.ExpedicionBultos WHERE Orden = @pOrden;
END
GO

-- Misma caja: saca de la caja de @pOrdenPrincipal el pedido @pOrden (NULL = todos). Quedan sin etiquetas: hay que
-- rotularlos solos. @pReiniciarEtiquetas = 1: las etiquetas del principal tambien quedan sin imprimir (nombraban al pedido).
CREATE OR ALTER PROCEDURE [dbo].[prc_upd_ExpedicionEnvioSeparar]
    @pOrdenPrincipal      NVARCHAR(20),
    @pOrden               NVARCHAR(20) = NULL,
    @pReiniciarEtiquetas  BIT = 0,
    @pUsuario             NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.ExpedicionEnvios
    SET OrdenPrincipal   = NULL,
        EtiquetasUsuario = NULL,
        EtiquetasFecha   = NULL,
        EtiquetasBultos  = NULL,
        EdicionUsuario   = @pUsuario,
        EdicionRegistro  = GETDATE()
    WHERE OrdenPrincipal = @pOrdenPrincipal AND (@pOrden IS NULL OR Orden = @pOrden);

    IF @pReiniciarEtiquetas = 1
        UPDATE dbo.ExpedicionEnvios
        SET EtiquetasUsuario = NULL,
            EtiquetasFecha   = NULL,
            EtiquetasBultos  = NULL,
            EdicionUsuario   = @pUsuario,
            EdicionRegistro  = GETDATE()
        WHERE Orden = @pOrdenPrincipal OR OrdenPrincipal = @pOrdenPrincipal;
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

-- Alta de una guia: toma el siguiente numero correlativo. La aplicacion la llama dentro de una transaccion junto con
-- prc_ins_ExpedicionGuiaOrden (y el guardado de los datos de envio de cada orden).
CREATE OR ALTER PROCEDURE [dbo].[prc_ins_ExpedicionGuia]
    @pUsuario NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Numero INT = (SELECT ISNULL(MAX(Numero), 0) + 1 FROM dbo.ExpedicionGuias WITH (UPDLOCK, HOLDLOCK));

    INSERT INTO dbo.ExpedicionGuias (Numero, Fecha, AltaUsuario)
    VALUES (@Numero, CAST(GETDATE() AS DATE), @pUsuario);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS IdGuia, @Numero AS Numero;
END
GO

-- Agrega una orden a la guia. Error si la orden ya esta en otra guia vigente.
CREATE OR ALTER PROCEDURE [dbo].[prc_ins_ExpedicionGuiaOrden]
    @pIdGuia       INT,
    @pOrden        NVARCHAR(20),
    @pRenglon      INT,
    @pComprobante  NVARCHAR(40) = NULL,
    @pImporte      DECIMAL(18,2) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Otra INT = (SELECT TOP 1 EG.Numero
                         FROM dbo.ExpedicionGuiaOrdenes GOR WITH (UPDLOCK, HOLDLOCK)
                         INNER JOIN dbo.ExpedicionGuias EG ON EG.IdGuia = GOR.IdGuia
                         WHERE GOR.Orden = @pOrden AND EG.Anulada = 0 AND EG.IdGuia <> @pIdGuia);
    IF @Otra IS NOT NULL
    BEGIN
        -- Acentos con NCHAR: el script se guarda en ASCII ("El pedido X ya esta en la guia N 000123. Anula esa guia...")
        DECLARE @Mensaje NVARCHAR(200) = CONCAT(N'El pedido ', @pOrden, N' ya est', NCHAR(225), N' en la gu', NCHAR(237), N'a N', NCHAR(176), N' ',
                                                RIGHT(CONCAT('000000', @Otra), 6), N'. Anul', NCHAR(225), N' esa gu', NCHAR(237), N'a para incluirlo en otra.');
        RAISERROR(@Mensaje, 16, 1);
        RETURN;
    END

    INSERT INTO dbo.ExpedicionGuiaOrdenes (IdGuia, Orden, Renglon, Comprobante, Importe)
    VALUES (@pIdGuia, @pOrden, @pRenglon, @pComprobante, @pImporte);
END
GO

-- Guia con sus ordenes (en el orden en que se cargaron). Dos resultados: cabecera y ordenes.
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ExpedicionGuia]
    @pIdGuia INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT IdGuia, Numero, Fecha, ImpresionUsuario, ImpresionFecha, Impresiones, Anulada, AltaUsuario
    FROM dbo.ExpedicionGuias
    WHERE IdGuia = @pIdGuia;

    SELECT Orden, Renglon, Comprobante, Importe
    FROM dbo.ExpedicionGuiaOrdenes
    WHERE IdGuia = @pIdGuia
    ORDER BY Renglon;
END
GO

-- Se imprimio la guia (se confirma despues de imprimir)
CREATE OR ALTER PROCEDURE [dbo].[prc_upd_ExpedicionGuiaImpresion]
    @pIdGuia   INT,
    @pUsuario  NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.ExpedicionGuias
    SET ImpresionUsuario = @pUsuario,
        ImpresionFecha   = GETDATE(),
        Impresiones      = Impresiones + 1
    WHERE IdGuia = @pIdGuia AND Anulada = 0;
END
GO

-- Anula la guia: sus ordenes quedan libres para otra guia. El numero no se reutiliza.
CREATE OR ALTER PROCEDURE [dbo].[prc_upd_ExpedicionGuiaAnular]
    @pIdGuia   INT,
    @pUsuario  NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.ExpedicionGuias
    SET Anulada          = 1,
        AnulacionUsuario = @pUsuario,
        AnulacionFecha   = GETDATE()
    WHERE IdGuia = @pIdGuia AND Anulada = 0;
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
