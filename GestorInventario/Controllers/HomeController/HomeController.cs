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
        private readonly IPedidoRepository _pedidoRepository;

        public HomeController(ILogger<HomeController> logger, IPedidoRepository pedidoRepository)
        {
            _logger = logger;
            _pedidoRepository = pedidoRepository;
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
            var resumen = await _pedidoRepository.ObtenerResumenDashboardAsync();

            var vm = new DashboardViewModel
            {
                PedidosPagados = resumen.PedidosPagados,
                PedidosReembolsados = resumen.PedidosReembolsados,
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
