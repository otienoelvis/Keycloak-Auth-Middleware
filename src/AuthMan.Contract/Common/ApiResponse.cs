namespace AuthMan.Contract.Common;

public class ApiResponse
{
    public required string StatusCode { get; set; }
    public required string Message { get; set; }
    public List<string>? Errors { get; set; }
    public bool Success => StatusCode is "200" or "210";

    public ApiResponse()
    {
    }

    public ApiResponse(string code, string message, List<string>? errors = null)
    {
        StatusCode = code;
        Message = message;
        Errors = errors ?? [];
    }

    public static ApiResponse Successful(string message = "Operation successful")
    {
        return new ApiResponse
        {
            StatusCode = "200",
            Message = message
        };
    }

    public static ApiResponse Fail(string code, string message, List<string>? errors = null)
    {
        return new ApiResponse
        {
            StatusCode = code,
            Message = message,
            Errors = errors
        };
    }

    public static ApiResponse BadRequest(string message = "Bad Request", List<string>? errors = null)
    {
        return new ApiResponse
        {
            StatusCode = "400",
            Message = message,
            Errors = errors
        };
    }

    public static ApiResponse NotFound(string message = "Resource not found")
    {
        return new ApiResponse
        {
            StatusCode = "404",
            Message = message
        };
    }

    public static ApiResponse PartialSuccess(string message, List<string> errors)
    {
        return new ApiResponse
        {
            StatusCode = "206",
            Message = message,
            Errors = errors
        };
    }

    public static ApiResponse Unauthorized(string message = "Unauthorized access", List<string>? errors = null)
    {
        return new ApiResponse
        {
            StatusCode = "401",
            Message = message,
            Errors = errors
        };
    }

    public static ApiResponse Forbidden(string message = "Access forbidden", List<string>? errors = null)
    {
        return new ApiResponse
        {
            StatusCode = "403",
            Message = message,
            Errors = errors
        };
    }

    public static ApiResponse InternalServerError(string message = "Internal server error", List<string>? errors = null)
    {
        return new ApiResponse
        {
            StatusCode = "500",
            Message = message,
            Errors = errors
        };
    }
}

public class ApiResponse<T> : ApiResponse
{
    public T? Result { get; set; }

    public ApiResponse()
    {
    }

    public ApiResponse(string code, string message, T result, List<string>? errors = null)
    {
        StatusCode = code;
        Message = message;
        Result = result;
        Errors = errors ?? new List<string>();
    }

    public static ApiResponse<T> Successful(T data, string message = "Operation successful")
    {
        return new ApiResponse<T>
        {
            StatusCode = "200",
            Message = message,
            Result = data
        };
    }

    public new static ApiResponse<T> Fail(string code, string message, List<string>? errors = null)
    {
        return new ApiResponse<T>
        {
            StatusCode = code,
            Message = message,
            Result = default,
            Errors = errors
        };
    }

    public new static ApiResponse<T> Forbidden(string message, List<string>? errors = null)
    {
        return new ApiResponse<T>
        {
            StatusCode = "403",
            Message = message,
            Result = default,
            Errors = errors
        };
    }

    public static ApiResponse<T> PartialSuccess(T data, string message, List<string>? errors)
    {
        if (errors == null || !errors.Any())
            return Successful(data, message);

        return new ApiResponse<T>
        {
            StatusCode = "206",
            Message = message,
            Result = data,
            Errors = errors
        };
    }

    public new static ApiResponse<T> BadRequest(string message = "Bad Request", List<string>? errors = null)
    {
        return Fail("400", message, errors);
    }

    public new static ApiResponse<T> NotFound(string message = "Resource not found")
    {
        return Fail("404", message);
    }
}
