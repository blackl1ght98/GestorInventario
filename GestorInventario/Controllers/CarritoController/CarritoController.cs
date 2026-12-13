using GestorInventario.Application.DTOS.Carrito;
using GestorInventario.Application.DTOS.ShopCart;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.ShoppingCart;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GestorInventario.Controllers.CarritoController
{
    public class CarritoController : Controller
    {       
        private readonly IShopCartRepository _shopCartRepository;              
        private readonly ILogger<CarritoController> _logger;        
        private readonly IPolicyExecutor _policyExecutor;       
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly IPaginationService _paginationService;
        private readonly IPaymentService _paymentService;
        private readonly IShopCartService _carritoService;
        public CarritoController(
         IShopCartRepository carritorepository,  
         ICurrentUserAccessor currentUser, 
         IShopCartService carritoService,
         ILogger<CarritoController> logger,  
         IPolicyExecutor policyExecutor,  
         IPaginationService pagination, 
         IPaymentService paymentService)
        {          
            _shopCartRepository = carritorepository;       
            _logger = logger;              
            _policyExecutor= policyExecutor;           
            _paginationService = pagination;
            _currentUserAccessor = currentUser;
            _paymentService = paymentService;
            _carritoService=carritoService;
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Index([FromQuery] Paginacion paginacion)
        {
            try
            {
                int usuarioId = _currentUserAccessor.GetCurrentUserId();

                int carritoId;

                var carrito = await _policyExecutor.ExecutePolicyAsync(
                    () => _shopCartRepository.ObtenerCarritoUsuario(usuarioId)
                );


                if (carrito == null)
                {
                    var carritoUsuario = await _policyExecutor.ExecutePolicyAsync(
                        () => _carritoService.CrearCarritoUsuario(usuarioId)
                    );

                    if (!carritoUsuario.Success)
                    {
                        TempData["ErrorMessage"] = carritoUsuario.Message ?? "No se pudo crear el carrito.";
                        return RedirectToAction("Error", "Home");
                    }

                    carritoId = carritoUsuario.Data;
                }
                else
                {
                    carritoId = carrito.Id;
                }

                var itemsDelCarrito = _policyExecutor.ExecutePolicy(
                    () => _shopCartRepository.ObtenerItemsConDetalles(carritoId)
                );
                var paginationResult = await _policyExecutor.ExecutePolicyAsync(() =>
                    _paginationService.PaginarAsync(itemsDelCarrito, paginacion)
                );
                var subtotal = paginationResult.Items.Sum(item => item.Producto.Precio * (item.Cantidad));
                var impuestos = subtotal * 0.21m;        
                var total = subtotal + impuestos;        
                var resultadoMonedas = await _policyExecutor.ExecutePolicyAsync(
                    () => _shopCartRepository.ObtenerMoneda()
                );

                var dto = paginationResult.Items.Select(d => new CarritoCardViewmodelDto
                {
                    IdDetallePedido = d.Id,
                    Cantidad = d.Cantidad,
                    Descripcion = d.Producto.Descripcion,
                    Imagen = d.Producto.Imagen,
                    NombreProducto = d.Producto.NombreProducto,
                    NombreProveedor = d.Producto.IdProveedorNavigation.NombreProveedor,
                    Precio = d.Producto.Precio,
                    Total = d.Cantidad * d.Producto.Precio,

                }).ToList();
                var viewModel = new CarritoViewModel
                {
                    Productos = dto,
                    Subtotal = subtotal,
                    Impuestos = impuestos,          // ← IVA 
                    Shipping = 0m,
                    Total = total,                  // ← Total con IVA
                    Monedas = new SelectList(resultadoMonedas, "Codigo", "Codigo"),
                    Paginas = paginationResult.Paginas.ToList(),
                    TotalPaginas = paginationResult.TotalPaginas,
                    PaginaActual = paginationResult.PaginaActual
                };

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los productos del shopCart");
                return RedirectToAction("Error", "Home");
            }
        }
        //Metodo que realiza el pago
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(string monedaSeleccionada)
        {
            CultureHelper.SetInvariantCulture();
            try
            {
                int usuarioId = _currentUserAccessor.GetCurrentUserId();

                var resultado = await _policyExecutor.ExecutePolicyAsync(() => _paymentService.Pagar(monedaSeleccionada, usuarioId));
                if (resultado.Success)
                {
                    return Redirect(resultado.Data);
                }
                else
                {
                    _logger.LogError("Ocurrio un error al redireccionar a paypal");
                    return RedirectToAction("Index", "Home");
                }

            }
            catch (Exception ex)
            {
               
                _logger.LogError(ex, "Error al realizar el checkout");
                return RedirectToAction("Error", "Home");
            }

        }
        //Metodo para incrementar  productos
        [HttpPost]
        [Authorize]
       
        public async Task<ActionResult> Incrementar(int id)
        {
            var resultado= await _carritoService.Incremento(id);
            if (resultado.Success)
            {
                return RedirectToAction(nameof(Index));
            }
            else
            {
                TempData["ErrorMessage"]=resultado.Message;
                return RedirectToAction(nameof(Index));
            }                
        }
        //Metodo para decrementar product
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Decrementar(int id)
        {
           

            var resultado= await _carritoService.Decremento(id);
            if (resultado.Success)
            {
                return RedirectToAction("Index");

            }
            else
            {
                TempData["ErrorMessage"] = resultado.Message;
                return RedirectToAction("Index");
            }                     
        }
       //Metodo para eliminar un product
        [HttpPost]
        [Authorize]
        
        public async Task<IActionResult> EliminarProductoCarrito(int id)
        {
            try
            {
               
                var resultado = await _carritoService.EliminarProductoCarrito(id);
                if (resultado.Success)
                {
                    return RedirectToAction("Index");
                }
                else
                {
                    TempData["ErrorMessage"] = resultado.Message;
                    return RedirectToAction("Index");
                }             
            }
            catch (Exception ex)
            {

               
                _logger.LogError(ex, "Error al realizar el checkout");
                return RedirectToAction("Error", "Home");
            }

        }
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Agregar(int idProducto, int cantidad)
        {
            try
            {
                int usuarioId = _currentUserAccessor.GetCurrentUserId();
                var dto = new AddProductShopCartDto
                {
                    Cantidad = cantidad,
                    IdProducto =  idProducto,
                    UsuarioId =  usuarioId,

                };
                var success = await _policyExecutor.ExecutePolicyAsync(() => _carritoService.AgregarProductoAlCarrito(dto));
                if (!success.Success)
                {
                    TempData["ErrorMessage"] = success.Message;

                }
                return RedirectToAction("Index","Productos");
            }
            catch (Exception ex)
            {
             
                _logger.LogError(ex, "Error al agregar el product al shopCart");
                return RedirectToAction("Error", "Home");
            }
        }

    }
}
