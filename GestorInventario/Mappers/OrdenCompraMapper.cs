using GestorInventario.Application.DTOS.OrdenCompra;
using GestorInventario.ViewModels.OrdenCompra;

namespace GestorInventario.Mappers;

/// <summary>
/// Mapea los DTOs de ordenes de compra (Application) a ViewModels (Web),
/// para que las vistas no consuman DTOs de Application. Patron de la casa:
/// OrderMapper. El avance de la lista se precalcula aqui (suma de lineas)
/// para no arrastrarlas hasta la vista.
/// </summary>
public static class OrdenCompraMapper
{
    public static OrdenCompraListaViewModel ToListaViewModel(this OrdenCompraDetalleDto dto)
    {
        if (dto is null) return null!;

        return new OrdenCompraListaViewModel
        {
            Id = dto.Id,
            NumeroOrden = dto.NumeroOrden,
            NombreProveedor = dto.NombreProveedor,
            FechaOrden = dto.FechaOrden,
            Estado = dto.Estado,
            Total = dto.Total,
            Currency = dto.Currency,
            TotalUnidades = dto.Lineas?.Sum(l => l.Cantidad) ?? 0,
            RecibidasUnidades = dto.Lineas?.Sum(l => l.CantidadRecibida) ?? 0
        };
    }

    public static OrdenCompraDetalleViewModel ToDetalleViewModel(this OrdenCompraDetalleDto dto)
    {
        if (dto is null) return null!;

        return new OrdenCompraDetalleViewModel
        {
            Id = dto.Id,
            NumeroOrden = dto.NumeroOrden,
            NombreProveedor = dto.NombreProveedor,
            Estado = dto.Estado,
            FechaOrden = dto.FechaOrden,
            FechaRecepcion = dto.FechaRecepcion,
            Currency = dto.Currency,
            Iva = dto.Iva,
            Subtotal = dto.Subtotal,
            Total = dto.Total,
            Notas = dto.Notas,
            RespuestaProveedor = dto.RespuestaProveedor,
            FechaRespuestaProveedor = dto.FechaRespuestaProveedor,
            ComentarioRespuestaProveedor = dto.ComentarioRespuestaProveedor,
            Lineas = dto.Lineas?.Select(l => l.ToViewModel()).ToList() ?? new List<LineaOrdenCompraViewModel>(),
            Mensajes = dto.Mensajes?.Select(m => m.ToViewModel()).ToList() ?? new List<MensajeOrdenCompraViewModel>()
        };
    }

    public static LineaOrdenCompraViewModel ToViewModel(this LineaOrdenCompraDetalleDto dto)
    {
        if (dto is null) return null!;

        return new LineaOrdenCompraViewModel
        {
            Id = dto.Id,
            NombreProducto = dto.NombreProducto,
            Cantidad = dto.Cantidad,
            CantidadRecibida = dto.CantidadRecibida,
            CostoUnitario = dto.CostoUnitario,
            Subtotal = dto.Subtotal
        };
    }

    public static MensajeOrdenCompraViewModel ToViewModel(this MensajeOrdenCompraDto dto)
    {
        if (dto is null) return null!;

        return new MensajeOrdenCompraViewModel
        {
            Autor = dto.Autor,
            EsProveedor = dto.EsProveedor,
            Texto = dto.Texto,
            FechaCreacion = dto.FechaCreacion
        };
    }
}