using Clips.Application.models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Clips.Api.Extensions;

public static class ApiResponseExtensions
{
    public static IActionResult ToActionResult(this ApiResponse result)
    {
        if (result.Success)
        {
            return new OkObjectResult(result);
        }

        return result.ErrorType switch
        {
            ApiErrorType.NotFound => new NotFoundObjectResult(result),
            ApiErrorType.Forbidden => new ObjectResult(result)
            {
                StatusCode = StatusCodes.Status403Forbidden
            },
            ApiErrorType.Unauthorized => new UnauthorizedObjectResult(result),
            ApiErrorType.Conflict => new ConflictObjectResult(result),
            ApiErrorType.TooManyRequests => new ObjectResult(result)
            {
                StatusCode = StatusCodes.Status429TooManyRequests
            },
            _ => new BadRequestObjectResult(result)
        };
    }
}
