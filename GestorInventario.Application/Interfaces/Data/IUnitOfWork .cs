using GestorInventario.Application.Interfaces.Repositories;

namespace GestorInventario.Application.Interfaces.Data
{
    public interface IUnitOfWork : IDisposable
    {
        IUserRepository UserRepository { get; }
        IRoleRepository RoleRepository { get; }
        IPaypalRepository PaypalRepository { get; }
        ICarritoRepository CarritoRepository { get; }
        IProviderRepository ProviderRepository { get; }
        public IPedidoRepository PedidoRepository { get;}
        public IProductRepository ProductRepository { get; }
        IOrdenCompraRepository OrdenCompraRepository { get; }
       
       
    }
}
