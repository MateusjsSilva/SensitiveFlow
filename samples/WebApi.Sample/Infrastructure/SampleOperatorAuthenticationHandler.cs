using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace WebApi.Sample.Infrastructure;

internal sealed class SampleOperatorAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "SampleOperator";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        const string bearerPrefix = "Bearer ";
        var key = configuration["SampleOperator:Key"];
        var authorization = Request.Headers.Authorization;
        if (string.IsNullOrWhiteSpace(key) || authorization.Count != 1 ||
            authorization[0] is not { } header || !header.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var supplied = SHA256.HashData(Encoding.UTF8.GetBytes(header[bearerPrefix.Length..]));
        if (!CryptographicOperations.FixedTimeEquals(expected, supplied))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid operator credentials."));
        }

        var identity = new ClaimsIdentity(
            [new(ClaimTypes.NameIdentifier, "sample-operator"), new(ClaimTypes.Role, "Admin")],
            SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
