using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Subscriptions;

namespace GestorInventario.Projections;

public static class PaypalProductExtensions
{ 
    public static ProductPaypalViewmodel ToProjection(this ProductSummaryDto product)
    {
        if (product == null) return null;

        return new ProductPaypalViewmodel
        {
            Id = product.Id,
            Nombre = product.Name,
            Descripcion = product.Description
        };
    }
}