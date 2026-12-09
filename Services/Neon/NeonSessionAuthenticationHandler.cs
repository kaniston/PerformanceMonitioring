using System.Security.Claims;
using System.Text.Json;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace PerformanceMonitoring.Services.Neon;

public sealed class NeonSessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IHttpClientFactory httpClientFactory,
    NeonAuthConfiguration authConfiguration)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "NeonSession";
    public const string SessionCookieName = "__Secure-neon-auth.session_token";

    private bool _authServiceUnavailable;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(SessionCookieName, out var sessionToken) ||
            string.IsNullOrWhiteSpace(sessionToken))
        {
            return AuthenticateResult.NoResult();
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                new Uri($"{authConfiguration.BaseUrl.TrimEnd('/')}/get-session"));
            request.Headers.TryAddWithoutValidation("Cookie", $"{SessionCookieName}={sessionToken}");

            using var response = await httpClientFactory
                .CreateClient("NeonAuthApi")
                .SendAsync(request, Context.RequestAborted);

            if (!response.IsSuccessStatusCode)
            {
                _authServiceUnavailable = (int)response.StatusCode >= 500;
                Logger.LogWarning(
                    "Neon Auth session validation returned HTTP {StatusCode}.",
                    (int)response.StatusCode);
                return AuthenticateResult.NoResult();
            }

            await using var responseStream = await response.Content.ReadAsStreamAsync(Context.RequestAborted);
            using var document = await JsonDocument.ParseAsync(
                responseStream,
                cancellationToken: Context.RequestAborted);

            var user = document.RootElement;
            if (user.ValueKind != JsonValueKind.Object)
            {
                return AuthenticateResult.NoResult();
            }

            if (user.TryGetProperty("data", out var data))
            {
                if (data.ValueKind != JsonValueKind.Object)
                {
                    return AuthenticateResult.NoResult();
                }

                user = data;
            }

            if (!user.TryGetProperty("user", out var userData) ||
                userData.ValueKind != JsonValueKind.Object ||
                !userData.TryGetProperty("id", out var idElement) ||
                idElement.ValueKind != JsonValueKind.String)
            {
                return AuthenticateResult.NoResult();
            }

            var userId = idElement.GetString();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return AuthenticateResult.NoResult();
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId)
            };

            if (userData.TryGetProperty("email", out var emailElement) &&
                emailElement.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(emailElement.GetString()))
            {
                var email = emailElement.GetString()!;
                claims.Add(new Claim(ClaimTypes.Email, email));
                claims.Add(new Claim(ClaimTypes.Name, email));
            }
            else if (userData.TryGetProperty("name", out var nameElement) &&
                     nameElement.ValueKind == JsonValueKind.String &&
                     !string.IsNullOrWhiteSpace(nameElement.GetString()))
            {
                claims.Add(new Claim(ClaimTypes.Name, nameElement.GetString()!));
            }

            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return AuthenticateResult.Success(ticket);
        }
        catch (HttpRequestException exception)
        {
            _authServiceUnavailable = true;
            Logger.LogError(exception, "Neon Auth session validation could not reach the service.");
            return AuthenticateResult.NoResult();
        }
        catch (TaskCanceledException exception) when (!Context.RequestAborted.IsCancellationRequested)
        {
            _authServiceUnavailable = true;
            Logger.LogError(exception, "Neon Auth session validation timed out.");
            return AuthenticateResult.NoResult();
        }
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (_authServiceUnavailable)
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            Response.ContentType = "text/plain; charset=utf-8";
            return Response.WriteAsync(
                "The authentication service is temporarily unavailable.",
                Context.RequestAborted);
        }

        var returnUrl = $"{Request.PathBase}{Request.Path}{Request.QueryString}";
        var loginUrl = $"/Account/Login?returnUrl={Uri.EscapeDataString(returnUrl)}";
        Response.Redirect(loginUrl);
        return Task.CompletedTask;
    }
}
