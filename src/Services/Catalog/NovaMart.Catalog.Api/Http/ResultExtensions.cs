using Microsoft.AspNetCore.Mvc;
using NovaMart.SharedKernel;
using Error = NovaMart.SharedKernel.Error; // HotChocolate also has an Error type

namespace NovaMart.Catalog.Api.Http;

// DRY (Don't Repeat Yourself): the error-to-status-code rule lives in one place.
public static class ResultExtensions
{
    public static ObjectResult Problem(this ControllerBase controller, Error error) =>
        controller.Problem(
            detail: error.Message,
            statusCode: error.Type switch
            {
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            });
}
