using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MotoMobiNardo.Models;

// HTML number inputs submit a decimal point even when the page displays French amounts.
public sealed class MoneyBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var field = context.ModelName;
        var value = context.ValueProvider.GetValue(field);
        context.ModelState.SetModelValue(field, value);
        var text = value.FirstValue;
        if (text is null && field == nameof(Vente.Discount))
            context.Result = ModelBindingResult.Success(0m);
        else if (decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            && amount.Scale <= 2)
            context.Result = ModelBindingResult.Success(amount);
        else
            context.ModelState.AddModelError(field, "Saisissez un montant avec deux décimales maximum.");
        return Task.CompletedTask;
    }
}
