using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using OrangeHRM.Core;

namespace OrangeHRM.Web.Infrastructure;

/// <summary>
/// BusinessRuleException yang tidak ditangani di controller ditampilkan sebagai pesan error
/// (TempData) lalu user dikembalikan ke halaman sebelumnya, bukan halaman error 500.
/// </summary>
public class BusinessRuleExceptionFilter(ITempDataDictionaryFactory tempDataFactory) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not BusinessRuleException ex) return;

        var tempData = tempDataFactory.GetTempData(context.HttpContext);
        tempData[Alerts.Error] = ex.Message;

        var referer = context.HttpContext.Request.Headers.Referer.ToString();
        var local = Uri.TryCreate(referer, UriKind.Absolute, out var uri) &&
                    string.Equals(uri.Host, context.HttpContext.Request.Host.Host, StringComparison.OrdinalIgnoreCase)
            ? uri.PathAndQuery
            : "/";
        context.Result = new LocalRedirectResult(local);
        context.ExceptionHandled = true;
    }
}

public static class Alerts
{
    public const string Success = "AlertSuccess";
    public const string Error = "AlertError";
}
