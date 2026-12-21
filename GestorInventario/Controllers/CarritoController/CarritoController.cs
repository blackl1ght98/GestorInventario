using GestorInventario.Application.DTOS.Carrito;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Common;
using GestorInventario.Domain.Common;
using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Carrito;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GestorInventario.Controllers.CarritoController
{
    public class CarritoController : Controller
    {       
        private readonly ICarritoRepository _carritoRepository;              
        private readonly ILogger<CarritoController> _logger;        
        private readonly IPolicyExecutor _policyExecutor;       
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly IPaginationService _paginationService;
        private readonly IPaymentService _paymentService;
        private readonly ICarritoService _carritoService;
        public CarritoController(
         ICarritoRepository carritorepository,  
         ICurrentUserAccessor currentUser, 
         ICarritoService carritoService,
         ILogger<CarritoController> logger,  
         IPolicyExecutor policyExecutor,  
         IPaginationService pagination, 
         IPaymentService paymentService)
        {          
            _carritoRepository = carritorepository;       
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
                    () => _carritoRepository.ObtenerCarritoUsuarioAsync(usuarioId)
                );


                if (carrito == null)
                {
                    var carritoUsuario = await _policyExecutor.ExecutePolicyAsync(
                        () => _carritoService.ObtenerOCrearCarritoUsuarioAsync(usuarioId)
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

                // El carrito no se pagina: se cargan todas las líneas y se mapean.
                var itemsDelCarrito = await _policyExecutor.ExecutePolicyAsync(
                    () => _carritoRepository.ObtenerItemsConProductoYProveedorAsync(carritoId)
                );
                var resultadoMonedas = await _policyExecutor.ExecutePolicyAsync(
                    () => _carritoRepository.ObtenerMonedasAsync()
                );

             
                var viewModel = itemsDelCarrito.Mapear(
                    d => new CarritoViewmodel
                    {
                        IdDetallePedido = d.Id,
                        Cantidad = d.Cantidad,
                        Descripcion = d.Producto.Descripcion,
                        Imagen = d.Producto.Imagen,
                        NombreProducto = d.Producto.NombreProducto,
                        NombreProveedor = d.Producto.IdProveedorNavigation.NombreProveedor,
                        Precio = d.Producto.Precio,
                        Total = d.Cantidad * d.Producto.Precio
                    },
                    items =>
                    {
                        var (subtotal, impuestos, total) = CalculadoraFiscal.CalcularTotales(
                            items.Select(i => (i.Precio, i.Cantidad)));

                        return new CarritoIndexViewModel
                        {
                            Items = items,
                            Subtotal = subtotal,
                            Impuestos = impuestos,
                            Total = total,
                            Monedas = new SelectList(resultadoMonedas, "Codigo", "Codigo")
                        };
                    });


                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los productos del carrito");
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

                var resultado = await _policyExecutor.ExecutePolicyAsync(() => _paymentService.PagarAsync(monedaSeleccionada, usuarioId));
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
            var resultado= await _carritoService.IncrementarCantidadAsync(id);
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
           

            var resultado= await _carritoService.DecrementarCantidadAsync(id);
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
        
        public async Task<IActionResult> EliminarProductoCarritoAsync(int id)
        {
            try
            {
               
                var resultado = await _carritoService.EliminarProductoCarritoAsync(id);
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
                var success = await _policyExecutor.ExecutePolicyAsync(() => _carritoService.AgregarProductoAlCarritoAsync(dto));
                if (!success.Success)
                {
                    TempData["ErrorMessage"] = success.Message;

                }
                return RedirectToAction("Index","Productos");
            }
            catch (Exception ex)
            {
             
                _logger.LogError(ex, "Error al agregar el product al carrito");
                return RedirectToAction("Error", "Home");
            }
        }

    }
}
