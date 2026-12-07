using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SIMS.Web.Localization;

public sealed class UiValidationFilter : IResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ViewResult view || view.ViewData is null || !UiText.IsVietnamese)
            return;

        foreach (var field in view.ViewData.ModelState.Values)
        {
            for (var index = 0; index < field.Errors.Count; index++)
            {
                var error = field.Errors[index];
                var translated = UiText.Message(error.ErrorMessage);
                if (translated != error.ErrorMessage)
                    field.Errors[index] = new ModelError(translated);
            }
        }
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
