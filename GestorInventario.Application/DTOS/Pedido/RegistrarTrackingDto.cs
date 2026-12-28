using System.Text.Json.Serialization;
using GestorInventario.Domain.enums.Pedido;

namespace GestorInventario.Application.DTOS.Pedido
{
    /// <summary>
    /// Solicitud para registrar el tracking de un pedido: identificador del pedido
    /// y transportista elegido. El número de seguimiento lo genera PayPal.
    /// </summary>
    public record RegistrarTrackingDto
    {
        public int PedidoId { get; init; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public Carrier Carrier { get; init; }
    }
}
