using Claims.Api.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Claims.Api.Http;

/// <summary>Maps use-case results to HTTP: success → 2xx, <see cref="Error"/> → RFC 9457 problem details.</summary>
public static class ResultExtensions
{
    public static ActionResult<T> ToActionResult<T>(this ControllerBase controller, Result<T> result, Func<T, ActionResult>? onSuccess = null)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsSuccess) return controller.ToProblem(result.Error!);
        return onSuccess is null ? controller.Ok(result.Value) : onSuccess(result.Value);
    }

    public static ActionResult ToProblem(this ControllerBase controller, Error error)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(error);
        var factory = controller.ProblemDetailsFactory;
        var status = StatusFor(error.Type);

        ProblemDetails problem;
        if (error.Fields is { Count: > 0 } fields)
        {
            var modelState = new ModelStateDictionary();
            foreach (var (field, messages) in fields)
            {
                foreach (var message in messages) modelState.AddModelError(field, message);
            }
            problem = factory.CreateValidationProblemDetails(controller.HttpContext, modelState, status, detail: error.Message);
        }
        else
        {
            problem = factory.CreateProblemDetails(controller.HttpContext, status, TitleFor(error.Type), detail: error.Message);
        }

        problem.Extensions["code"] = error.Code;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    private static int StatusFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorType.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
        _ => StatusCodes.Status500InternalServerError,
    };

    private static string TitleFor(ErrorType type) => type switch
    {
        ErrorType.Unauthorized => "Not signed in",
        ErrorType.Forbidden => "Not allowed",
        ErrorType.NotFound => "Not found",
        ErrorType.Conflict => "Not possible right now",
        ErrorType.PreconditionFailed => "Changed by someone else",
        ErrorType.PreconditionRequired => "Version required",
        _ => "Request failed",
    };
}
