using GestorInventario.Extensions;

using GestorInventario.Middlewares;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;

using System.Threading.RateLimiting;
using System.Text.Json.Serialization;
using GestorInventario.Domain.enums.Usuario;
using GestorInventario.Infrastructure.Configuration;
using GestorInventario.Infrastructure.Data.Seeders;
using GestorInventario.Infrastructure.Extensions;
using StackExchange.Redis;
using SameSiteMode = Microsoft.AspNetCore.Http.SameSiteMode;

var builder = WebApplication.CreateBuilder(args);

var envConfig = new EnvironmentConfig(builder.Configuration);
// Agregar variables de entorno a la configuración
builder.Configuration.AddEnvironmentVariables();

// Caché distribuida: Redis cuando está activo, memoria en caso contrario.
if (envConfig.UseRedis)
    builder.Services.ConfigureRedis(envConfig.RedisConectionString);
else
    builder.Services.AddDistributedMemoryCache();

//Para que no salte una excepcion en consultas que son recursivas
builder.Services.AddControllersWithViews().AddJsonOptions(options => options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

//Configuracion DB
builder.Services.AddDatabaseContext(builder.Configuration);

//CORS
builder.Services.AddCors(options =>
{
    // Orígenes explícitos (antes AllowAnyOrigin, demasiado abierto). Configurable
    // vía CORS_ALLOWED_ORIGINS (separados por comas); el default son los orígenes
    // locales de la app. Sin AllowCredentials: las cookies no cruzan de origen,
    // así que los clientes legítimos same-origin siguen funcionando igual.
    var origenesPermitidos = (Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS")
        ?? "https://localhost:8081,https://localhost:8080,http://localhost:8081,http://localhost:8080")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    options.AddDefaultPolicy(builder =>
    {
        builder.WithOrigins(origenesPermitidos).AllowAnyMethod().AllowAnyHeader();
    });
});

//Servicios generales
builder.Services.AddMemoryCache();
builder.Services.AddAntiforgery();
builder.Services.AddHttpContextAccessor();

//Servicios especificos 
builder.Services.AddRepositories();
builder.Services.AddApplicationServices();
builder.Services.AddSingletonServices();
builder.Services.AddBackgroundServices();
PayPalInvoiceRendererBootstrap.Initialize();
//Peticiones de paypal
builder.Services.AddPayPalHttpClient(builder.Configuration);
builder.Services.AddWebOptimizer();
//Configuracion de la memoria cache
builder.Services.AddHybridCacheService();
//Configuracion de autenticacion
builder.Services.AddConfigureAuthentication(builder.Configuration);



builder.Services.ConfigureAntiforgery();

builder.Services.AddHsts(options =>
{
    options.Preload = true;
    options.IncludeSubDomains = true;
    options.MaxAge = TimeSpan.FromDays(60);

});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("EsAdministrador", policy =>
        policy.RequireAssertion(ctx => ctx.User.IsInRole(Rol.Administrador.ToString())));
});

// Rate limiting por IP en los endpoints de /Auth: frenazo DoS/escaneo, no
// la defensa fina contra fuerza bruta (esa es el bloqueo por cuenta con
// IIntentoAccesoService). Umbral amplio a propósito: bajo Docker Desktop
// todas las peticiones llegan con la IP de la gateway.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("AuthLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "ip-desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddSession(options =>
{
    //Si el usuario esta inactivo 20 minutos la sesion se cierra automaticamente
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    //evita que las operaciones lentas bloqueen el servidor
    options.IOTimeout = TimeSpan.FromMinutes(30);
    //La cookie solo es accesible por el servidor
    options.Cookie.HttpOnly = true;
    //Cuando el usuario rechaza las cookies esto no se vera afectado
    options.Cookie.IsEssential = true;
    //Cuando el usuario rechaza las cookies esto no se vera afectado
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always; 
    options.Cookie.SameSite = SameSiteMode.Lax; // Lax: same-site + navegaciones GET de primer nivel (retornos de PayPal siguen llegando con la cookie). POST cross-site no la envía; no existe ningún flujo legítimo cross-site en la app.
});
builder.Services.AddDataProtection()
    .UseCryptographicAlgorithms(new AuthenticatedEncryptorConfiguration
    {
        EncryptionAlgorithm = EncryptionAlgorithm.AES_256_CBC,
        ValidationAlgorithm = ValidationAlgorithm.HMACSHA256
    });



var app = builder.Build();

// Headers de seguridad en TODAS las respuestas (estáticos, vistas y errores).
app.UseMiddleware<SecurityHeadersMiddleware>();

await DatabaseSeeder.SeedInitialRolesAsync(app);
await DatabaseSeeder.SeedInitialMonedasAsync(app);
app.UseWebOptimizer();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
  
    app.UseHsts();
}

app.UseHttpsRedirection();

// Configurar cache para archivos estáticos
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
       
          var extension = Path.GetExtension(ctx.File.Name).ToLowerInvariant();
        if (extension is ".css" or ".js" or ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".woff2")
        {
            var durationInSeconds = 60 * 60 * 24 * 365; // 1 año
            ctx.Context.Response.Headers[HeaderNames.CacheControl] = $"public, max-age={durationInSeconds}, immutable";
        }
        else
        {
            ctx.Context.Response.Headers[HeaderNames.CacheControl] = "no-cache";
        }
        
    }
});
app.Use(async (context, next) =>
{
    if (!context.Request.IsHttps)
    {
        context.Response.StatusCode = 400; 
        context.Response.ContentType = "text/html";

        var env = context.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var fileInfo = env.ContentRootFileProvider.GetFileInfo("Views/Shared/HttpNotAllowed.cshtml");

        if (fileInfo.Exists)
        {
            using var stream = fileInfo.CreateReadStream();
            using var reader = new StreamReader(stream);
            var html = await reader.ReadToEndAsync();
            await context.Response.WriteAsync(html);
        }
        else
        {
            await context.Response.WriteAsync("<h1>HTTPS requerido</h1><p>Esta página solo funciona con HTTPS.</p>");
        }

        return;
    }

    await next();
});
app.UseImageProcessing();
app.UseCors();

app.UseRouting();
app.UseRateLimiter(); // Frenazo por IP en /Auth (ver AddRateLimiter arriba)

// Validación antiforgery global en métodos unsafe (POST/PUT/PATCH/DELETE):
// cierra los 22 endpoints sin [ValidateAntiForgeryToken] de la auditoría y
// protege los futuros por defecto. Debe ir tras UseRouting (lee la metadata
// del endpoint para honrar [IgnoreAntiforgeryToken]).
app.UseMiddleware<AntiforgeryGuardMiddleware>();

app.UseAuthentication(); // Identifica al usuario
app.UseSession();
app.UseJwtAuthentication(); // pone en uso el middleware de autenticacion
app.UseAuthorization(); // Evalúa políticas y roles

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

