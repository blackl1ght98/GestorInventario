using GestorInventario.Application.DTOS.Usuario;
using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;

using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GestorInventario.Controllers.UserController
{
    public class UserController : Controller
    {
        private readonly ILogger<UserController> _logger;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly IPaginationService _paginationService;
        private readonly IUserService _userService;
        public UserController(
            ILogger<UserController> logger,
            IUnitOfWork unitOfWork,
            IUserService userManagement,
            IPolicyExecutor policyExecutor,
            IPaginationService paginationService,
            ICurrentUserAccessor currentUser
         )
        {
            _logger = logger;
            _policyExecutor = policyExecutor;
            _unitOfWork = unitOfWork;
            _paginationService = paginationService;
            _currentUserAccessor = currentUser;
            _userService = userManagement;
        }
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> Index(string buscar, [FromQuery] Paginacion paginacion)
        {
            try
            {
                var currentUserId = _currentUserAccessor.GetCurrentUserId();

                var queryable = _policyExecutor.ExecutePolicy(() =>
                    _unitOfWork.UserRepository.ObtenerUsuarios())
                    .Where(u => u.Id != currentUserId); 

                if (!string.IsNullOrEmpty(buscar))
                {
                    queryable = queryable.Where(s => s.NombreCompleto.Contains(buscar));
                }
                var viewModel = await _paginationService.PaginarYMapearAsync(
                    queryable,
                    paginacion,
                    u => new UserViewmodel
                    {
                        BajaUsuario = u.BajaUsuario,
                        Email = u.Email,
                        FechaRegistro = u.FechaRegistro,
                        Id = u.Id,
                        NombreCompleto = u.NombreCompleto,
                        NombreRol = u.IdRolNavigation.Nombre
                    });
                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los datos del usuario");
                return RedirectToAction("Error", "Home");
            }
        }
        public IActionResult Create()
        {
            try
            {
                 CargarRolesEnViewData();
                return View();
            }
            catch (Exception ex)
            {
                
                _logger.LogError(ex, "Error al visualizar la vista de creación de usuario");
                return RedirectToAction("Error", "Home");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateUserFormViewModel model)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    CargarRolesEnViewData();
                    return View(model);
                }
                var dto = new RegisterUserDto
                {
                    Email = model.Email,
                    Password = model.Password,
                    NombreCompleto = model.NombreCompleto,
                    FechaNacimiento = model.FechaNacimiento,
                    Telefono = model.Telefono,
                    Direccion = model.Direccion,
                    Ciudad = model.Ciudad,
                    CodigoPostal = model.CodigoPostal,
                };

               

                var result = await _policyExecutor.ExecutePolicyAsync(
                    () => _userService.CrearUsuarioAsync(dto));

                if (!result.Success)
                {
                    CargarRolesEnViewData();
                    ModelState.AddModelError(nameof(model.Password), result.Message);
                    return View(model);
                }

            

                return RedirectToAction(nameof(RegistroExitoso));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al realizar el registro del usuario");
                return RedirectToAction("Error", "Home");
            }
        }

        public  IActionResult RegistroExitoso()
        {
            return View();
        }
        [AllowAnonymous]
        [HttpGet("user/confirm-registration/{UserId}/{Token}")]
        public async Task<IActionResult> ConfirmRegistration(ConfirmarTokenDto confirmar)
        {
            try
            {               
                var validar = await _userService.ValidarRegistroAsync(confirmar);
                if (!validar.Success) {
                    _logger.LogWarning("Validación rechazada: {Reason}", validar.Message);
                }
                return RedirectToAction("Login", "Auth");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fallo validando el registro del usuario {UserId}", confirmar.UserId);
                return RedirectToAction("Error", "Home");
            }
            
        }
        [AllowAnonymous]
        [HttpGet("user/confirm-change-email/{UserId}/{Token}")]
        public async Task<IActionResult> ConfirmChangeEmail(ConfirmarTokenDto confirmar)
        {
            try
            {               
                var validar = await _userService.ValidarCorreoAsync(confirmar);
                if (!validar.Success) {
                    _logger.LogWarning("Validación rechazada: {Reason}", validar.Message);
                }
                return RedirectToAction("Login", "Auth");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fallo validando el cambio de email del usuario {UserId}", confirmar.UserId);
                return RedirectToAction("Error", "Home");
            }
            
        }
        [Authorize]
        public async Task<ActionResult> Edit(int id)
        {
            try
            {
                var userIdClaim = _currentUserAccessor.GetCurrentUserId();
                int usuarioAEditarId = id == 0 ? userIdClaim : id;

                if (!_currentUserAccessor.IsAdmin() && usuarioAEditarId != userIdClaim)
                {
                    _logger.LogWarning("Intento de acceso no autorizado al perfil del usuario {UserId}", id);
                    TempData["ErrorMessage"] = "No tienes permiso para editar este usuario.";
                    return RedirectToAction("Error", "Home");
                }

               
                var usuario = await _policyExecutor.ExecutePolicyAsync(
                    () => _unitOfWork.UserRepository.ObtenerUsuarioPorIdAsync(usuarioAEditarId));

                if ( usuario == null)
                {
                 
                    _logger.LogWarning("Intento de editar usuario inexistente con ID {UserId}", id);
                    return RedirectToAction(nameof(Index));
                }
              
               
            
                var viewModel = new EditUserFormViewModel
                {
                    Id = usuario.Id,
                    Email = usuario.Email,
                    NombreCompleto = usuario.NombreCompleto,
                    FechaNacimiento = usuario.FechaNacimiento,
                    Telefono = usuario.Telefono,
                    Direccion = usuario.Direccion ?? "No especificada",
                    Ciudad = usuario.Ciudad,
                    CodigoPostal = usuario.CodigoPostal.ToString(),
                    EsEdicionPropia = usuarioAEditarId == userIdClaim,
                };
                return View(viewModel);
            }
            catch (Exception ex)
            {
               
                _logger.LogError(ex, "Error al visualizar la vista de edición de usuario {UserId}", id);
                return RedirectToAction("Error", "Home");
            }
        }
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
     
        public async Task<ActionResult> Edit(EditUserFormViewModel userVM)
        {
            try
            {             
                if (!ModelState.IsValid)
                {
                    return View(userVM);
                }

                int usuarioActual = _currentUserAccessor.GetCurrentUserId();
                if (!_currentUserAccessor.IsAdmin() && userVM.Id != usuarioActual)
                {
                    _logger.LogWarning("Intento de edición no autorizada del usuario {UserId} por el usuario {UsuarioActual}", userVM.Id, usuarioActual);
                    TempData["ErrorMessage"] = "No tienes permiso para editar este usuario.";
                    return RedirectToAction("Error", "Home");
                }

                var dto = new EditUserDto
                {
                    Id = userVM.Id,
                    Email = userVM.Email,
                    NombreCompleto = userVM.NombreCompleto,
                    FechaNacimiento = userVM.FechaNacimiento,
                    Telefono = userVM.Telefono,
                    Direccion = userVM.Direccion,
                    Ciudad = userVM.Ciudad,
                    CodigoPostal = userVM.CodigoPostal.ToString(),
                };
                var result= await _userService.EditarUsuarioAsync(dto);
               
                if (!result.Success)
                {
                    return View(userVM);
                }
               
                TempData["SuccessMessage"] = result.Message;
              
                return RedirectToAction(nameof(Edit));
                
            }
            catch (Exception ex)
            {
                
                _logger.LogError(ex, "Error al editar la información del usuario");
                return RedirectToAction("Error", "Home");
            }
        }
        [Authorize(Policy = "EsAdministrador")]
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var usuario = await _policyExecutor.ExecutePolicyAsync(() => _unitOfWork.UserRepository.ObtenerUsuarioPorIdAsync(id));
                if (usuario == null)
                {
                    _logger.LogWarning("Solicitud de borrado con usuario inexistente {RequestedUserId} por {UserId}",
                        id, _currentUserAccessor.GetCurrentUserId());
                    return RedirectToAction(nameof(Index));
                }
                var viewModel = new DeleteUserViewModel
                {
                    Id = usuario.Id,
                    NombreCompleto = usuario.NombreCompleto,
                    Email = usuario.Email,
                    Direccion = usuario.Direccion,
                    Ciudad = usuario.Ciudad,
                    CodigoPostal = usuario.CodigoPostal,
                    FechaNacimiento = usuario.FechaNacimiento,
                    FechaRegistro = usuario.FechaRegistro
                };

                return View(viewModel);
            }
            catch (Exception ex)
            {
               
                _logger.LogError(ex, "Error al visualizar la vista de eliminacion del usuario");
                return RedirectToAction("Error", "Home");
            }

        }
        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int Id)
        {
            try
            {
                var result = await _policyExecutor.ExecutePolicyAsync(() =>_userService.EliminarUsuarioAsync(Id));
                if (result.Success)
                    return RedirectToAction(nameof(Index));
                _logger.LogError(result.Message);
                return RedirectToAction(nameof(Delete), new { id = Id });
            }
            catch (Exception ex)
            {
                
                _logger.LogError(ex, "Error al eliminar un usuario");
                return RedirectToAction("Error", "Home");
            }
        }
        // Este metodo se llaman desde el script alta-baja-usuario.js
        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> BajaUsuarioPost([FromBody] CambiarEstadoUsuarioDto request)
        {
            var currentUserId = _currentUserAccessor.GetCurrentUserId();
            if (request.Id == currentUserId)
            {
              
                return Json(new
                {
                    success = false,
                    errorMessage = "No puedes cambiar el estado de tu propio usuario."
                });
            }
            var result = await _policyExecutor.ExecutePolicyAsync(() => _userService.CambiarEstadoUsuarioAsync(request.Id,false));
         
            if (result.Success)
            {
                return Json(new { success = true });
            }
            return Json(new { success = false, errorMessage = result.Message });
            
        }
        // Este metodo se llaman desde el script alta-baja-usuario.js
        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
     
        public async Task<IActionResult> AltaUsuarioPost([FromBody] CambiarEstadoUsuarioDto request)
        {
            var currentUserId = _currentUserAccessor.GetCurrentUserId();
            if (request.Id == currentUserId)
            {
                // JSON, no redirect: el fetch del script no puede parsear HTML.
                return Json(new
                {
                    success = false,
                    errorMessage = "No puedes cambiar el estado de tu propio usuario."
                });
            }
            var result = await _policyExecutor.ExecutePolicyAsync(() => _userService.CambiarEstadoUsuarioAsync(request.Id,true));
          
            if (result.Success)
            {
                return Json(new { success = true });
            }
            return Json(new { success = false, errorMessage = result.Message });
            
        }
        private void CargarRolesEnViewData()
        {
            var roles = _policyExecutor.ExecutePolicy(() => _unitOfWork.RoleRepository.ObtenerRoles());
            ViewData["Roles"] = new SelectList(roles, "Id", "Nombre");
        }
    }
}
