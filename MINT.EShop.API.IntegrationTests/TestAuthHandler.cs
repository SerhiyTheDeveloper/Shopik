using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace MINT.EShop.API.IntegrationTests;

public class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string HeaderName = "X-Test-Auth";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Без заголовка запит вважається анонімним → [Authorize] поверне 401
        if (!Request.Headers.ContainsKey(HeaderName))
            return Task.FromResult(AuthenticateResult.NoResult());

        // Ті самі claims, які читає BaseController
        var claims = new[]
        {
            new Claim("id", ShopikApiFactory.UserId.ToString()),
            new Claim("ClientAccountId", ShopikApiFactory.ClientAccountId.ToString()),
            new Claim(ClaimTypes.Role, "Client")
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
