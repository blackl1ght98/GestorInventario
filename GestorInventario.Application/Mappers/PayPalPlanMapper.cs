using System.Globalization;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static class PayPalPlanMapper
    {
        public static bool HasChanges(PlanDetails existingPlan, SubscriptionPlan planDto)
        {
            ArgumentNullException.ThrowIfNull(existingPlan);
            ArgumentNullException.ThrowIfNull(planDto);

            var trialCycle = GetTrialCycle(planDto);
            var regularCycle = GetRegularCycle(planDto);
            var currencyCode = GetCurrencyCode(planDto);

            if (existingPlan.Name != planDto.Name ||
                existingPlan.Description != planDto.Description ||
                existingPlan.Status != planDto.Status ||
                existingPlan.ProductId != planDto.ProductId)
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(currencyCode) && existingPlan.CurrencyCode != currencyCode)
                return true;

            // Ciclos de prueba
            if (existingPlan.TrialIntervalUnit != trialCycle?.Frequency?.IntervalUnit ||
                existingPlan.TrialIntervalCount != trialCycle?.Frequency?.IntervalCount ||
                existingPlan.TrialTotalCycles != trialCycle?.TotalCycles)
            {
                return true;
            }

            var trialPrice = ParseDecimal(trialCycle?.PricingScheme?.FixedPrice?.Value);
            if (trialPrice.HasValue && existingPlan.TrialFixedPrice != trialPrice.Value)
                return true;

            // Ciclos regulares
            if (regularCycle is not null)
            {
                if (existingPlan.RegularIntervalUnit != regularCycle.Frequency?.IntervalUnit ||
                    existingPlan.RegularIntervalCount != regularCycle.Frequency?.IntervalCount ||
                    existingPlan.RegularTotalCycles != regularCycle.TotalCycles)
                {
                    return true;
                }

                var regularPrice = ParseDecimal(regularCycle.PricingScheme?.FixedPrice?.Value);
                if (regularPrice.HasValue && existingPlan.RegularFixedPrice != regularPrice.Value)
                    return true;
            }

            // Preferencias de pago
            if (planDto.PaymentPreferences is not null)
            {
                if (existingPlan.AutoBillOutstanding != planDto.PaymentPreferences.AutoBillOutstanding ||
                    existingPlan.SetupFeeFailureAction != planDto.PaymentPreferences.SetupFeeFailureAction ||
                    existingPlan.PaymentFailureThreshold != planDto.PaymentPreferences.PaymentFailureThreshold)
                {
                    return true;
                }

                var setupFee = ParseDecimal(planDto.PaymentPreferences.SetupFee?.Value);
                if (setupFee.HasValue && existingPlan.SetupFee != setupFee.Value)
                    return true;
            }

            // Impuestos
            if (planDto.Taxes is not null)
            {
                if (existingPlan.TaxInclusive != planDto.Taxes.Inclusive)
                    return true;

                var taxPercentage = ParseDecimal(planDto.Taxes.Percentage);
                if (taxPercentage.HasValue && existingPlan.TaxPercentage != taxPercentage.Value)
                    return true;
            }

            return false;
        }

        public static void ApplyToExistingPlan(PlanDetails existingPlan, SubscriptionPlan planDto)
        {
            ArgumentNullException.ThrowIfNull(existingPlan);
            ArgumentNullException.ThrowIfNull(planDto);

            var trialCycle = GetTrialCycle(planDto);
            var regularCycle = GetRegularCycle(planDto);
            var currencyCode = GetCurrencyCode(planDto);

            existingPlan.Name = planDto.Name;
            existingPlan.Description = planDto.Description;
            existingPlan.Status = planDto.Status;
            existingPlan.ProductId = planDto.ProductId;

            if (!string.IsNullOrWhiteSpace(currencyCode))
                existingPlan.CurrencyCode = currencyCode;

            if (trialCycle is not null)
            {
                existingPlan.TrialIntervalUnit = trialCycle.Frequency?.IntervalUnit;
                existingPlan.TrialIntervalCount = trialCycle.Frequency?.IntervalCount;
                existingPlan.TrialTotalCycles = trialCycle.TotalCycles;

                var trialPrice = ParseDecimal(trialCycle.PricingScheme?.FixedPrice?.Value);
                if (trialPrice.HasValue)
                    existingPlan.TrialFixedPrice = trialPrice.Value;
            }

            if (regularCycle is not null)
            {
                existingPlan.RegularIntervalUnit = regularCycle.Frequency?.IntervalUnit;
                existingPlan.RegularIntervalCount = regularCycle.Frequency.IntervalCount;
                existingPlan.RegularTotalCycles = regularCycle.TotalCycles;

                var regularPrice = ParseDecimal(regularCycle.PricingScheme?.FixedPrice?.Value);
                if (regularPrice.HasValue)
                    existingPlan.RegularFixedPrice = regularPrice.Value;
            }

            if (planDto.PaymentPreferences is not null)
            {
                existingPlan.AutoBillOutstanding = planDto.PaymentPreferences.AutoBillOutstanding;
                existingPlan.SetupFeeFailureAction = planDto.PaymentPreferences.SetupFeeFailureAction;
                existingPlan.PaymentFailureThreshold = planDto.PaymentPreferences.PaymentFailureThreshold;

                var setupFee = ParseDecimal(planDto.PaymentPreferences.SetupFee?.Value);
                if (setupFee.HasValue)
                    existingPlan.SetupFee = setupFee.Value;
            }

            if (planDto.Taxes is not null)
            {
                existingPlan.TaxInclusive = planDto.Taxes.Inclusive;

                var taxPercentage = ParseDecimal(planDto.Taxes.Percentage);
                if (taxPercentage.HasValue)
                    existingPlan.TaxPercentage = taxPercentage.Value;
            }
        }

        private static CatalogPlanBillingCycleDto? GetTrialCycle(SubscriptionPlan planDto) =>
            planDto.BillingCycles?.FirstOrDefault(c =>
                string.Equals(c?.TenureType, "TRIAL", StringComparison.OrdinalIgnoreCase));

        private static CatalogPlanBillingCycleDto? GetRegularCycle(SubscriptionPlan planDto) =>
            planDto.BillingCycles?.FirstOrDefault(c =>
                string.Equals(c?.TenureType, "REGULAR", StringComparison.OrdinalIgnoreCase))
            ?? planDto.BillingCycles?.LastOrDefault();

        private static string? GetCurrencyCode(SubscriptionPlan planDto) =>
            planDto.BillingCycles?.FirstOrDefault()?.PricingScheme?.FixedPrice?.CurrencyCode;

        private static decimal? ParseDecimal(string? rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                return null;

            return decimal.TryParse(rawValue, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;
        }
    }