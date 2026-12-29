/*
==============================================================================
  Tabla dbo.RegistroIntentoAcceso — auditoría de intentos de acceso
------------------------------------------------------------------------------
  Registra CADA intento de login (fase password y fase MFA, exitosos y
  fallidos) y sirve de fuente de verdad para el bloqueo por fuerza bruta:

    LOGIN_MAX_FALLOS      = 5    fallos contados para disparar el bloqueo
    LOGIN_VENTANA_MINUTOS = 15   ventana (min) en la que se cuentan fallos
    LOGIN_BLOQUEO_MINUTOS = 15   duración (min) del bloqueo una vez disparado

  El proyecto es DB-first: NO hay migraciones EF. Este script crea la tabla
  exactamente como la mapeará GestorInventarioContext (nombres de tabla y
  columna idénticos a las propiedades de la entidad RegistroIntentoAcceso).

  Idempotente: se puede ejecutar varias veces; si la tabla ya existe no
  toca nada.

  Uso: SSMS / Azure Data Studio / sqlcmd contra la BD GestorInventario.
       Ajusta la sentencia USE si tu base de datos tiene otro nombre.
==============================================================================
*/

USE [GestorInventario];
GO

-- 1) Tabla ------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.tables
               WHERE name = 'RegistroIntentoAcceso' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.RegistroIntentoAcceso
    (
        Id             INT IDENTITY(1,1)  NOT NULL,
        -- Informativo, SIN clave ajena a propósito: la auditoría debe
        -- sobrevivir al borrado físico de un usuario (los borrados
        -- habituales en la app son lógicos: BajaUsuario).
        UsuarioId      INT                NULL,
        -- Email intentado, ya normalizado por el código
        -- (trim + minúsculas) para que el conteo sea determinista.
        EmailIntentado NVARCHAR(500)      NOT NULL,
        -- Siempre en UTC: independiente de la zona horaria del
        -- servidor o del contenedor.
        IntentoUtc     DATETIME2(3)       NOT NULL
            CONSTRAINT DF_RegistroIntentoAcceso_IntentoUtc DEFAULT (SYSUTCDATETIME()),
        Exitoso        BIT                NOT NULL
            CONSTRAINT DF_RegistroIntentoAcceso_Exitoso DEFAULT (0),
        -- 'Password' (credenciales) o 'Mfa' (código de verificación).
        Fase           NVARCHAR(20)       NOT NULL,
        -- Solo cuando Exitoso = 0. Valores usados por el código:
        --   UsuarioNoExiste | CredencialesInvalidas |
        --   CodigoMfaInvalido | IntentosMfaSuperados
        MotivoFallo    NVARCHAR(50)       NULL,
        -- IPv4/IPv6 (máx. 45 caracteres). Nota: bajo Docker Desktop
        -- todas las peticiones llegan con la IP de la gateway; en un
        -- servidor real detrás de proxy inverso haría falta además
        -- configurar ForwardedHeaders.
        IpOrigen       NVARCHAR(45)       NULL,
        UserAgent      NVARCHAR(256)      NULL,
        CONSTRAINT PK_RegistroIntentoAcceso PRIMARY KEY CLUSTERED (Id)
    );

    PRINT 'OK: tabla dbo.RegistroIntentoAcceso creada.';
END
ELSE
BEGIN
    PRINT 'INFO: la tabla dbo.RegistroIntentoAcceso ya existe; no se ha modificado nada.';
END
GO

-- 2) Índice para la consulta de bloqueo (fallos por email en ventana) -------
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = 'IX_RegistroIntentoAcceso_Email_IntentoUtc'
                 AND object_id = OBJECT_ID('dbo.RegistroIntentoAcceso'))
BEGIN
    CREATE INDEX IX_RegistroIntentoAcceso_Email_IntentoUtc
        ON dbo.RegistroIntentoAcceso (EmailIntentado, IntentoUtc);

    PRINT 'OK: índice IX_RegistroIntentoAcceso_Email_IntentoUtc creado.';
END
ELSE
BEGIN
    PRINT 'INFO: el índice ya existe; no se ha modificado nada.';
END
GO

-- 3) Verificación: estructura de la tabla y registros actuales --------------
SELECT c.name AS Columna,
       TYPE_NAME(c.user_type_id) AS TipoDato,
       c.max_length AS MaxBytes,
       c.is_nullable AS EsNullable
FROM sys.columns c
WHERE c.object_id = OBJECT_ID('dbo.RegistroIntentoAcceso')
ORDER BY c.column_id;

SELECT COUNT(*) AS RegistrosActuales
FROM dbo.RegistroIntentoAcceso;
GO
