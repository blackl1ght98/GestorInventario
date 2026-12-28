using System.Reflection;
using GestorInventario.Application.DTOS.Navigation;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Navigation;
using Moq;

namespace GestorInventario.PruebasUnitarias.Application.Services.Navigation;

public class NavigationServiceTests
{
    [Fact]
    public void TodosLosItemsDelMenu_ApuntanAControllersYAccionesReales()
    {
        var items = ObtenerTodosLosItems();

        Assert.NotEmpty(items);

        var assembly = Assembly.Load("GestorInventario");
        var tiposPublicos = assembly.GetTypes()
            .Where(t => t.IsClass && t.IsPublic)
            .ToList();

        foreach (var item in items)
        {
            var tipoController = tiposPublicos
                .FirstOrDefault(t => t.Name == item.Controller + "Controller");

            Assert.True(tipoController is not null,
                $"No existe el controller '{item.Controller}' (item '{item.Text}').");

            var accionExiste = tipoController!.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Any(m => m.Name == item.Action);

            Assert.True(accionExiste,
                $"No existe la action '{item.Action}' en '{item.Controller}Controller' (item '{item.Text}').");
        }
    }

    private static List<MenuItemDto> ObtenerTodosLosItems()
    {
        var items = new List<MenuItemDto>();

        var accessorAutenticado = new Mock<ICurrentUserAccessor>();
        accessorAutenticado.Setup(a => a.IsAuthenticated()).Returns(true);
        accessorAutenticado.Setup(a => a.IsAdmin()).Returns(true);
        var admin = new NavigationService(accessorAutenticado.Object);

        items.AddRange(admin.ObtenerDashboardItem());
        items.AddRange(admin.ObtenerGestionUsuariosItems());
        items.AddRange(admin.ObtenerInventarioItems());
        items.AddRange(admin.ObtenerProductosItem());
        items.AddRange(admin.ObtenerTransaccionesItems());
        items.AddRange(admin.ObtenerOperacionesPayPalItems());
        items.AddRange(admin.ObtenerUserMenuItems());

        // ObtenerLoginItem solo devuelve el item cuando NO está autenticado.
        var accessorInvitado = new Mock<ICurrentUserAccessor>();
        accessorInvitado.Setup(a => a.IsAuthenticated()).Returns(false);
        accessorInvitado.Setup(a => a.IsAdmin()).Returns(false);
        items.AddRange(new NavigationService(accessorInvitado.Object).ObtenerLoginItem());

        return items;
    }
}
