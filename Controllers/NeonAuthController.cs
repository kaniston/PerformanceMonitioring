using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Services.Neon;

namespace PerformanceMonitoring.Controllers;

[ApiController]
[AllowAnonymous]
[Route("neon-auth/{**path}")]
public sealed class NeonAuthController(
    IHttpClientFactory httpClientFactory,
    NeonAuthConfiguration authConfiguration,
    ILogger<NeonAuthController> logger) : ControllerBase
{
    private static readonly HashSet<string> AllowedGetRoutes = new(StringComparer.Ordinal)
    {
        "get-session"
    };

    private static readonly HashSet<string> AllowedPostRoutes = new(StringComparer.Ordinal)
    {
        "sign-in/email",
        "sign-up/email",
        "sign-out"
    };

    [AcceptVerbs("GET", "POST")]
    public async Task Proxy(string? path, CancellationToken cancellationToken)
    {
        var route = path?.Trim('/');
        var routeAllowed = route is not null &&
            (HttpMethods.IsGet(Request.Method) && AllowedGetRoutes.Contains(route) ||
             HttpMethods.IsPost(Request.Method) && AllowedPostRoutes.Contains(route));
        if (!routeAllowed)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        using var request = new HttpRequestMessage(
            new HttpMethod(Request.Method),
            new Uri($"{authConfiguration.BaseUrl.TrimEnd('/')}/{route}{Request.QueryString}"));

        if (HttpMethods.IsPost(Request.Method))
        {
            request.Content = new StreamContent(Request.Body);
            if (!string.IsNullOrWhiteSpace(Request.ContentType))
            {
                request.Content.Headers.TryAddWithoutValidation("Content-Type", Request.ContentType);
            }
        }

        CopyRequestHeader("Origin", request);
        CopyRequestHeader("Accept", request);
        CopyRequestHeader("Cookie", request);
        CopyRequestHeader("User-Agent", request);

        try
        {
            using var upstream = await httpClientFactory
                .CreateClient("NeonAuthApi")
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            Response.StatusCode = (int)upstream.StatusCode;
            CopyResponseHeaders(upstream);
            if (upstream.Content is not null)
            {
                await upstream.Content.CopyToAsync(Response.Body, cancellationToken);
            }
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "The Neon Auth proxy could not reach the service for {Route}.", route);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await Response.WriteAsync("The authentication service is temporarily unavailable.", cancellationToken);
        }
    }

    private void CopyRequestHeader(string name, HttpRequestMessage request)
    {
        if (Request.Headers.TryGetValue(name, out var value))
        {
            request.Headers.TryAddWithoutValidation(name, value.ToArray());
        }
    }

    private void CopyResponseHeaders(HttpResponseMessage upstream)
    {
        foreach (var header in upstream.Headers)
        {
            if (header.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var cookie in header.Value)
                {
                    Response.Headers.Append("Set-Cookie", RewriteCookie(cookie, Request.IsHttps));
                }
            }
            else
            {
                Response.Headers[header.Key] = header.Value.ToArray();
            }
        }

        foreach (var header in upstream.Content.Headers)
        {
            if (header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Response.Headers[header.Key] = header.Value.ToArray();
        }
    }

    /// <summary>
    /// Makes the upstream session cookie first-party for this application and guarantees
    /// the protective flags an authentication cookie needs. <c>Secure</c> is only added
    /// over HTTPS so local http development keeps working.
    /// </summary>
    private static string RewriteCookie(string cookie, bool isHttps)
    {
        var rewritten = Regex.Replace(cookie, @";\s*Domain=[^;]*", "", RegexOptions.IgnoreCase);
        rewritten = Regex.Replace(rewritten, @";\s*Path=[^;]*", "; Path=/", RegexOptions.IgnoreCase);
        if (!rewritten.Contains("Path=", StringComparison.OrdinalIgnoreCase))
        {
            rewritten = $"{rewritten}; Path=/";
        }

        if (!rewritten.Contains("HttpOnly", StringComparison.OrdinalIgnoreCase))
        {
            rewritten = $"{rewritten}; HttpOnly";
        }

        if (!rewritten.Contains("SameSite", StringComparison.OrdinalIgnoreCase))
        {
            rewritten = $"{rewritten}; SameSite=Lax";
        }

        if (isHttps && !rewritten.Contains("Secure", StringComparison.OrdinalIgnoreCase))
        {
            rewritten = $"{rewritten}; Secure";
        }

        return rewritten;
    }
}
