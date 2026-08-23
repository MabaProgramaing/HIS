using GreenLand.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Extensions;

public static class ResultExtensions
{
    public static IActionResult ToActionResult(this Result result, ControllerBase controller) =>
        result.IsSuccess ? controller.NoContent() : Problem(result, controller);

    public static IActionResult ToActionResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess ? controller.Ok(result.Value) : Problem(result, controller);

    private static IActionResult Problem(Result result, ControllerBase controller)
    {
        var error = result.FirstError;

        var statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest
        };

        return controller.Problem(
            title: error.Code,
            detail: error.Message,
            statusCode: statusCode,
            extensions: result.Errors.Count > 1
                ? new Dictionary<string, object?> { ["errors"] = result.Errors }
                : null);
    }
}
