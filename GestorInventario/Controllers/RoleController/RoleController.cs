using GestorInventario.Application.DTOS.Gestion_Roles;
using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Rol;
using GestorInventario.ViewModels.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestorInventario.Controllers.RoleController
{
    public class RoleController : Controller
    {
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IPaginationService _paginationService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<RoleController> _logger;
        private readonly IRoleService _roleService;
        public RoleController(IPolicyExecutor policyExecutor, IPaginationService paginationService,
            IUnitOfWork unitOfWork,IRoleService roleService, ILogger<RoleController> logger)
        {
            _policyExecutor = policyExecutor;
            _paginationService = paginationService;
            _unitOfWork = unitOfWork;
            _roleService = roleService;
            _logger = logger;
        }

        [Authorize(Policy = "EsAdministrador")]
        [HttpGet]
        public async Task<IActionResult> ObtenerRoles([FromQuery] Paginacion paginacion)
        {
            try
            {
                var queryable = _policyExecutor.ExecutePolicy(() => _unitOfWork.RoleRepository.ObtenerRoles());


                var viewModel = await _paginationService.PaginarYMapearAsync(
                    queryable,
                    paginacion,
                    r => new RolViewModel
                    {
                        Nombre = r.Nombre,
                        NumeroUsuarios = r.Usuarios.Count(),
                        RoleId = r.Id
                    });


                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los roles");
                return RedirectToAction("Error", "Home");
            }
        }

        [Authorize(Policy = "EsAdministrador")]
        [HttpGet]
        public async Task<IActionResult> VerUsuariosPorRol(int id, [FromQuery] Paginacion paginacion)
        {
            try
            {
                var usuariosQueryable =
                    _policyExecutor.ExecutePolicy(() => _unitOfWork.UserRepository.ObtenerUsuariosPorRol(id));


                var todosLosRoles = _policyExecutor.ExecutePolicy(() => _unitOfWork.RoleRepository.ObtenerRoles());
                var selectRolesDto = todosLosRoles.Select(r => new SelectRolDto
                {
                    Id = r.Id,
                    Nombre = r.Nombre
                }).ToList();

                var listRolDto = new ListRolDto
                {
                    Roles = selectRolesDto
                };
                var viewModel = await _paginationService.PaginarYMapearAsync(
                    usuariosQueryable,
                    paginacion,
                    r => new RolUserViewmodel
                    {
                        NombreRol = r.IdRolNavigation.Nombre,
                        Email = r.Email,
                        NombreCompleto = r.NombreCompleto,
                        UsuarioId = r.Id
                    },
                    new UserByRolViewModel
                    {
                        RolId = id,
                        TodosLosRoles = listRolDto
                    });

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los usuarios del rol con Id {Id}", id);
                return RedirectToAction("Error", "Home");
            }
        }
        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> CambiarRol([FromBody] CambiarRolDto request)
        {
            try
            {
                var cambiarRol = await _roleService.CambiarRol(request.Id, request.RolId);
                if (!cambiarRol.Success)
                {
                    return Json(new { success = false, errorMessage = cambiarRol.Message });
                }
                return Json(new { success = true, errorMessage = cambiarRol.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cambiar el rol del usuario con Id {Id}", request.Id);
                return Json(new
                {
                    success = false,
                    errorMessage = "El servidor ha tardado mucho en responder, intenta de nuevo más tarde."
                });
            }
        }
      
    }
}