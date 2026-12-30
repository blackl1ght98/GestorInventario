<#
.SYNOPSIS
    Refresco EXPLICITO y destructivo de la BD GestorInventario del contenedor
    SQL-Server-Local desde un .bak del host.
.DESCRIPTION
    Sustituye el contenido actual de la BD del contenedor por el del .bak
    indicado. Los reinicios normales del contenedor ya NO tocan la BD (el
    entrypoint del compose solo restaura en el primer arranque, cuando la BD
    no existe en el volumen). Este script es la via deliberada para cuando
    cambia el .bak y quieres que el contenedor lo refleje.

    Pasos: copia el .bak al contenedor (docker cp) -> SET SINGLE_USER (expulsa
    conexiones) -> RESTORE ... WITH REPLACE -> SET MULTI_USER -> re-ejecuta la
    creacion idempotente de sqluser -> verifica estado.
.PARAMETER BakFile
    Ruta del .bak en el host. Por defecto: el .bak mas reciente
    (GestorInventario-*.bak) junto a este script.
.PARAMETER Force
    Omite la confirmacion interactiva (para automatizacion).
.EXAMPLE
    .\refrescar-bd.ps1
    .\refrescar-bd.ps1 -BakFile .\GestorInventario-2027-01-15.bak
    .\refrescar-bd.ps1 -Force
.NOTES
    Los nombres logicos de archivo del MOVE (GestorInventario /
    GestorInventario_log) deben coincidir con los del .bak; si un backup
    futuro usa nombres distintos, ajustar el SQL de este script.
#>
param(
    [string]$BakFile,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

$container = 'SQL-Server-Local'
$dbName    = 'GestorInventario'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$envFile   = Join-Path $scriptDir '.env'

# --- Credenciales y usuario de app desde el .env (nada hardcodeado) ---
if (-not (Test-Path $envFile)) {
    Write-Error "No encuentro el .env en $envFile (necesario para DB_SA_USERNAME / DB_SA_PASSWORD / DB_SQLUSER)."
}
$envVars = @{}
Get-Content $envFile | ForEach-Object {
    if ($_ -match '^\s*([^#=\s]+)\s*=\s*(.*)\s*$') { $envVars[$Matches[1]] = $Matches[2].Trim() }
}
$saUser = if ($envVars['DB_SA_USERNAME']) { $envVars['DB_SA_USERNAME'] } else { 'sa' }
$saPass = $envVars['DB_SA_PASSWORD']
$appUser = $envVars['DB_SQLUSER']
$appPass = $envVars['DB_SQLUSER_PASSWORD']
if (-not $saPass)  { Write-Error "DB_SA_PASSWORD no esta definido en el .env." }
if (-not $appUser -or -not $appPass) { Write-Error "DB_SQLUSER / DB_SQLUSER_PASSWORD no estan definidos en el .env." }

# --- Localizar el .bak ---
if (-not $BakFile) {
    $candidato = Get-ChildItem -Path $scriptDir -Filter 'GestorInventario-*.bak' -ErrorAction SilentlyContinue |
                 Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $candidato) { Write-Error "No hay ningun GestorInventario-*.bak junto al script. Indica uno con -BakFile." }
    $BakFile = $candidato.FullName
}
if (-not (Test-Path $BakFile)) { Write-Error "No existe el fichero: $BakFile" }
$bakFull = (Resolve-Path $BakFile).Path
$bakName = Split-Path $bakFull -Leaf
$bakMB   = [math]::Round((Get-Item $bakFull).Length / 1MB, 2)

# --- Contenedor corriendo y sqlcmd disponible ---
$running = docker inspect -f '{{.State.Running}}' $container 2>$null
if ($running -ne 'true') {
    Write-Error "El contenedor '$container' no esta corriendo. Levantalo con: docker compose up -d sql-server"
}
$sqlcmdOk = docker exec $container /bin/bash -c "test -x /opt/mssql-tools18/bin/sqlcmd && echo OK"
if ($sqlcmdOk -ne 'OK') {
    Write-Error "sqlcmd no esta disponible aun en el contenedor (el entrypoint instala mssql-tools en los primeros minutos). Espera y reintenta."
}

Write-Warning "REFRESCO DESTRUCTIVO: la BD '$dbName' del contenedor '$container' sera REEMPLAZADA por:"
Write-Warning "  $bakFull ($bakMB MB)"
if (-not $Force) {
    $conf = Read-Host "Escribe REFRESCAR para continuar (cualquier otra cosa cancela)"
    if ($conf -ne 'REFRESCAR') { Write-Host "Cancelado por el usuario."; exit 0 }
}

# --- 1) Copiar el .bak al contenedor (independiente del mount del compose) ---
Write-Host "[1/4] Copiando $bakName al contenedor (como _refrescar-bd.bak: evita colision con el mount del compose)..."
$cpOut = docker cp $bakFull "${container}:/var/opt/mssql/data/_refrescar-bd.bak" 2>&1
if ($LASTEXITCODE -ne 0) { Write-Error "Fallo el docker cp del .bak: $cpOut" }

# --- 2) SINGLE_USER + RESTORE + MULTI_USER + sqluser (todo idempotente) ---
$sql = @"
SET NOCOUNT ON;
ALTER DATABASE [$dbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE [$dbName]
FROM DISK = '/var/opt/mssql/data/_refrescar-bd.bak'
WITH
MOVE '$dbName' TO '/var/opt/mssql/data/$dbName.mdf',
MOVE '${dbName}_log' TO '/var/opt/mssql/data/${dbName}_log.ldf',
FILE = 1, REPLACE, RECOVERY;
ALTER DATABASE [$dbName] SET MULTI_USER;
USE [$dbName];
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = '$appUser')
    CREATE LOGIN [$appUser] WITH PASSWORD = '$appPass';
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = '$appUser' AND type = 'S')
    ALTER USER [$appUser] WITH LOGIN = [$appUser];
ELSE
    CREATE USER [$appUser] FOR LOGIN [$appUser];
ALTER ROLE db_datareader ADD MEMBER [$appUser];
ALTER ROLE db_datawriter ADD MEMBER [$appUser];
ALTER LOGIN [$appUser] WITH DEFAULT_DATABASE = [$dbName];
GRANT EXECUTE TO [$appUser];
"@

Write-Host "[2/4] Restaurando (SINGLE_USER -> RESTORE REPLACE -> MULTI_USER -> sqluser)..."
# Via fichero -i para evitar problemas de comillas/escapado en la linea de comandos
$tempSql = Join-Path $env:TEMP "refrescar-bd-$([guid]::NewGuid()).sql"
[System.IO.File]::WriteAllText($tempSql, $sql)
docker cp $tempSql "${container}:/var/opt/mssql/data/_refrescar.sql" | Out-Null
docker exec $container /opt/mssql-tools18/bin/sqlcmd -S localhost -U $saUser -P $saPass -C -i /var/opt/mssql/data/_refrescar.sql
$restoreExit = $LASTEXITCODE
docker exec $container rm -f /var/opt/mssql/data/_refrescar.sql /var/opt/mssql/data/_refrescar-bd.bak | Out-Null
Remove-Item $tempSql -Force -ErrorAction SilentlyContinue
if ($restoreExit -ne 0) {
    Write-Error "El RESTORE fallo (codigo $restoreExit). La BD puede haber quedado en estado intermedio: revisa los logs del contenedor (docker logs $container)."
}

# --- 3) Verificacion ---
Write-Host "[3/4] Verificando estado..."
docker exec $container /opt/mssql-tools18/bin/sqlcmd -S localhost -U $saUser -P $saPass -C -Q "SET NOCOUNT ON; SELECT name, state_desc FROM sys.databases WHERE name = '$dbName'; USE [$dbName]; SELECT COUNT(*) AS Tablas FROM sys.tables; SELECT COUNT(*) AS IntentosRegistrados FROM dbo.RegistroIntentoAcceso;"

# --- 4) Aviso final ---
Write-Host "[4/4] Refresco completado."
Write-Host "      La BD quedo en el estado del .bak '$bakName'; los datos previos se perdieron (era lo esperado)."
Write-Host "      La app puede tardar unos segundos en recolocar su pool de conexiones."
