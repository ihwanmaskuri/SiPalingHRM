using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using OrangeHRM.Core;

namespace OrangeHRM.Api.Infrastructure;

/// <summary>BusinessRuleException -> HTTP 400 ProblemDetails.</summary>
public class BusinessRuleExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not BusinessRuleException ex) return;
        context.Result = new BadRequestObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Business rule violation",
            Detail = ex.Message,
        });
        context.ExceptionHandled = true;
    }
}
