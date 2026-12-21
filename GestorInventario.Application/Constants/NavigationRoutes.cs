namespace GestorInventario.Application.Constants;

/// <summary>
/// Nombres de controller/action usados por el menú de navegación.
/// Centralizados para que un cambio de endpoint se haga en un solo sitio;
/// NavigationServiceTests valida que todos siguen resolviendo a acciones reales.
/// </summary>
public static class NavigationRoutes
{
    // Controllers
    public const string Home = "Home";
    public const string User = "User";
    public const string Role = "Role";
    public const string Pedidos = "Pedidos";
    public const string Proveedor = "Proveedor";
    public const string Rembolso = "Rembolso";
    public const string Productos = "Productos";
    public const string Carrito = "Carrito";
    public const string PaypalPlan = "PaypalPlan";
    public const string PaypalSubscription = "PaypalSubscription";
    public const string PaypalProduct = "PaypalProduct";
    public const string Auth = "Auth";

    // Actions
    public const string DashBoard = "DashBoard";
    public const string Index = "Index";
    public const string ObtenerRoles = "ObtenerRoles";
    public const string FormularioRembolso = "FormularioRembolso";
    public const string MostrarPlanes = "MostrarPlanes";
    public const string ObtenerSuscripcionUsuario = "ObtenerSuscripcionUsuario";
    public const string TodasSuscripciones = "TodasSuscripciones";
    public const string MostrarProductos = "MostrarProductos";
    public const string Logout = "Logout";
    public const string Edit = "Edit";
    public const string ChangePassword = "ChangePassword";
    public const string Login = "Login";
}
