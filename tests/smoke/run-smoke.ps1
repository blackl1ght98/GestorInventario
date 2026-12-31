<#
.SYNOPSIS
    Suite de smoke tests HTTP contra la app en ejecucion (por defecto el
    contenedor local https://localhost:8081).
.DESCRIPTION
    Convierte en reproducible las pruebas HTTP manuales de las rondas de
    seguridad (29-30 dic 2026): headers de seguridad, guard antiforgery
    dirigido, logout con token, huecos de CSRF, CORS y redirect de admin.

    Uso:
      .\tests\smoke\run-smoke.ps1                        # contra https://localhost:8081
      .\tests\smoke\run-smoke.ps1 -BaseUrl https://localhost:7056
      .\tests\smoke\run-smoke.ps1 -AllowedOrigin https://localhost:7056
      .\tests\smoke\run-smoke.ps1 -IncludeRateLimit      # ver nota del test 8

    Criterio de salida: 0 = todos PASS, 1 = cualquier FAIL.
.NOTES
    Requiere curl.exe (incluido en Windows 10+). El cert del contenedor es
    autofirmado: las peticiones usan -k (skip verification).
#>
param(
    [string]$BaseUrl = 'https://localhost:8081',
    [string]$AllowedOrigin = 'https://localhost:8081',
    [switch]$IncludeRateLimit
)

$ErrorActionPreference = 'Stop'
$script:pass = 0
$script:fail = 0
$dir = Join-Path $env:TEMP ('smoke-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Path $dir -Force | Out-Null

function Test-Case {
    param([string]$Name, [scriptblock]$Test)
    try {
        $result = & $Test
        if ($result) {
            $script:pass++
            Write-Host "PASS  $Name" -ForegroundColor Green
        }
        else {
            $script:fail++
            Write-Host "FAIL  $Name" -ForegroundColor Red
        }
    }
    catch {
        $script:fail++
        Write-Host "FAIL  $Name (excepcion: $($_.Exception.Message))" -ForegroundColor Red
    }
}

Write-Host "=== SMOKE TESTS contra $BaseUrl ===" -ForegroundColor Cyan

# 0. Precheck de conectividad: sin app viva los tests fallarian de forma
# engañosa (p.ej. 6a daba PASS con la cabecera trivialmente ausente).
# Fail-fast con mensaje claro. Exit 2 = infraestructura, no tests.
$precheck = curl.exe -k -s -o NUL --max-time 10 -w '%{http_code}' "$BaseUrl/"
if ([string]::IsNullOrWhiteSpace($precheck) -or $precheck -eq '000') {
    Write-Host "ABORTADO: la app no responde en $BaseUrl (codigo '$precheck')." -ForegroundColor Red
    Write-Host "Levanta la stack primero: docker compose up -d --build" -ForegroundColor Yellow
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
    exit 2
}
Write-Host "Precheck OK: la app responde ($precheck)" -ForegroundColor Green

# 1. App viva + los 5 headers de seguridad
Test-Case "1. GET / responde 200 con los 5 headers de seguridad" {
    $headers = (curl.exe -k -s -D - -o NUL --max-time 15 "$BaseUrl/" 2>$null) -join "`n"
    ($headers -match 'HTTP/1\.1 200') -and
    ($headers -match 'X-Content-Type-Options:\s*nosniff') -and
    ($headers -match 'X-Frame-Options:\s*DENY') -and
    ($headers -match 'Referrer-Policy:\s*strict-origin-when-cross-origin') -and
    ($headers -match 'Permissions-Policy:') -and
    ($headers -match 'Content-Security-Policy-Report-Only:')
}

# 2. Cookie antiforgery: nombre fijo + HttpOnly explicito
Test-Case "2. Cookie antiforgery con nombre fijo y HttpOnly" {
    $headers = (curl.exe -k -s -D - -o NUL --max-time 15 "$BaseUrl/Auth/Logout" 2>$null) -join "`n"
    $setCookie = ($headers -split "`n" | Where-Object { $_ -match 'Set-Cookie.*Antiforgery' }) -join ' '
    ($setCookie -match '\.AspNetCore\.Antiforgery\.GestorInventario=') -and ($setCookie -match 'httponly')
}

# 3. POST sin token a endpoint con [ValidateAntiForgeryToken] -> 400
Test-Case "3. POST /Auth/LogoutConfirm sin token responde 400" {
    $code = curl.exe -k -s -o NUL --max-time 15 -w '%{http_code}' -X POST "$BaseUrl/Auth/LogoutConfirm"
    $code -eq '400'
}

# 4. POST sin token a hueco (sin atributo) -> 400 + pagina explicativa del guard
Test-Case "4. POST /Role/CambiarRol sin token responde 400 con pagina explicativa" {
    $bodyFile = Join-Path $dir 'gap400.html'
    $code = curl.exe -k -s -o $bodyFile --max-time 15 -w '%{http_code}' -X POST -d 'x=1' "$BaseUrl/Role/CambiarRol"
    $txt = if (Test-Path $bodyFile) { Get-Content $bodyFile -Raw } else { '' }
    ($code -eq '400') -and ($txt -match 'expirada')
}

# 5. Logout flujo completo con token (anonimo): GET pagina + POST confirm -> 302
Test-Case "5. Logout con token valido: GET pagina + POST confirm = 302" {
    $jar = Join-Path $dir 'jar.txt'
    $page = Join-Path $dir 'logout.html'
    curl.exe -k -s -c $jar --max-time 15 "$BaseUrl/Auth/Logout" -o $page | Out-Null
    $html = Get-Content $page -Raw
    $m = [regex]::Match($html, '__RequestVerificationToken[^>]*?value="([^"]+)"')
    if (-not $m.Success) { return $false }
    $token = [System.Uri]::EscapeDataString($m.Groups[1].Value)
    $out = curl.exe -k -s -b $jar --max-time 15 -o NUL -w '%{http_code}' -X POST -d "__RequestVerificationToken=$token" "$BaseUrl/Auth/LogoutConfirm"
    $out -match '^302'
}

# 6. CORS: origenes explicitos
Test-Case "6a. Preflight desde origen ajeno NO recibe Access-Control-Allow-Origin" {
    $headers = (curl.exe -k -s -D - -o NUL --max-time 15 -X OPTIONS -H 'Origin: https://evil.example' -H 'Access-Control-Request-Method: POST' "$BaseUrl/Auth/Login" 2>$null) -join "`n"
    # Exige respuesta HTTP real: sin esto, una app CAIDA daba PASS erroneo
    # (la cabecera esta trivialmente ausente cuando no hay respuesta).
    ($headers -match 'HTTP/1\.1') -and -not ($headers -match 'Access-Control-Allow-Origin:\s*https://evil\.example')
}
Test-Case "6b. Preflight desde origen permitido SI recibe Access-Control-Allow-Origin" {
    $headers = (curl.exe -k -s -D - -o NUL --max-time 15 -X OPTIONS -H "Origin: $AllowedOrigin" -H 'Access-Control-Request-Method: POST' "$BaseUrl/Auth/Login" 2>$null) -join "`n"
    $escaped = [regex]::Escape($AllowedOrigin)
    $headers -match "Access-Control-Allow-Origin:\s*$escaped"
}

# 7. Admin anonimo -> 302 a /Auth/Login
Test-Case "7. GET /Role/ObtenerRoles anonimo responde 302 a /Auth/Login" {
    $out = curl.exe -k -s -o NUL --max-time 15 -w '%{http_code} %{redirect_url}' "$BaseUrl/Role/ObtenerRoles"
    ($out -match '^302') -and ($out -match '/Auth/Login')
}

# 8. Rate limit (OPT-IN: es disruptivo)
if ($IncludeRateLimit) {
    Test-Case "8. Rate limit /Auth: 35 peticiones rapidas generan al menos un 429" {
        $codigos = 1..35 | ForEach-Object { curl.exe -k -s -o NUL --max-time 10 -w '%{http_code}' "$BaseUrl/Auth/Login" }
        @($codigos | Where-Object { $_ -eq '429' }).Count -gt 0
    }
    Write-Host "      OJO: la ventana fija puede bloquear la IP hasta ~60s (en Docker Desktop" -ForegroundColor Yellow
    Write-Host "      todas las peticiones comparten la IP gateway). Espera antes de seguir." -ForegroundColor Yellow
}

Write-Host ""
Write-Host "=== RESUMEN: PASS=$script:pass FAIL=$script:fail ===" -ForegroundColor $(if ($script:fail -eq 0) { 'Green' } else { 'Red' })
Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
exit $(if ($script:fail -eq 0) { 0 } else { 1 })
