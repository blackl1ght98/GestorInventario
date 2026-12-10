
using GestorInventario.Application.DTOS.Orders;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.ViewModels;
using GestorInventario.ViewModels.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace GestorInventario.Controllers.HomeController
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IOrderRepository _orderRepository;

        public HomeController(ILogger<HomeController> logger, IOrderRepository orderRepository)
        {
            _logger = logger;
            _orderRepository = orderRepository;
        }

        public IActionResult Index()
        {
           
           
            return View();
        }
        /**    
         DASHBOARD EN PROCESO DE CONTRUCCION
         */
        [Authorize]
        public async Task<IActionResult> DashBoard()
        {
            var resumen = await _orderRepository.ObtenerResumenDashboardAsync();

            var vm = new DashboardViewModel
            {
                PedidosPagados = resumen.PedidosPagados,
                PedidosDevueltos = resumen.PedidosDevueltos,
                PedidosEntregados = resumen.PedidosEntregados,
                PedidosCancelados = resumen.PedidosCancelados,
                PedidosHoy = resumen.PedidosHoy,
                PedidosEsteMes = resumen.PedidosEsteMes,
                IngresosTotales = resumen.IngresosTotales,
                IngresosMesActual = resumen.IngresosMesActual,
                TicketPromedio = resumen.TicketPromedio
            };

            return View(vm);
        }
        public IActionResult Error()
        {
            return View();
        }


    }
}
