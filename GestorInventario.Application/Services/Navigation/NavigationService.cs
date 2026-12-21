using GestorInventario.Application.Constants;
using GestorInventario.Application.DTOS.Navigation;
using GestorInventario.Application.Interfaces.Web;

namespace GestorInventario.Application.Services.Navigation;

public class NavigationService : INavigationService
{
    private readonly ICurrentUserAccessor _currentUserAccessor;

    public NavigationService(ICurrentUserAccessor currentUserAccessor)
    {
        _currentUserAccessor = currentUserAccessor;
    }

    public bool IsAdmin => _currentUserAccessor.IsAdmin(); 
    public bool IsAuthenticated => _currentUserAccessor.IsAuthenticated();
  

    public List<MenuItemDto> ObtenerDashboardItem()
    {
        if (!IsAdmin) return new();

        return new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.Home, Action = NavigationRoutes.DashBoard, Text = "Dashboard", Title = "Página principal", Icon = "bi-house" }
        };
    }

    public List<MenuItemDto> ObtenerGestionUsuariosItems()
    {
        // Solo administradores
        if (!IsAdmin) return new();

        return new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.User, Action = NavigationRoutes.Index, Text = "Panel de Administración", Title = "Panel de administración" },
            new() { Controller = NavigationRoutes.Role, Action = NavigationRoutes.ObtenerRoles, Text = "Roles", Title = "Gestionar roles" },
        };
    }

    public List<MenuItemDto> ObtenerInventarioItems()
    {
        // Solo usuarios autenticados (Admin o Usuario)
        if (!IsAuthenticated) return new();

        var items = new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.Pedidos, Action = NavigationRoutes.Index, Text = "Pedidos", Icon = "bi-cart", Title = "Ver pedidos" }
        };

        if (IsAdmin)
        {
            items.Insert(0, new() { Controller = NavigationRoutes.Proveedor, Action = NavigationRoutes.Index, Text = "Proveedores", Icon = "bi-truck", Title = "Gestionar proveedores" });
            items.Insert(1, new() { Controller = NavigationRoutes.Rembolso, Action = NavigationRoutes.Index, Text = "Rembolsos", Icon = "bi-cart", Title = "Gestionar reembolsos" });
        }

        return items;
    }

    public List<MenuItemDto> ObtenerProductosItem()
    {
        // Visible solo para autenticados
        if (!IsAuthenticated) return new();

        return new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.Productos, Action = NavigationRoutes.Index, Text = "Productos", Icon = "bi-box", Title = "Ver productos" }
        };
    }

    public List<MenuItemDto> ObtenerTransaccionesItems()
    {
        // Visible solo para autenticados
        if (!IsAuthenticated) return new();

        return new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.Rembolso, Action = NavigationRoutes.FormularioRembolso, Text = "Formulario rembolso", Icon = "bi-cash", Title = "Gestionar reembolsos" },
            new() { Controller = NavigationRoutes.Carrito, Action = NavigationRoutes.Index, Text = "Carrito", Icon = "bi-cart3", Title = "Ver carrito" }
        };
    }

    public List<MenuItemDto> ObtenerOperacionesPayPalItems()
    {
        if (!IsAuthenticated) return new();

        var items = new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.PaypalPlan, Action = NavigationRoutes.MostrarPlanes, Text = "Planes PayPal" },
            new() { Controller = NavigationRoutes.PaypalSubscription, Action = NavigationRoutes.ObtenerSuscripcionUsuario, Text = "Suscripción Usuario" }
        };

        if (IsAdmin)
        {
            items.Insert(0, new() { Controller = NavigationRoutes.PaypalProduct, Action = NavigationRoutes.MostrarProductos, Text = "Productos PayPal" });
            items.Insert(1, new() { Controller = NavigationRoutes.PaypalSubscription, Action = NavigationRoutes.TodasSuscripciones, Text = "Suscriptores" });
        }

        return items;
    }

    public List<MenuItemDto> ObtenerUserMenuItems()
    {
        if (!IsAuthenticated) return new();

        return new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.Auth, Action = NavigationRoutes.Logout, Text = "Cerrar sesión" },
            new() { Controller = NavigationRoutes.User, Action = NavigationRoutes.Edit, Text = "Actualizar Perfil" },
            new() { Controller = NavigationRoutes.Auth, Action = NavigationRoutes.ChangePassword, Text = "Cambiar Contraseña" }
        };
    }
  
    public List<MenuItemDto> ObtenerLoginItem()
    {
        if (IsAuthenticated) return new();

        return new List<MenuItemDto>
        {
            new() { Controller = NavigationRoutes.Auth, Action = NavigationRoutes.Login, Text = "Iniciar sesión", Title = "Iniciar sesión" }
        };
    }
}