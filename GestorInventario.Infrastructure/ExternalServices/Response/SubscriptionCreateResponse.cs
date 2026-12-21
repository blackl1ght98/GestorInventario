using GestorInventario.Infrastructure.ExternalServices.Common;
using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.ExternalServices.Response;

public class SubscriptionCreateResponse
{
    [JsonProperty("links")]
    public  List<LinkPaypal>? Links { get; set; }
}