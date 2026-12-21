using GestorInventario.Application.DTOS.Proveedor;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;
using GestorInventario.Shared.Utilities;


namespace GestorInventario.Application.Services.Provider;

public class ProviderService : IProviderService
{
    private readonly IProviderRepository _repository;

    public ProviderService(IProviderRepository repository)
    {
        _repository = repository;
    }

    public async Task<OperationResult<string>> CrearProveedor(CrearProveedorDto model)
    {
        var existingProvider = await _repository.ObtenerProveedorNombre(model.NombreProveedor);
        if (existingProvider != null)
        {
            return OperationResult<string>.Fail("Ya existe un proveedor registrado con ese nombre");
        }

        var proveedor = ProviderMapper.CrearProveedor(model);
        var guardado = await _repository.AddAsync(proveedor);
        if (!guardado.Success)
            return OperationResult<string>.Fail(guardado.Message);

        return OperationResult<string>.Ok("Proveedor creado con exito");
    }

    public async Task<OperationResult<string>> EditarProveedor(EditarProveedorDto model)
    {
        var proveedor = await _repository.ObtenerProveedorId(model.Id);
        if (proveedor == null)
        {
            return OperationResult<string>.Fail();
        }

        ProviderMapper.EditarProveedor(proveedor, model);
        var guardado = await _repository.UpdateAsync(proveedor);
        if (!guardado.Success)
            return OperationResult<string>.Fail(guardado.Message);

        return OperationResult<string>.Ok("Proveedor editado con éxito");
    }

    public async Task<OperationResult<string>> EliminarProveedor(int Id)
    {
        var proveedor = await _repository.ObtenerProveedoresConProductos(Id);
        if (proveedor == null)
        {
            return OperationResult<string>.Fail();
        }

        if (proveedor.Productos.Any())
        {
            return OperationResult<string>.Fail("El proveedor no se puede eliminar porque tiene productos asociados");
        }

        await _repository.DeleteAsync(proveedor);

        return OperationResult<string>.Ok("Proveedor eliminado con exito");
    }
}