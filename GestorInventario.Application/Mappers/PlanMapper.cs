using System.Globalization;
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers
{
    public static class PlanMapper
    {
        public static PlanPaypalDto ToPlanProjection(this PlanDetails detail)
        {
            var billingCycles = new List<CatalogPlanBillingCycleDto>();

            // Ciclo de prueba (si existe)
            if (detail.TrialFixedPrice.HasValue && detail.TrialIntervalUnit != null)
            {
                billingCycles.Add(new CatalogPlanBillingCycleDto
                {
                    TenureType = "TRIAL",
                    TotalCycles = detail.TrialTotalCycles ?? 0,
                    Sequence = 1,
                    PricingScheme = new CatalogPlanPricingSchemeDto
                    {
                        FixedPrice = new PlanMoneyDto
                        {
                            Value = detail.TrialFixedPrice.Value.ToString("F2", CultureInfo.InvariantCulture),
                            CurrencyCode = detail.CurrencyCode ?? "EUR"
                        }
                    },
                    Frequency = new CatalogPlanFrequencyDto
                    {
                        IntervalUnit = detail.TrialIntervalUnit,
                        IntervalCount = detail.TrialIntervalCount ?? 1
                    }
                });
            }

            // Ciclo regular (siempre debería existir a menos que la api de paypal cambie)
            if (detail.RegularFixedPrice > 0 && detail.RegularIntervalUnit != null)
            {
                billingCycles.Add(new CatalogPlanBillingCycleDto
                {
                    TenureType = "REGULAR",
                    TotalCycles = detail.RegularTotalCycles,
                    Sequence = detail.TrialFixedPrice.HasValue ? 2 : 1,
                    PricingScheme = new CatalogPlanPricingSchemeDto
                    {
                        FixedPrice = new PlanMoneyDto
                        {
                            Value = detail.RegularFixedPrice.ToString("F2", CultureInfo.InvariantCulture),
                            CurrencyCode = detail.CurrencyCode ?? "EUR"
                        }
                    },
                    Frequency = new CatalogPlanFrequencyDto
                    {
                        IntervalUnit = detail.RegularIntervalUnit,
                        IntervalCount = detail.RegularIntervalCount 
                    }
                });
            }

            return new PlanPaypalDto
            {
                Id = detail.PaypalPlanId,
                productId = detail.ProductId ?? string.Empty,
                Name = detail.Name ?? "Sin nombre",
                Description = detail.Description ?? string.Empty,
                Status = detail.Status ?? "DESCONOCIDO",
                Usage_type = "LICENSED",
                Billing_cycles = billingCycles,
                Taxes = new CatalogPlanTaxesDto
                {
                    Percentage = (detail.TaxPercentage ?? 0).ToString("F2", CultureInfo.InvariantCulture),
                    Inclusive = detail.TaxInclusive ?? false
                },
                CurrencyCode = detail.CurrencyCode ?? "EUR"
            };

        }
        public static PlanDetails MapPayPalPlanToEntity(string planId, PlanDetailsDto planDetails)
        {
            var planDetail = new PlanDetails
            {
                Id = Guid.NewGuid().ToString(),
                PaypalPlanId = planId,
                ProductId = planDetails.ProductId,
                Name = planDetails.Name,
                Description = planDetails.Description,
                Status = planDetails.Status,


                AutoBillOutstanding = planDetails.PaymentPreferences?.AutoBillOutstanding ?? true,

                SetupFee = planDetails.PaymentPreferences?.SetupFee?.Value != null
          ? ParseDecimal(planDetails.PaymentPreferences.SetupFee.Value, CultureInfo.InvariantCulture)
          : 0,


                SetupFeeFailureAction = planDetails.PaymentPreferences?.SetupFeeFailureAction ?? "CONTINUE",


                PaymentFailureThreshold = planDetails.PaymentPreferences?.PaymentFailureThreshold ?? 3,

                TaxPercentage = planDetails.Taxes?.Percentage != null
          ? ParseDecimal(planDetails.Taxes.Percentage, CultureInfo.InvariantCulture)
          : 0,

                TaxInclusive = planDetails.Taxes?.Inclusive ?? false
            };

            // Manejo de ciclos de facturación:
            // - 2 o más ciclos: el primero es trial y el segundo el regular.
            // - 1 solo ciclo: es regular (no hay trial). Antes este caso caía en un
            //   else if con la misma condición del if, inalcanzable, y se accedía
            //   a BillingCycles[1] sin que existiera.
            if (planDetails.BillingCycles.Count > 1)
            {
                var trial = planDetails.BillingCycles[0];
                var regular = planDetails.BillingCycles[1];

                planDetail.TrialIntervalUnit = trial.Frequency.IntervalUnit;
                planDetail.TrialIntervalCount = trial.Frequency.IntervalCount;
                planDetail.TrialTotalCycles = trial.TotalCycles;
                planDetail.TrialFixedPrice = trial.PricingScheme.FixedPrice?.Value != null
                    ? ParseDecimal(trial.PricingScheme.FixedPrice.Value, CultureInfo.InvariantCulture)
                    : 0;
                planDetail.RegularIntervalUnit = regular.Frequency.IntervalUnit;
                planDetail.RegularIntervalCount = regular.Frequency.IntervalCount;
                planDetail.RegularTotalCycles = regular.TotalCycles;
                planDetail.RegularFixedPrice = regular.PricingScheme.FixedPrice?.Value != null
                    ? ParseDecimal(regular.PricingScheme.FixedPrice.Value, CultureInfo.InvariantCulture)
                    : 0;
                planDetail.CurrencyCode = trial.PricingScheme?.FixedPrice?.CurrencyCode
                    ?? regular.PricingScheme?.FixedPrice?.CurrencyCode
                    ?? string.Empty;
            }
            else if (planDetails.BillingCycles.Count == 1)
            {
                var regular = planDetails.BillingCycles[0];

                planDetail.RegularIntervalUnit = regular.Frequency.IntervalUnit;
                planDetail.RegularIntervalCount = regular.Frequency.IntervalCount;
                planDetail.RegularTotalCycles = regular.TotalCycles;
                planDetail.RegularFixedPrice = regular.PricingScheme.FixedPrice?.Value != null
                    ? ParseDecimal(regular.PricingScheme.FixedPrice.Value, CultureInfo.InvariantCulture)
                    : 0;
                planDetail.CurrencyCode = regular.PricingScheme?.FixedPrice?.CurrencyCode ?? string.Empty;
            }

            return planDetail;
        }

        /// <summary>
        /// Parsea importes de PayPal sin lanzar si el formato no es el esperado:
        /// un valor inválido se traduce a 0, igual que hacen los otros mappers.
        /// </summary>
        private static decimal ParseDecimal(string? value, IFormatProvider provider) =>
            decimal.TryParse(value, NumberStyles.Any, provider, out var result) ? result : 0;
    }
}
