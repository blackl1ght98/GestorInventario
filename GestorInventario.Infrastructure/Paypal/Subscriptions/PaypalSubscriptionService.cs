using System.Globalization;
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Application.Interfaces.Payments;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Infrastructure.ExternalServices.Request;
using GestorInventario.Infrastructure.ExternalServices.Response;
using GestorInventario.Infrastructure.Mappers;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.Paypal.Subscriptions
{
    public class PaypalSubscriptionService : IPaypalSubscriptionService
    {
        private readonly ILogger<PaypalSubscriptionService> _logger;
        private readonly IPayPalHttpClient _paypal;


        public PaypalSubscriptionService(ILogger<PaypalSubscriptionService> logger,
            IPayPalHttpClient paypal)
        {
            _logger = logger;
            _paypal = paypal;
        }

        #region creacion de un product y plan de suscripcion

        public async Task<OperationResult<string>> CreateProductAsync(string productName, string productDescription,
            string productType, string productCategory)
        {
            try
            {
                var productRequest = BuildProductRequest(productName, productDescription, productType, productCategory);
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v1/catalogs/products/",
                    productRequest,
                    describeError: (status, body) => $"Error al crear el product {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<string>.Fail(respuesta.Message);

                var productResponse = JsonConvert.DeserializeObject<CreateProductResponse>(respuesta.Unwrap());
                if (productResponse?.Id is null)
                    return OperationResult<string>.Fail("No se pudo crear el producto en PayPal.");

                return OperationResult<string>.Ok(productResponse.Id, "Producto creado con exito");
            }
            catch (Exception ex)
            {
                return OperationResult<string>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }


        private CreateProductRequest BuildProductRequest(string productName, string productDescription,
            string productType, string productCategory)
        {
            return new CreateProductRequest
            {
                Nombre = productName,
                Description = productDescription,
                Type = productType,
                Category = productCategory,
                Imagen = "https://example.com/product-image.jpg"
            };
        }

        public async Task<OperationResult<string>> CreateSubscriptionPlanAsync(string productId, string planName,
            string description, decimal amount, string currency, string intervalUnit, int trialDays = 0,
            decimal trialAmount = 0.00m)
        {
            CultureHelper.SetInvariantCulture();
            try
            {
                var planRequest = BuildPaypalPlanRequest(productId, planName, description, amount, currency, trialDays,
                    trialAmount, intervalUnit);

                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    "v1/billing/plans",
                    planRequest,
                    describeError: (status, body) => $"Error al crear la suscripcion {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<string>.Fail(respuesta.Message);

                var responseObject = JsonConvert.DeserializeObject<PaypalPlanDetailsResponse>(respuesta.Unwrap());
                if (responseObject?.Id is null)
                    return OperationResult<string>.Fail("No se pudo crear el plan de suscripción en PayPal.");

                return OperationResult<string>.Ok(responseObject.Id, "Plan creado con exito");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear el plan de suscripción");
                return OperationResult<string>.Fail(
                    "Ocurrio un error al crear el plan de suscripcion intentelo de nuevo mas tarde");
            }
        }

        private PlanRequest BuildPaypalPlanRequest(
            string productId,
            string planName,
            string description,
            decimal amount,
            string currency,
            int trialDays = 0,
            decimal trialAmount = 0.00m,
            string intervalUnit = "MONTH")
        {
            var billingCycles = new List<BillingCycleRq>();

            // Ciclo de prueba (si existe)
            if (trialDays > 0)
            {
                billingCycles.Add(new BillingCycleRq
                {
                    TenureType = "TRIAL",
                    Sequence = 1,
                    Frequency = new FrequencyRq
                    {
                        IntervalUnit = "DAY",
                        IntervalCount = trialDays
                    },
                    TotalCycles = 1,
                    PricingScheme = new PricingSchemeRq
                    {
                        FixedPrice = new FixedPriceRq
                        {
                            Value = trialAmount.ToString("0.00", CultureInfo.InvariantCulture),
                            CurrencyCode = currency
                        }
                    }
                });
            }


            billingCycles.Add(new BillingCycleRq
            {
                TenureType = "REGULAR",
                Sequence = trialDays > 0 ? 2 : 1,
                Frequency = new FrequencyRq
                {
                    IntervalUnit = intervalUnit, // "MONTH" o "YEAR"
                    IntervalCount = 1
                },
                TotalCycles = intervalUnit == "YEAR" ? 0 : 12,
                PricingScheme = new PricingSchemeRq
                {
                    FixedPrice = new FixedPriceRq
                    {
                        Value = amount.ToString("0.00", CultureInfo.InvariantCulture),
                        CurrencyCode = currency
                    }
                }
            });

            return new PlanRequest
            {
                ProductId = productId,
                Name = planName,
                Description = description,
                Status = "ACTIVE",
                BillingCycles = billingCycles.ToArray(),
                PaymentPreferences = new PaymentPreferencesRq
                {
                    AutoBillOutstanding = true,
                    SetupFee = new FixedPriceRq { Value = "0.00", CurrencyCode = currency },
                    SetupFeeFailureAction = "CONTINUE",
                    PaymentFailureThreshold = 3
                },
                Taxes = new TaxesRq
                {
                    Percentage = "10",
                    Inclusive = false
                }
            };
        }

        #endregion

        #region Obtener detalles del plan

        public async Task<OperationResult<PlanDetailsDto>> ObtenerDetallesPlanAsync(string id)
        {
            if (string.IsNullOrEmpty(id))
                return OperationResult<PlanDetailsDto>.Fail("El ID del plan es requerido.");

            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Get,
                    $"v1/billing/plans/{id}",
                    describeError: (status, body) =>
                        $"Error al obtener los detalles del plan: {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<PlanDetailsDto>.Fail(respuesta.Message);

                var planDetails = JsonConvert.DeserializeObject<PaypalPlanDetailsResponse>(respuesta.Unwrap());
                if (planDetails == null)
                    return OperationResult<PlanDetailsDto>.Fail("No se pudieron obtener los detalles del plan.");

                return OperationResult<PlanDetailsDto>.Ok(PlanDetailsMapper.ToDto(planDetails));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al obtener los detalles del plan {PlanId}", id);
                return OperationResult<PlanDetailsDto>.Fail($"Error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region Obtener product asociado a un plan

        public async Task<OperationResult<ProductsPageDto>> GetProductsAsync(int page = 1, int pageSize = 10)
        {
            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Get,
                    $"v1/catalogs/products?page_size={pageSize}&page={page}",
                    describeError: (status, body) => $"Error al obtener los productos {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<ProductsPageDto>.Fail(respuesta.Message);

                var jsonResponse = JsonConvert.DeserializeObject<PaypalProductCollectionResponse>(respuesta.Unwrap());
                if (jsonResponse == null)
                    return OperationResult<ProductsPageDto>.Fail("Respuesta de productos vacía");

                var hasNextPage = jsonResponse.Links?.Any(link => link.Rel == "next") ?? false;

                var dto = new ProductsPageDto
                {
                    HasNextPage = hasNextPage,
                    Products = jsonResponse.Products?
                        .Select(p => new ProductSummaryDto
                        {
                            Id = p.Id,
                            Name = p.Name,
                            Description = p.Description
                        })
                        .ToList() ?? new List<ProductSummaryDto>()
                };

                return OperationResult<ProductsPageDto>.Ok(dto);
            }
            catch (Exception ex)
            {
                return OperationResult<ProductsPageDto>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region Obtener Planes de suscripcion

        public async Task<OperationResult<SubscriptionPlansPageDto>> GetSubscriptionPlansAsync(
            int page = 1, int pageSize = 6)
        {
            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Get,
                    $"v1/billing/plans?page_size={pageSize}&page={page}",
                    describeError: (_, _) => "Error al obtener los planes");
                if (!respuesta.Success)
                    return OperationResult<SubscriptionPlansPageDto>.Fail(respuesta.Message);

                // Deserializamos usando el DTO tipado para la lista
                var plansListResponse =
                    JsonConvert.DeserializeObject<PaypalPlansCollectionResponse>(respuesta.Unwrap());
                if (plansListResponse == null)
                    return OperationResult<SubscriptionPlansPageDto>.Fail("No se pudo obtener los planes");

                bool hasNextPage = plansListResponse.Links.Any(link => link.Rel == "next");

                // En paralelo, pero con techo de concurrencia para no saturar PayPal.
                using var semaforo = new SemaphoreSlim(5);
                var tareas = plansListResponse.Plans.Select(async plan =>
                {
                    await semaforo.WaitAsync();
                    try
                    {
                        var detalle = await _paypal.ExecutePayPalRequestAsync<string>(
                            HttpMethod.Get,
                            $"v1/billing/plans/{plan.Id}",
                            describeError: (_, _) => "Error al obtener los detalles de los planes");
                        if (!detalle.Success)
                            return OperationResult<PaypalPlanResponse>.Fail(detalle.Message);

                        var dto = JsonConvert.DeserializeObject<PaypalPlanResponse>(detalle.Unwrap());
                        return dto is null
                            ? OperationResult<PaypalPlanResponse>.Fail("No se pudieron obtener los detalles del plan")
                            : OperationResult<PaypalPlanResponse>.Ok(dto);
                    }
                    finally
                    {
                        semaforo.Release();
                    }
                });

                var resultados = await Task.WhenAll(tareas);
                var fallo = resultados.FirstOrDefault(r => !r.Success);
                if (fallo is not null)
                    return OperationResult<SubscriptionPlansPageDto>.Fail(fallo.Message);

                var detailedPlans = resultados.Select(r => r.Unwrap()).ToList();
                var result = PlanPageMapper.ToPageDto(detailedPlans, hasNextPage);
                return OperationResult<SubscriptionPlansPageDto>.Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al procesar detalles del plan");
                return OperationResult<SubscriptionPlansPageDto>.Fail("Error al obtener los detalles del plan");
            }
        }

        #endregion

        #region Editar product vinculado a un plan

        public async Task<OperationResult<string>> EditarProductoAsync(string id, string name, string description)
        {
            try
            {
                var consulta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Get,
                    $"v1/catalogs/products/{id}",
                    describeError: (status, body) =>
                        $"Error al obtener la informacion para editar el product: {status} - {body}");
                if (!consulta.Success)
                    return OperationResult<string>.Fail(consulta.Message);

                // Crear la solicitud PATCH usando DTOs
                var patchRequest = BuildEditProductRequest(name, description);
                var actualizacion = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Patch,
                    $"v1/catalogs/products/{id}",
                    patchRequest,
                    describeError: (status, body) => $"Error al  editar el product: {status} - {body}");
                if (!actualizacion.Success)
                    return OperationResult<string>.Fail(actualizacion.Message);

                return OperationResult<string>.Ok("Producto actualizado con éxito");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar el product con ID {ProductId}", id);
                return OperationResult<string>.Fail("Ocurrio un error al actualizar el producto ");
            }
        }

        private List<PatchOperationRequest> BuildEditProductRequest(string name, string description)
        {
            return new List<PatchOperationRequest>
            {
                new PatchOperationRequest
                {
                    Operation = "replace",
                    Path = "/name",
                    Value = name
                },
                new PatchOperationRequest
                {
                    Operation = "replace",
                    Path = "/description",
                    Value = description
                }
            };
        }

        #endregion

        #region Actualizar precios de un plan

        public async Task<OperationResult<PlanPriceUpdateResultDto>> UpdatePricingPlanAsync(
            string planId,
            decimal? trialAmount,
            decimal regularAmount,
            string currency)
        {
            CultureHelper.SetInvariantCulture();
            try
            {
                var responseBody = await ObtenerDetallesPlanAsync(planId);
                if (!responseBody.Success)
                    return OperationResult<PlanPriceUpdateResultDto>.Fail(
                        "Ocurrió un error al obtener el plan. Inténtelo de nuevo más tarde.");


                var pricingUpdates = DeterminePricingUpdates(
                    responseBody.Data!, trialAmount, regularAmount, currency, planId);

                if (!pricingUpdates.Any())
                    return OperationResult<PlanPriceUpdateResultDto>.Fail(
                        "No se proporcionaron esquemas de precios válidos para actualizar el plan. " +
                        "Los precios enviados son idénticos a los actuales o no se proporcionaron cambios.");

                // Request solo de Infrastructure (PayPal)
                var planRequest = new UpdatePricingPlanRequest { PricingSchemes = pricingUpdates };

                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v1/billing/plans/{planId}/update-pricing-schemes",
                    planRequest,
                    describeError: (status, body) =>
                    {
                        var errorResponse = JsonConvert.DeserializeObject<PaypalErrorResponse>(body);

                        return errorResponse?.Name switch
                        {
                            "PRICING_SCHEME_INVALID_AMOUNT" =>
                                "Uno o más precios son idénticos al valor actual. Debes proporcionar un precio diferente.",
                            "PRICING_SCHEME_UPDATE_NOT_ALLOWED" =>
                                "No es posible actualizar el precio de un plan activo que ya tiene suscripciones asociadas. " +
                                "Crea un nuevo plan o actualiza las suscripciones de forma individual.",
                            _ => $"Error al actualizar precios: {status} - {body}"
                        };
                    });
                if (!respuesta.Success)
                    return OperationResult<PlanPriceUpdateResultDto>.Fail(respuesta.Message);

                // DTO limpio hacia Application
                var resultDto = new PlanPriceUpdateResultDto
                {
                    PlanId = planId,
                    PricingSchemes = pricingUpdates.Select(u => new PlanPriceSchemeDto
                    {
                        BillingCycleSequence = u.BillingCycleSequence,
                        Value = u.PricingScheme!.FixedPrice.Value!,
                        CurrencyCode = u.PricingScheme.FixedPrice.CurrencyCode
                    }).ToList()
                };

                return OperationResult<PlanPriceUpdateResultDto>.Ok(resultDto, "Precio actualizado en PayPal");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar el precio del plan");
                return OperationResult<PlanPriceUpdateResultDto>.Fail(
                    $"Error inesperado al actualizar el precio del plan: {ex.Message}");
            }
        }

        private List<UpdatePricingSchemes> DeterminePricingUpdates(
            PlanDetailsDto planDetails,
            decimal? trialAmount,
            decimal regularAmount,
            string currency,
            string planId)
        {
            var pricingSchemes = new List<UpdatePricingSchemes>();
            var (hasTrial, currentTrialPrice, currentRegularPrice) = AnalyzeCurrentPricing(planDetails);

            HandleTrialPricingUpdate(pricingSchemes, hasTrial, trialAmount, currentTrialPrice, currency, planId);
            HandleRegularPricingUpdate(pricingSchemes, hasTrial, regularAmount, currentRegularPrice, currency, planId);

            return pricingSchemes;
        }

        private (bool hasTrial, decimal? trialPrice, decimal? regularPrice)
            AnalyzeCurrentPricing(PlanDetailsDto planDetails)
        {
            bool hasTrial = planDetails.BillingCycles.Any(bc => bc.TenureType == "TRIAL");
            decimal? currentTrialPrice = null;
            decimal? currentRegularPrice = null;

            foreach (var cycle in planDetails.BillingCycles)
            {
                if (cycle.TenureType == "TRIAL" && cycle.PricingScheme?.FixedPrice?.Value != null)
                    currentTrialPrice = decimal.Parse(
                        cycle.PricingScheme.FixedPrice.Value, CultureInfo.InvariantCulture);
                else if (cycle.TenureType == "REGULAR" && cycle.PricingScheme?.FixedPrice?.Value != null)
                    currentRegularPrice = decimal.Parse(
                        cycle.PricingScheme.FixedPrice.Value, CultureInfo.InvariantCulture);
            }

            return (hasTrial, currentTrialPrice, currentRegularPrice);
        }

        private void HandleTrialPricingUpdate(List<UpdatePricingSchemes> pricingSchemes, bool hasTrial,
            decimal? trialAmount, decimal? currentTrialPrice, string currency, string planId)
        {
            if (!hasTrial) return;

            if (trialAmount.HasValue && trialAmount != currentTrialPrice)
            {
                pricingSchemes.Add(CreatePricingScheme(1, trialAmount.Value, currency));
                _logger.LogInformation($"Incluyendo ciclo de prueba para el plan {planId} con precio {trialAmount}.");
            }
            else if (trialAmount.HasValue && trialAmount == currentTrialPrice)
            {
                _logger.LogInformation(
                    $"El precio de prueba {trialAmount} es idéntico al actual ({currentTrialPrice}) para el plan {planId}. Se omite el ciclo de prueba.");
            }
            else if (!trialAmount.HasValue)
            {
                _logger.LogInformation(
                    $"No se proporcionó un precio de prueba para el plan {planId}. Se omite el ciclo de prueba.");
            }
        }

        private void HandleRegularPricingUpdate(List<UpdatePricingSchemes> pricingSchemes, bool hasTrial,
            decimal regularAmount, decimal? currentRegularPrice, string currency, string planId)
        {
            if (regularAmount != currentRegularPrice)
            {
                pricingSchemes.Add(CreatePricingScheme(hasTrial ? 2 : 1, regularAmount, currency));
                _logger.LogInformation($"Incluyendo ciclo regular para el plan {planId} con precio {regularAmount}.");
            }
            else
            {
                _logger.LogInformation(
                    $"El precio regular {regularAmount} es idéntico al actual ({currentRegularPrice}) para el plan {planId}. Se omite el ciclo regular.");
            }
        }

        private UpdatePricingSchemes CreatePricingScheme(int sequence, decimal amount, string currency)
        {
            return new UpdatePricingSchemes
            {
                BillingCycleSequence = sequence,
                PricingScheme = new UpdatePricingScheme
                {
                    FixedPrice = new UpdateFixedPrice
                    {
                        Value = amount.ToString("0.00", CultureInfo.InvariantCulture),
                        CurrencyCode = currency
                    }
                }
            };
        }

        #endregion

        #region Suscribirse a un plan

        public async Task<OperationResult<string>> SubscribirseAsync(string id, string returnUrl, string cancelUrl,
            string planName)
        {
            try
            {
                CultureHelper.SetInvariantCulture();
                var subscriptionRequest = BuildSubscriptionRequest(id, returnUrl, cancelUrl, planName);
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    "v1/billing/subscriptions",
                    subscriptionRequest,
                    describeError: (status, body) => $"Error al subscribirse: {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<string>.Fail(respuesta.Message);

                var subscriptionJson = JsonConvert.DeserializeObject<SubscriptionCreateResponse>(respuesta.Unwrap());
                if (subscriptionJson == null)
                    return OperationResult<string>.Fail("No se pudo iniciar el proceso para suscribirse");

                var approvalLink = subscriptionJson.Links?.FirstOrDefault(link => link.Rel == "approve")?.Href;
                if (string.IsNullOrEmpty(approvalLink))
                    return OperationResult<string>.Fail(
                        "No se encontró el enlace de aprobación en la respuesta de PayPal.");

                return OperationResult<string>.Ok(approvalLink, "Redirigiendo a paypal");
            }
            catch (Exception ex)
            {
                // Capturamos cualquier otro error inesperado (red, timeout, etc.)
                return OperationResult<string>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        private SubscriptionCreateRequest BuildSubscriptionRequest(string id, string returnUrl, string cancelUrl,
            string planName)
        {
            return new SubscriptionCreateRequest
            {
                PlanId = id,
                ApplicationContext = new ApplicationContext
                {
                    BrandName = planName,
                    Locale = "es-ES",
                    ShippingPreference = "NO_SHIPPING",
                    UserAction = "SUBSCRIBE_NOW",
                    PaymentMethod = new PaymentMethod
                    {
                        PayerSelected = "PAYPAL",
                        PayeePreferred = "IMMEDIATE_PAYMENT_REQUIRED"
                    },
                    ReturnUrl = returnUrl,
                    CancelUrl = cancelUrl
                }
            };
        }

        #endregion

        #region Obtener detalles de la suscripción

        public async Task<OperationResult<PaypalSubscriptionDto>> ObtenerDetallesSuscripcionAsync(string subscriptionId)
        {
            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Get,
                    $"v1/billing/subscriptions/{subscriptionId}",
                    describeError: (_, _) => "Error al obtener los detalles de la subscripcion");
                if (!respuesta.Success)
                    return OperationResult<PaypalSubscriptionDto>.Fail(respuesta.Message);

                var subscriptionDetails = JsonConvert.DeserializeObject<PaypalSubscriptionResponse>(respuesta.Unwrap());
                if (subscriptionDetails is null)
                    return OperationResult<PaypalSubscriptionDto>.Fail(
                        "No se pudieron obtener los detalles de la suscripción.");

                var result = SubscriptionDetailsMapper.ToDto(subscriptionDetails);
                return OperationResult<PaypalSubscriptionDto>.Ok(result);
            }
            catch (Exception ex)
            {
                // Capturamos cualquier otro error inesperado (red, timeout, etc.)
                return OperationResult<PaypalSubscriptionDto>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region desactivar plan de suscripcion

        public async Task<OperationResult<(string planId, string planStatus)>> DesactivarPlanAsync(string planId)
        {
            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v1/billing/plans/{planId}/deactivate",
                    describeError: (status, body) => $"Error al desactivar el plan: {status}- {body}");
                if (!respuesta.Success)
                    return OperationResult<(string, string)>.Fail(respuesta.Message);

                return await ObtenerDetallesPlanAsync(planId)
                    .Bind(plan => OperationResult<(string, string)>.Ok(
                        (planId, plan.Status), "Plan desactivado con exito"));
            }
            catch (Exception ex)
            {
                // Capturamos cualquier otro error inesperado (red, timeout, etc.)
                return OperationResult<(string, string)>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region Activar plan

        public async Task<OperationResult<(string planId, string planStatus)>> ActivarPlanAsync(string planId)
        {
            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v1/billing/plans/{planId}/activate",
                    describeError: (status, body) => $"Error al activar el plan: {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<(string, string)>.Fail(respuesta.Message);

                return await ObtenerDetallesPlanAsync(planId)
                    .Bind(detalles => OperationResult<(string, string)>.Ok(
                        (planId, detalles.Status), "Plan activado con éxito"));
            }
            catch (Exception ex)
            {
                // Capturamos cualquier otro error inesperado (red, timeout, etc.)
                return OperationResult<(string, string)>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region Cancelar Subscripcion

        public async Task<OperationResult<(string subId, EstadoSuscripcion subStatus)>> CancelarSuscripcionAsync(
            string subscriptionId, string reason)
        {
            try
            {
                var subscriptionRequest = new
                {
                    reason = reason,
                };
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v1/billing/subscriptions/{subscriptionId}/cancel",
                    subscriptionRequest,
                    describeError: (_, _) => "Error al cancelar la subscripcion");
                if (!respuesta.Success)
                    return OperationResult<(string, EstadoSuscripcion)>.Fail(respuesta.Message);

                return await ObtenerDetallesSuscripcionAsync(subscriptionId)
                    .Bind(detalles => OperationResult<(string, EstadoSuscripcion)>.Ok(
                        (subscriptionId, detalles.Status), "Suscripción cancelada exitosamente"));
            }
            catch (Exception ex)
            {
                // Capturamos cualquier otro error inesperado (red, timeout, etc.)
                return OperationResult<(string, EstadoSuscripcion)>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region Suspender suscripcion

        public async Task<OperationResult<(string subId, EstadoSuscripcion subStatus)>> SuspenderSuscripcionAsync(
            string subscriptionId, string reason)
        {
            try
            {
                var razon = new { reason = reason };
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v1/billing/subscriptions/{subscriptionId}/suspend",
                    razon,
                    describeError: (_, _) => "Error al suspender la subscripcion");
                if (!respuesta.Success)
                    return OperationResult<(string, EstadoSuscripcion)>.Fail(respuesta.Message);

                return await ObtenerDetallesSuscripcionAsync(subscriptionId)
                    .Bind(details => OperationResult<(string, EstadoSuscripcion)>.Ok(
                        (subscriptionId, details.Status), "Subscripcion suspendida con éxito"));
            }
            catch (Exception ex)
            {
                // Capturamos cualquier otro error inesperado (red, timeout, etc.)
                return OperationResult<(string, EstadoSuscripcion)>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region Activar suscripcion

        public async Task<OperationResult<(string subId, EstadoSuscripcion subStatus)>> ActivarSuscripcionAsync(
            string subscriptionId, string reason)
        {
            try
            {
                var razon = new { reason = reason };

                // 1. Ejecutar la petición de activación. El cuerpo puede contener datos
                // del pagador: solo se usa el código HTTP para el mensaje de error.
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v1/billing/subscriptions/{subscriptionId}/activate",
                    razon,
                    describeError: (status, _) => $"Error al activar la suscripción {subscriptionId}: {status}");
                if (!respuesta.Success)
                    return OperationResult<(string, EstadoSuscripcion)>.Fail(respuesta.Message);

                // 2. Obtener los detalles para confirmar el estado actual.
                // Bind propaga el fallo con su mensaje, sin lanzar excepciones.
                return await ObtenerDetallesSuscripcionAsync(subscriptionId)
                    .Bind(details => OperationResult<(string, EstadoSuscripcion)>.Ok(
                        (subscriptionId, details.Status), "Suscripción activada con éxito"));
            }
            catch (Exception ex)
            {
                // Capturamos cualquier otro error inesperado (red, timeout, etc.)
                return OperationResult<(string, EstadoSuscripcion)>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion
    }
}