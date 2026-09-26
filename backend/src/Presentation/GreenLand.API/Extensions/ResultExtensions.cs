using GreenLand.Application.Common.Behaviors;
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
            // An export past its row cap is "too big", not "wrong": the client should narrow, not fix.
            _ when error.Code == ExportLimits.TooLargeCode => StatusCodes.Status413PayloadTooLarge,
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
