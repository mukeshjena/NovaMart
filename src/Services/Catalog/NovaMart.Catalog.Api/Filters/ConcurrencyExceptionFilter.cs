using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Api.Filters;

// EXCEPTION FILTER: handles exceptions thrown by MVC actions only.
public sealed class ConcurrencyExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not ConcurrencyConflictException ex) return; // let others bubble up

        context.Result = new ConflictObjectResult(new ProblemDetails { Status = 409, Title = "Conflict", Detail = ex.Message });
        context.ExceptionHandled = true;
    }
}
