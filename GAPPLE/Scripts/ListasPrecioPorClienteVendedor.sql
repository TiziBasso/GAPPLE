-- Listas de precios cargadas desde Excel y asignadas por cliente y vendedor
--  * ListasPrecioImportadas: cada lista (ej. "Lista 174") con el Excel original que se subio. Se puede vincular a una lista de
--    precios de Tango (CodListaTango = ListasDePrecios.CodLista = Clientes.IdListaDePrecio).
--  * ListasPrecioImportadasDetalle: los precios por SKU leidos del Excel. Al subir una nueva version se reemplazan.
--  * ListasPrecioPorClienteVendedor: excepciones a mano por cliente y vendedor. Un mismo cliente puede tener
--    listas distintas segun el vendedor, y los vendedores solo ven las de los clientes que tienen asignados en VendedoresPorCliente.
--    Los administradores (perfil 1) cuentan como vendedores de todos los clientes, igual que en /clientes/vendedores.
--
-- Que listas ve un vendedor para un cliente asignado:
--    las automaticas (vinculadas a la lista de Tango del cliente)
--  + las agregadas a mano (Excluida = 0)
--  - las automaticas quitadas a mano (Excluida = 1).
-- Las automaticas no se guardan: si el cliente cambia de lista en Tango, o se le asigna otro vendedor, se ve al instante.
--
-- Aplicar ANTES de desplegar la version de la app que usa /clientes/listas-precio y /listas-precio/mis-listas.
-- Se puede volver a correr: si ya se habia aplicado una version anterior, la actualiza (ej. la columna Rubro pasa a Familia,
-- se agregan CodListaTango y Excluida).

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

-- Un borrador previo de este script creaba esta tabla con CodListaPrecio (listas de Tango). Si quedo creada asi, se recrea.
IF COL_LENGTH('dbo.ListasPrecioPorClienteVendedor', 'CodListaPrecio') IS NOT NULL
    DROP TABLE dbo.ListasPrecioPorClienteVendedor;
GO

IF OBJECT_ID('dbo.ListasPrecioPorClienteVendedor', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ListasPrecioPorClienteVendedor
    (
        IdCliente      INT           NOT NULL,
        IdUsuario      INT           NOT NULL,
        IdListaPrecio  INT           NOT NULL,
        -- 0: lista agregada a mano. 1: lista automatica (por la lista de Tango del cliente) que se le quito a este vendedor.
        Excluida       BIT           NOT NULL CONSTRAINT DF_ListasPrecioPorClienteVendedor_Excluida DEFAULT 0,
        AltaUsuario    NVARCHAR(50)  NULL,
        AltaRegistro   DATETIME      NOT NULL CONSTRAINT DF_ListasPrecioPorClienteVendedor_AltaRegistro DEFAULT GETDATE(),
        CONSTRAINT PK_ListasPrecioPorClienteVendedor PRIMARY KEY (IdCliente, IdUsuario, IdListaPrecio),
        CONSTRAINT FK_ListasPrecioPorClienteVendedor_Lista FOREIGN KEY (IdListaPrecio)
            REFERENCES dbo.ListasPrecioImportadas (IdListaPrecio) ON DELETE CASCADE
    );

    CREATE INDEX IX_ListasPrecioPorClienteVendedor_IdUsuario ON dbo.ListasPrecioPorClienteVendedor (IdUsuario);
    CREATE INDEX IX_ListasPrecioPorClienteVendedor_IdListaPrecio ON dbo.ListasPrecioPorClienteVendedor (IdListaPrecio);
END
GO

-- Una version anterior de este script no tenia asignaciones automaticas, y por lo tanto tampoco exclusiones
IF COL_LENGTH('dbo.ListasPrecioPorClienteVendedor', 'Excluida') IS NULL
    ALTER TABLE dbo.ListasPrecioPorClienteVendedor
        ADD Excluida BIT NOT NULL CONSTRAINT DF_ListasPrecioPorClienteVendedor_Excluida DEFAULT 0;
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

/* ---------------------------------- Listas ---------------------------------- */

-- CantidadClientes: clientes con la lista de Tango vinculada mas los que la tienen agregada a mano
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ListasPrecioImportadas]
    @pIdListaPrecio INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT L.IdListaPrecio, L.Nombre, L.VigenciaDesde, L.NombreArchivo, L.CodListaTango,
           T.Descripcion AS DescripcionListaTango,
           (SELECT COUNT(1) FROM dbo.ListasPrecioImportadasDetalle D WHERE D.IdListaPrecio = L.IdListaPrecio) AS CantidadArticulos,
           (SELECT COUNT(1)
            FROM (SELECT C.IdCliente FROM dbo.Clientes C WHERE C.IdListaDePrecio = L.CodListaTango
                  UNION
                  SELECT A.IdCliente FROM dbo.ListasPrecioPorClienteVendedor A
                  WHERE A.IdListaPrecio = L.IdListaPrecio AND A.Excluida = 0) X) AS CantidadClientes,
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
-- Las asignaciones a clientes/vendedores se mantienen al reemplazar.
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

-- Borra la lista con sus precios y sus asignaciones (ON DELETE CASCADE)
CREATE OR ALTER PROCEDURE [dbo].[prc_del_ListaPrecioImportada]
    @pIdListaPrecio INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM dbo.ListasPrecioImportadas WHERE IdListaPrecio = @pIdListaPrecio;
END
GO

/* ------------------------- Asignacion cliente / vendedor ------------------------- */

-- Listas que ve cada vendedor para cada cliente: automaticas (por la lista de Tango del cliente, para los vendedores asignados
-- al cliente en VendedoresPorCliente) + agregadas a mano - excluidas a mano.
-- VendedorAsignado indica si el usuario sigue asignado al cliente en VendedoresPorCliente. Los administradores no figuran
-- en esa tabla (son vendedores de todos los clientes): eso lo resuelve la aplicacion, y a ellos no se les generan automaticas.
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ListasPrecioPorClienteVendedor]
    @pIdCliente  INT = NULL,
    @pIdUsuario  INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    WITH Automaticas AS
    (
        SELECT V.IdCliente, V.IdUsuario, L.IdListaPrecio
        FROM dbo.VendedoresPorCliente V
        INNER JOIN dbo.Clientes C ON C.IdCliente = V.IdCliente
        INNER JOIN dbo.ListasPrecioImportadas L ON L.CodListaTango = C.IdListaDePrecio
        WHERE (@pIdCliente IS NULL OR V.IdCliente = @pIdCliente)
          AND (@pIdUsuario IS NULL OR V.IdUsuario = @pIdUsuario)
    ),
    Todas AS
    (
        SELECT IdCliente, IdUsuario, IdListaPrecio, CAST(1 AS BIT) AS Automatica
        FROM Automaticas
        UNION ALL
        SELECT A.IdCliente, A.IdUsuario, A.IdListaPrecio, CAST(0 AS BIT)
        FROM dbo.ListasPrecioPorClienteVendedor A
        WHERE A.Excluida = 0
          AND (@pIdCliente IS NULL OR A.IdCliente = @pIdCliente)
          AND (@pIdUsuario IS NULL OR A.IdUsuario = @pIdUsuario)
          AND NOT EXISTS (SELECT 1 FROM Automaticas X
                          WHERE X.IdCliente = A.IdCliente AND X.IdUsuario = A.IdUsuario AND X.IdListaPrecio = A.IdListaPrecio)
    )
    SELECT T.IdCliente, C.CodigoCliente, C.RazonSocial, T.IdUsuario, T.IdListaPrecio, L.Nombre AS NombreLista, L.VigenciaDesde,
           T.Automatica,
           CAST(CASE WHEN EXISTS (SELECT 1
                                  FROM dbo.VendedoresPorCliente V
                                  WHERE V.IdCliente = T.IdCliente AND V.IdUsuario = T.IdUsuario)
                     THEN 1 ELSE 0 END AS BIT) AS VendedorAsignado
    FROM Todas T
    INNER JOIN dbo.ListasPrecioImportadas L ON L.IdListaPrecio = T.IdListaPrecio
    INNER JOIN dbo.Clientes C ON C.IdCliente = T.IdCliente
    WHERE NOT EXISTS (SELECT 1 FROM dbo.ListasPrecioPorClienteVendedor E
                      WHERE E.Excluida = 1 AND E.IdCliente = T.IdCliente AND E.IdUsuario = T.IdUsuario
                        AND E.IdListaPrecio = T.IdListaPrecio)
    ORDER BY C.RazonSocial, T.IdUsuario, L.Nombre;
END
GO

-- Configuracion de un cliente para la pantalla de carga: las excepciones guardadas a mano (agregadas y excluidas), de todos
-- los usuarios, y las listas automaticas que le corresponden por su lista de Tango.
CREATE OR ALTER PROCEDURE [dbo].[prc_get_ListasPrecioConfigCliente]
    @pIdCliente INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT A.IdUsuario, A.IdListaPrecio, A.Excluida
    FROM dbo.ListasPrecioPorClienteVendedor A
    WHERE A.IdCliente = @pIdCliente;

    SELECT L.IdListaPrecio
    FROM dbo.Clientes C
    INNER JOIN dbo.ListasPrecioImportadas L ON L.CodListaTango = C.IdListaDePrecio
    WHERE C.IdCliente = @pIdCliente;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_del_ListasPrecioPorClienteVendedor]
    @pIdCliente INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM dbo.ListasPrecioPorClienteVendedor WHERE IdCliente = @pIdCliente;
END
GO

CREATE OR ALTER PROCEDURE [dbo].[prc_ins_ListasPrecioPorClienteVendedor]
    @pIdCliente      INT,
    @pIdUsuario      INT,
    @pIdListaPrecio  INT,
    @pExcluida       BIT = 0,
    @pAltaUsuario    NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.ListasPrecioPorClienteVendedor
                   WHERE IdCliente = @pIdCliente AND IdUsuario = @pIdUsuario AND IdListaPrecio = @pIdListaPrecio)
        INSERT INTO dbo.ListasPrecioPorClienteVendedor (IdCliente, IdUsuario, IdListaPrecio, Excluida, AltaUsuario)
        VALUES (@pIdCliente, @pIdUsuario, @pIdListaPrecio, @pExcluida, @pAltaUsuario);
END
GO
