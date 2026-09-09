using AuthMan.Contract.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AuthMan.Api.Filters;

public class ValidationFilterAttribute(ILogger<ValidationFilterAttribute> logger) : ActionFilterAttribute
{
    private readonly ILogger _logger = logger;

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.ModelState.IsValid) return;

        _logger.LogWarning("Invalid model state dictionary. {0}", context.ModelState);
        
        context.Result = new ObjectResult(ApiResponse.BadRequest("One or more validation errors occurred", GetModelStateErrors(context.ModelState).ToList()))
        {
            StatusCode = 400
        };
    }
    
    private static IEnumerable<string> GetModelStateErrors(ModelStateDictionary modelState)
    {
        return modelState.Keys.SelectMany(x => modelState[x]?.Errors.Select(e => e.ErrorMessage) ?? Array.Empty<string>());
    }
}