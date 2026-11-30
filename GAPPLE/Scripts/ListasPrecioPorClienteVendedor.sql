-- Listas de precios cargadas desde Excel y notas de pedido
--  * Cada cliente tiene UNA lista de precios, la de Tango (Clientes.IdListaDePrecio).
--  * ListasPrecioImportadas: cada lista (ej. "Lista 174") con el Excel original que se subio, vinculada a una lista de precios
--    de Tango (CodListaTango = ListasDePrecios.CodLista = Clientes.IdListaDePrecio). Una lista de Tango, una lista importada.
--    La lista de precios de un cliente es la importada vinculada a su lista de Tango: no se asigna a mano.
--  * ListasPrecioImportadasDetalle: los precios por SKU leidos del Excel. Al subir una nueva version se reemplazan.
--  * NotasPedido: notas de pedido en PDF (ej. "Inecto + Reef Lista 174"). Son las mismas para todos los clientes: los
--    administradores las cargan y los vendedores las descargan sin restriccion.
--  * Un vendedor ve en "Mis listas" solo los clientes que tiene asignados en VendedoresPorCliente (los administradores, todos),
--    con la lista de precios de cada uno.
-- Aplicar ANTES de desplegar la version de la app que usa /clientes/listas-precio y /listas-precio/mis-listas.
-- Se puede volver a correr: si ya se habia aplicado una version anterior, la actualiza (borra las asignaciones por vendedor y
-- las notas asignadas por cliente de versiones anteriores, que ya no se usan).

-- El indice filtrado de CodListaTango lo exige, y los SPs que escriben en esa tabla guardan estas opciones al crearse
-- (sqlcmd por defecto corre con QUOTED_IDENTIFIER OFF)
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID('dbo.ListasPrecioImportadas', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ListasPrecioImportadas
    (
        IdListaPrecio    INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_ListasPrecioImportadas PRIMARY KEY,
        Nombre           NVARCHAR(150)  NOT NULL CONSTRAINT UQ_ListasPrecioImportadas_Nombre UNIQUE,
        VigenciaDesde    DATE           NULL,
        NombreArchivo    NVARCHAR(260)  NULL,
        Archivo          VARBINARY(MAX) NULL,
        CodListaTango    INT            NULL,
        AltaUsuario      NVARCHAR(50)   NULL,
        AltaRegistro     DATETIME       NOT NULL CONSTRAINT DF_ListasPrecioImportadas_AltaRegistro DEFAULT GETDATE(),
        EdicionUsuario   NVARCHAR(50)   NULL,
        EdicionRegistro  DATETIME       NULL
    );
END
GO

-- Una version anterior de este script no vinculaba las listas con Tango
IF COL_LENGTH('dbo.ListasPrecioImportadas', 'CodListaTango') IS NULL
    ALTER TABLE dbo.ListasPrecioImportadas ADD CodListaTango INT NULL;
GO

-- Cada lista de Tango se vincula a una sola lista importada
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_ListasPrecioImportadas_CodListaTango'
                                          AND object_id = OBJECT_ID('dbo.ListasPrecioImportadas'))
    CREATE UNIQUE INDEX UQ_ListasPrecioImportadas_CodListaTango ON dbo.ListasPrecioImportadas (CodListaTango)
        WHERE CodListaTango IS NOT NULL;
GO

IF OBJECT_ID('dbo.ListasPrecioImportadasDetalle', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ListasPrecioImportadasDetalle
    (
        IdListaPrecio          INT            NOT NULL,
        Orden                  INT            NOT NULL,
        Familia                NVARCHAR(150)  NULL,
        SKU                    NVARCHAR(50)   NOT NULL,
        Descripcion            NVARCHAR(250)  NULL,
        Tono                   NVARCHAR(50)   NULL,
        EAN                    NVARCHAR(50)   NULL,
        Contenido              NVARCHAR(100)  NULL,
        UnidadesPorCaja        INT            NULL,
        CostoNetoSinIva        DECIMAL(18, 2) NULL,
        CostoNetoConIva        DECIMAL(18, 2) NULL,
        PrecioSugeridoPublico  DECIMAL(18, 2) NULL,
        CONSTRAINT PK_ListasPrecioImportadasDetalle PRIMARY KEY (IdListaPrecio, Orden),
        CONSTRAINT FK_ListasPrecioImportadasDetalle_Lista FOREIGN KEY (IdListaPrecio)
            REFERENCES dbo.ListasPrecioImportadas (IdListaPrecio) ON DELETE CASCADE
    );
END
GO

-- Una version anterior de este script llamaba "Rubro" a la familia del articulo
IF COL_LENGTH('dbo.ListasPrecioImportadasDetalle', 'Rubro') IS NOT NULL
    EXEC sp_rename 'dbo.ListasPrecioImportadasDetalle.Rubro', 'Familia', 'COLUMN';
GO

-- Un tipo no se puede modificar: si quedo con la columna vieja (Rubro) se borra junto con el SP que lo usa,
-- y los dos se vuelven a crear mas abajo
IF EXISTS (SELECT 1
           FROM sys.table_types T
           INNER JOIN sys.columns C ON C.object_id = T.type_table_object_id
           WHERE T.schema_id = SCHEMA_ID('dbo') AND T.name = 'tt_ListaPrecioImportadaDetalle' AND C.name = 'Rubro')
BEGIN
    IF OBJECT_ID('dbo.prc_ins_ListaPrecioImportada', 'P') IS NOT NULL
        DROP PROCEDURE dbo.prc_ins_ListaPrecioImportada;
    DROP TYPE dbo.tt_ListaPrecioImportadaDetalle;
END
GO

-- Si hace falta cambiar este tipo, primero hay que borrar prc_ins_ListaPrecioImportada (lo usa)
IF TYPE_ID('dbo.tt_ListaPrecioImportadaDetalle') IS NULL
    CREATE TYPE dbo.tt_ListaPrecioImportadaDetalle AS TABLE
    (
        Orden                  INT            NOT NULL,
        Familia                NVARCHAR(150)  NULL,
        SKU                    NVARCHAR(50)   NOT NULL,
        Descripcion            NVARCHAR(250)  NULL,
        Tono                   NVARCHAR(50)   NULL,
        EAN                    NVARCHAR(50)   NULL,
        Contenido              NVARCHAR(100)  NULL,
        UnidadesPorCaja        INT            NULL,
        CostoNetoSinIva        DECIMAL(18, 2) NULL,
        CostoNetoConIva        DECIMAL(18, 2) NULL,
        PrecioSugeridoPublico  DECIMAL(18, 2) NULL
    );
GO

/* ------------------- Limpieza de versiones anteriores (asignaciones que ya no se usan) ------------------- */
-- Antes las listas se asignaban por cliente y vendedor (con excepciones) y las notas de pedido cliente por cliente.
-- Ahora la lista de un cliente sale de su lista de Tango y las notas de pedido son las mismas para todos: se borran.
DROP PROCEDURE IF EXISTS dbo.prc_get_ListasPrecioPorClienteVendedor;
DROP PROCEDURE IF EXISTS dbo.prc_get_ListasPrecioConfigCliente;
DROP PROCEDURE IF EXISTS dbo.prc_del_ListasPrecioPorClienteVendedor;
DROP PROCEDURE IF EXISTS dbo.prc_ins_ListasPrecioPorClienteVendedor;
DROP PROCEDURE IF EXISTS dbo.prc_get_NotasPedidoPorCliente;
DROP PROCEDURE IF EXISTS dbo.prc_del_NotasPedidoPorCliente;
DROP PROCEDURE IF EXISTS dbo.prc_ins_NotaPedidoPorCliente;
GO

IF OBJECT_ID('dbo.ListasPrecioPorClienteVendedor', 'U') IS NOT NULL
    DROP TABLE dbo.ListasPrecioPorClienteVendedor;
GO

IF OBJECT_ID('dbo.NotasPedidoPorCliente', 'U') IS NOT NULL
    DROP TABLE dbo.NotasPedidoPorCliente;
GO

/* ---------------------------------- Listas ---------------------------------- */

-- CantidadClientes: clientes con la lista de Tango vinculada
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ListasPrecioImportadas]
    @pIdListaPrecio INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT L.IdListaPrecio, L.Nombre, L.VigenciaDesde, L.NombreArchivo, L.CodListaTango,
           T.Descripcion AS DescripcionListaTango,
           (SELECT COUNT(1) FROM dbo.ListasPrecioImportadasDetalle D WHERE D.IdListaPrecio = L.IdListaPrecio) AS CantidadArticulos,
           (SELECT COUNT(1) FROM dbo.Clientes C WHERE C.IdListaDePrecio = L.CodListaTango) AS CantidadClientes,
           ISNULL(L.EdicionUsuario, L.AltaUsuario) AS UsuarioActualizacion,
           ISNULL(L.EdicionRegistro, L.AltaRegistro) AS FechaActualizacion
    FROM dbo.ListasPrecioImportadas L
    LEFT JOIN dbo.ListasDePrecios T ON T.CodLista = CAST(L.CodListaTango AS NVARCHAR(100))
    WHERE @pIdListaPrecio IS NULL OR L.IdListaPrecio = @pIdListaPrecio
    ORDER BY L.Nombre;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_get_ListasPrecioImportadasDetalle]
    @pIdListaPrecio INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Orden, Familia, SKU, Descripcion, Tono, EAN, Contenido, UnidadesPorCaja,
           CostoNetoSinIva, CostoNetoConIva, PrecioSugeridoPublico
    FROM dbo.ListasPrecioImportadasDetalle
    WHERE IdListaPrecio = @pIdListaPrecio
    ORDER BY Orden;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_get_ListaPrecioImportadaArchivo]
    @pIdListaPrecio INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Nombre, NombreArchivo, Archivo
    FROM dbo.ListasPrecioImportadas
    WHERE IdListaPrecio = @pIdListaPrecio;
END
GO

-- Valida que la lista de Tango exista y que no este vinculada a otra lista importada. Los errores salen con RAISERROR (50000)
-- y el SP devuelve 1: el que lo llama tiene que cortar (un RAISERROR en un SP anidado no corta al que lo llamo).
CREATE OR ALTER PROCEDURE [dbo].[prc_val_ListaPrecioImportadaTango]
    @pIdListaPrecio  INT = NULL,
    @pCodListaTango  INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @pCodListaTango IS NULL
        RETURN 0;

    IF NOT EXISTS (SELECT 1 FROM dbo.ListasDePrecios WHERE CodLista = CAST(@pCodListaTango AS NVARCHAR(100)))
    BEGIN
        RAISERROR(N'No existe la lista de precios %d en Tango', 16, 1, @pCodListaTango);
        RETURN 1;
    END

    DECLARE @otra NVARCHAR(150) = (SELECT TOP 1 Nombre FROM dbo.ListasPrecioImportadas
                                   WHERE CodListaTango = @pCodListaTango
                                     AND (@pIdListaPrecio IS NULL OR IdListaPrecio <> @pIdListaPrecio));
    IF @otra IS NOT NULL
    BEGIN
        RAISERROR(N'La lista %d de Tango ya esta vinculada a "%s"', 16, 1, @pCodListaTango, @otra);
        RETURN 1;
    END

    RETURN 0;
END
GO

-- Alta (@pIdListaPrecio NULL) o reemplazo completo de una lista: cabecera, archivo, vinculo con Tango y todos sus precios.
CREATE OR ALTER PROCEDURE [dbo].[prc_ins_ListaPrecioImportada]
    @pIdListaPrecio  INT = NULL,
    @pNombre         NVARCHAR(150),
    @pVigenciaDesde  DATE = NULL,
    @pNombreArchivo  NVARCHAR(260) = NULL,
    @pArchivo        VARBINARY(MAX) = NULL,
    @pCodListaTango  INT = NULL,
    @pUsuario        NVARCHAR(50) = NULL,
    @pDetalle        dbo.tt_ListaPrecioImportadaDetalle READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF EXISTS (SELECT 1 FROM dbo.ListasPrecioImportadas
               WHERE Nombre = @pNombre AND (@pIdListaPrecio IS NULL OR IdListaPrecio <> @pIdListaPrecio))
    BEGIN
        RAISERROR(N'Ya existe otra lista de precios llamada "%s"', 16, 1, @pNombre);
        RETURN;
    END

    IF @pIdListaPrecio IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.ListasPrecioImportadas WHERE IdListaPrecio = @pIdListaPrecio)
    BEGIN
        RAISERROR(N'La lista de precios que se quiere actualizar ya no existe', 16, 1);
        RETURN;
    END

    DECLARE @invalida INT;
    EXEC @invalida = dbo.prc_val_ListaPrecioImportadaTango @pIdListaPrecio, @pCodListaTango;
    IF @invalida <> 0
        RETURN;

    BEGIN TRAN;

    IF @pIdListaPrecio IS NULL
    BEGIN
        INSERT INTO dbo.ListasPrecioImportadas (Nombre, VigenciaDesde, NombreArchivo, Archivo, CodListaTango, AltaUsuario)
        VALUES (@pNombre, @pVigenciaDesde, @pNombreArchivo, @pArchivo, @pCodListaTango, @pUsuario);

        SET @pIdListaPrecio = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.ListasPrecioImportadas
        SET Nombre = @pNombre,
            VigenciaDesde = @pVigenciaDesde,
            NombreArchivo = @pNombreArchivo,
            Archivo = @pArchivo,
            CodListaTango = @pCodListaTango,
            EdicionUsuario = @pUsuario,
            EdicionRegistro = GETDATE()
        WHERE IdListaPrecio = @pIdListaPrecio;

        DELETE FROM dbo.ListasPrecioImportadasDetalle WHERE IdListaPrecio = @pIdListaPrecio;
    END

    INSERT INTO dbo.ListasPrecioImportadasDetalle
        (IdListaPrecio, Orden, Familia, SKU, Descripcion, Tono, EAN, Contenido, UnidadesPorCaja,
         CostoNetoSinIva, CostoNetoConIva, PrecioSugeridoPublico)
    SELECT @pIdListaPrecio, Orden, Familia, SKU, Descripcion, Tono, EAN, Contenido, UnidadesPorCaja,
           CostoNetoSinIva, CostoNetoConIva, PrecioSugeridoPublico
    FROM @pDetalle;

    COMMIT;

    SELECT @pIdListaPrecio AS IdListaPrecio;
END
GO

-- Cambia solo el vinculo con Tango (sin subir de nuevo el Excel). NULL lo quita.
CREATE OR ALTER PROCEDURE [dbo].[prc_upd_ListaPrecioImportadaTango]
    @pIdListaPrecio  INT,
    @pCodListaTango  INT = NULL,
    @pUsuario        NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.ListasPrecioImportadas WHERE IdListaPrecio = @pIdListaPrecio)
    BEGIN
        RAISERROR(N'La lista de precios que se quiere actualizar ya no existe', 16, 1);
        RETURN;
    END

    DECLARE @invalida INT;
    EXEC @invalida = dbo.prc_val_ListaPrecioImportadaTango @pIdListaPrecio, @pCodListaTango;
    IF @invalida <> 0
        RETURN;

    UPDATE dbo.ListasPrecioImportadas
    SET CodListaTango = @pCodListaTango,
        EdicionUsuario = @pUsuario,
        EdicionRegistro = GETDATE()
    WHERE IdListaPrecio = @pIdListaPrecio;
END
GO

-- Borra la lista con sus precios.
CREATE OR ALTER PROCEDURE [dbo].[prc_del_ListaPrecioImportada]
    @pIdListaPrecio INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM dbo.ListasPrecioImportadas WHERE IdListaPrecio = @pIdListaPrecio;
END
GO

/* ------------------------------------ Notas de pedido ------------------------------------ */
-- PDF que los vendedores mandan a sus clientes para que completen el pedido (ej. "Inecto + Reef Lista 174").
-- Son las mismas para todos los clientes: no se vinculan a listas ni a clientes.

IF OBJECT_ID('dbo.NotasPedido', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotasPedido
    (
        IdNotaPedido     INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_NotasPedido PRIMARY KEY,
        Nombre           NVARCHAR(150)  NOT NULL CONSTRAINT UQ_NotasPedido_Nombre UNIQUE,
        NombreArchivo    NVARCHAR(260)  NOT NULL,
        Archivo          VARBINARY(MAX) NOT NULL,
        AltaUsuario      NVARCHAR(50)   NULL,
        AltaRegistro     DATETIME       NOT NULL CONSTRAINT DF_NotasPedido_AltaRegistro DEFAULT GETDATE(),
        EdicionUsuario   NVARCHAR(50)   NULL,
        EdicionRegistro  DATETIME       NULL
    );
END
GO

-- Una version anterior de este script vinculaba las notas con las listas: se quita el vinculo
DROP PROCEDURE IF EXISTS dbo.prc_val_NotaPedidoLista;
DROP PROCEDURE IF EXISTS dbo.prc_upd_NotaPedidoLista;
GO

IF OBJECT_ID('dbo.FK_NotasPedido_Lista', 'F') IS NOT NULL
    ALTER TABLE dbo.NotasPedido DROP CONSTRAINT FK_NotasPedido_Lista;
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_NotasPedido_IdListaPrecio' AND object_id = OBJECT_ID('dbo.NotasPedido'))
    DROP INDEX UQ_NotasPedido_IdListaPrecio ON dbo.NotasPedido;
IF COL_LENGTH('dbo.NotasPedido', 'IdListaPrecio') IS NOT NULL
    ALTER TABLE dbo.NotasPedido DROP COLUMN IdListaPrecio;
GO

-- Sin el archivo (se baja aparte con prc_get_NotaPedidoArchivo)
CREATE OR ALTER PROCEDURE [dbo].[prc_get_NotasPedido]
AS
BEGIN
    SET NOCOUNT ON;

    SELECT IdNotaPedido, Nombre, NombreArchivo, DATALENGTH(Archivo) AS TamanoBytes,
           ISNULL(EdicionUsuario, AltaUsuario) AS UsuarioActualizacion,
           ISNULL(EdicionRegistro, AltaRegistro) AS FechaActualizacion
    FROM dbo.NotasPedido
    ORDER BY Nombre;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_get_NotaPedidoArchivo]
    @pIdNotaPedido INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Nombre, NombreArchivo, Archivo
    FROM dbo.NotasPedido
    WHERE IdNotaPedido = @pIdNotaPedido;
END
GO

-- Alta (@pIdNotaPedido NULL) o reemplazo del PDF y el nombre de una nota existente. Devuelve el id.
CREATE OR ALTER PROCEDURE [dbo].[prc_ins_NotaPedido]
    @pIdNotaPedido   INT = NULL,
    @pNombre         NVARCHAR(150),
    @pNombreArchivo  NVARCHAR(260),
    @pArchivo        VARBINARY(MAX),
    @pUsuario        NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM dbo.NotasPedido
               WHERE Nombre = @pNombre AND (@pIdNotaPedido IS NULL OR IdNotaPedido <> @pIdNotaPedido))
    BEGIN
        RAISERROR(N'Ya existe otra nota de pedido llamada "%s"', 16, 1, @pNombre);
        RETURN;
    END

    IF @pIdNotaPedido IS NULL
    BEGIN
        INSERT INTO dbo.NotasPedido (Nombre, NombreArchivo, Archivo, AltaUsuario)
        VALUES (@pNombre, @pNombreArchivo, @pArchivo, @pUsuario);

        SET @pIdNotaPedido = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.NotasPedido
        SET Nombre = @pNombre,
            NombreArchivo = @pNombreArchivo,
            Archivo = @pArchivo,
            EdicionUsuario = @pUsuario,
            EdicionRegistro = GETDATE()
        WHERE IdNotaPedido = @pIdNotaPedido;

        IF @@ROWCOUNT = 0
        BEGIN
            RAISERROR(N'La nota de pedido que se quiere actualizar ya no existe', 16, 1);
            RETURN;
        END
    END

    SELECT @pIdNotaPedido AS IdNotaPedido;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_del_NotaPedido]
    @pIdNotaPedido INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM dbo.NotasPedido WHERE IdNotaPedido = @pIdNotaPedido;
END
GO

/* ------------------------------------ Cartera de clientes ------------------------------------ */
-- Clientes de la cartera del usuario (VendedoresPorCliente; @pIdUsuario NULL = todos, para administradores) con su lista de
-- Tango y la lista de precios vinculada a esa lista de Tango.
-- Es una consulta liviana (sin los datos de Tango de prc_get_Clientes): la usan "Mis listas" y "Vendedores por cliente".
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ListasPrecioCartera]
    @pIdUsuario INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT C.IdCliente, C.CodigoCliente, C.RazonSocial,
           C.IdListaDePrecio AS CodListaTango, T.Descripcion AS DescripcionListaTango,
           L.IdListaPrecio, L.Nombre AS NombreLista, L.VigenciaDesde
    FROM dbo.Clientes C
    LEFT JOIN dbo.ListasDePrecios T ON T.CodLista = CAST(C.IdListaDePrecio AS NVARCHAR(100))
    LEFT JOIN dbo.ListasPrecioImportadas L ON L.CodListaTango = C.IdListaDePrecio
    WHERE @pIdUsuario IS NULL
       OR EXISTS (SELECT 1 FROM dbo.VendedoresPorCliente V WHERE V.IdCliente = C.IdCliente AND V.IdUsuario = @pIdUsuario)
    ORDER BY C.RazonSocial;
END
GO
