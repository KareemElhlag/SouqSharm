using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Identity.Domain.Sessions;

namespace SouqSharm.Identity.Api.Security;

/// <summary>
/// Global MVC filter: a state-changing request (POST/PUT/PATCH/DELETE) that authenticates with our cookies must send
/// the CSRF token header. Bearer (mobile) requests and anonymous requests without our cookies are not affected.
/// SameSite=Strict already blocks most cross-site requests; this closes the rest (old browsers, same-site subdomains).
/// </summary>
internal sealed class CsrfFilter : IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
        {
            return;
        }

        if (AuthCookies.IsCookieAuthenticated(request) && !AuthCookies.HasValidCsrfToken(request))
        {
            context.Result = ApiControllerBase.Failure(SessionErrors.CsrfTokenInvalid);
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
