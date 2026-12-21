using GestorInventario.Application.Constants;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Services.User;
using GestorInventario.Domain.enums.Usuario;
using GestorInventario.Domain.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Data.Seeders;

public static class DatabaseSeeder
{
    public static async Task SeedInitialRolesAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("DatabaseSeeder");

        try
        {
            var rolesRepo = services.GetRequiredService<IRoleRepository>();
                
            var existing = await rolesRepo.GetAllAsync();
            if (existing.Any())
            {
                logger.LogInformation(
                    "Roles already seeded ({Count} found). Skipping.",
                    existing.Count);
                return;
            }

            logger.LogInformation("No roles found. Seeding initial roles...");

            var admin = new Roles { Nombre = Rol.Administrador.ToString() };
            var user = new Roles { Nombre = Rol.Usuario.ToString() };

            await rolesRepo.AddAsync(admin);
            await rolesRepo.AddAsync(user);

            logger.LogInformation("Seeded 2 roles.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error seeding initial roles");
            throw; 
        }
    }

    /// <summary>
    /// Monedas admitidas por PayPal. Se ejecuta al arrancar y solo inserta si la
    /// tabla está vacía (no es un servicio en segundo plano).
    /// </summary>
    public static async Task SeedInitialMonedasAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("DatabaseSeeder");

        try
        {
            var context = services.GetRequiredService<GestorInventarioContext>();

            var existentes = await context.Moneda.CountAsync();
            if (existentes > 0)
            {
                logger.LogInformation(
                    "Monedas already seeded ({Count} found). Skipping.", existentes);
                return;
            }

            logger.LogInformation("No monedas found. Seeding initial monedas...");

            var monedas = new List<Moneda>
            {
                new() { Codigo = "AUD", Nombre = "Australian dollar" },
                new() { Codigo = "BRL", Nombre = "Brazilian real" },
                new() { Codigo = "CAD", Nombre = "Canadian dollar" },
                new() { Codigo = "CNY", Nombre = "Chinese Renmenbi" },
                new() { Codigo = "CZK", Nombre = "Czech koruna" },
                new() { Codigo = "DKK", Nombre = "Danish krone" },
                new() { Codigo = "EUR", Nombre = "Euro" },
                new() { Codigo = "HKD", Nombre = "Hong Kong dollar" },
                new() { Codigo = "HUF", Nombre = "Hungarian forint" },
                new() { Codigo = "ILS", Nombre = "Israeli new shekel" },
                new() { Codigo = "JPY", Nombre = "Japanese yen" },
                new() { Codigo = "MYR", Nombre = "Malaysian ringgit" },
                new() { Codigo = "MXN", Nombre = "Mexican peso" },
                new() { Codigo = "TWD", Nombre = "New Taiwan dollar" },
                new() { Codigo = "NZD", Nombre = "New Zealand dollar" },
                new() { Codigo = "NOK", Nombre = "Norwegian krone" },
                new() { Codigo = "PHP", Nombre = "Philippine peso" },
                new() { Codigo = "PLN", Nombre = "Polish zloty" },
                new() { Codigo = "GBP", Nombre = "Pound sterling" },
                new() { Codigo = "RUB", Nombre = "Russian ruble" },
                new() { Codigo = "SGD", Nombre = "Singapore dollar" },
                new() { Codigo = "SEK", Nombre = "Swedish krona" },
                new() { Codigo = "CHF", Nombre = "Swiss franc" },
                new() { Codigo = "THB", Nombre = "Thai baht" },
                new() { Codigo = "USD", Nombre = "United States dollar" }
            };

            context.Moneda.AddRange(monedas);
            await context.SaveChangesAsync();

            logger.LogInformation("Seeded {Count} monedas.", monedas.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error seeding initial monedas");
            throw;
        }
    }
}