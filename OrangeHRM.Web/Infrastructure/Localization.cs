using OrangeHRM.Core.Services;

namespace OrangeHRM.Web.Infrastructure;

/// <summary>Menentukan bahasa per request dan memuat kamus terjemahan (ohrm_i18n_*) ke HttpContext.Items.</summary>
public class LanguageMiddleware(RequestDelegate next)
{
    public const string CookieName = "ohrm.lang";
    internal const string CodeKey = "i18n.code", DictKey = "i18n.dict";

    public async Task InvokeAsync(HttpContext context, ITranslationService translations)
    {
        var code = await translations.ResolveAsync(context.Request.Cookies[CookieName], context.Request.Headers.AcceptLanguage.ToString(), context.RequestAborted);
        context.Items[CodeKey] = code;
        context.Items[DictKey] = await translations.GetTranslationsAsync(code, context.RequestAborted);
        await next(context);
    }
}

/// <summary>Dipakai di view: <c>@T["Search"]</c> atau <c>@T["general.search"]</c>. Tanpa terjemahan → teks asli.</summary>
public class ViewTranslator(IHttpContextAccessor http)
{
    private IReadOnlyDictionary<string, string>? Dict => http.HttpContext?.Items[LanguageMiddleware.DictKey] as IReadOnlyDictionary<string, string>;

    public string this[string text] => Dict is { } d && d.TryGetValue(text, out var t) ? t : text;

    /// <summary>Kode bahasa OrangeHRM, mis. id_ID.</summary>
    public string Code => http.HttpContext?.Items[LanguageMiddleware.CodeKey] as string ?? TranslationService.DefaultLanguage;

    /// <summary>Nilai atribut html lang, mis. "id".</summary>
    public string HtmlLang => Code.Split('_')[0];
}
