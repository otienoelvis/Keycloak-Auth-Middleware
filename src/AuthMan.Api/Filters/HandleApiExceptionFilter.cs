using AuthMan.Contract.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AuthMan.Api.Filters;

public class HandleApiExceptionFilter(ILogger<HandleApiExceptionFilter> logger, IWebHostEnvironment hostingEnvironment)
    : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        var exception = context.Exception;
        List<string> errors = new();

        switch (exception)
        {
            // case TokenExpiredException tokenExpiredException:
            //     errors.Add("Token is expired");
            //     break;
            
            case  FluentValidation.ValidationException validationException:
                errors = validationException.Errors
                    .Select(error => $"{error.PropertyName}: {error.ErrorMessage}")
                    .ToList();
                break;

            // Upstream service calls (e.g. Keycloak admin API) throw
            // HttpRequestException from response.EnsureSuccessStatusCode()
            // when the upstream answers 4xx/5xx.
            case HttpRequestException httpRequestException:
                errors.Add("An upstream service call failed. Please try again later.");
                break;

            default:
                errors.Add(exception.Message);
                break;
        }
        
        logger.LogError("Exception: {Exception}, Message: {Message}, Errors: {Errors}",
            exception, exception.Message, string.Join("; ", errors));

        if (hostingEnvironment.IsProduction())
        {
            context.Result = new BadRequestObjectResult(new ApiResponse()
            {
                StatusCode = ApiStatusCode.BADREQUEST,
                Message = context.Exception.Message,
                // Errors = errors
            });
        }
        
        context.Result = new BadRequestObjectResult(new ApiResponse()
        {
            StatusCode = ApiStatusCode.BADREQUEST,
            Message = context.Exception.Message,
            // Errors = errors
        });

        context.ExceptionHandled = true;
    }
}