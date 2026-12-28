using Microsoft.AspNetCore.Mvc.Rendering;
using System.Linq.Expressions;

namespace GestorInventario.Extensions
{
    public static class SelectListExtensions
    {
        public static IEnumerable<SelectListItem> ToSelectList<T, TValue>(this IEnumerable<T> items,
            Expression<Func<T, TValue>> valueSelector,
            Expression<Func<T, string>> textSelector,  
            TValue? selectedValue = default,
            string? placeholder = "Seleccione una opción...")
        {
            var compiledValue = valueSelector.Compile();
            var compiledText = textSelector.Compile();
            var selectList = items.Select(item => new SelectListItem
            {
                Value = compiledValue(item)?.ToString() ?? string.Empty,
                Text = compiledText(item) ?? string.Empty,
                Selected = EqualityComparer<TValue>.Default.Equals(compiledValue(item), selectedValue),
            }).ToList();
            if (!string.IsNullOrEmpty(placeholder))
            {
                selectList.Insert(0, new SelectListItem
                {
                    Value = "",
                    Text = placeholder,
                    Disabled = true,
                    Selected = selectedValue == null,
                });
            }

            return selectList;
        }
    }
}