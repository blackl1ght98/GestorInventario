
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.ViewModels.Paypal;

namespace GestorInventario.Projections;

public static class PaypalProductExtensions
{ 
    public static ProductPaypalViewmodel ToProjection(this ProductSummaryDto product)
    {
        if (product == null) return null!;

        return new ProductPaypalViewmodel
        {
            Id = product.Id,
            Nombre = product.Name,
            Descripcion = product.Description!
        };
    }
}