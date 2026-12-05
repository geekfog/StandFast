using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace StandFast.Ui.Services;

/// <summary>What the identity provider currently says about the user, with where it was asked, or why it could not be asked.</summary>
/// <param name="Claims">Each top-level value of the provider's user info response, by its claim name, in the order the provider sent them.</param>
public sealed record ProviderProfile(string? Issuer, string? UserInfoEndpoint, IReadOnlyList<KeyValuePair<string, string>> Claims, string? Problem);

/// <summary>
/// Asks the identity provider for the signed-in user's current details. The user info endpoint is never configured: it is read from the provider's
/// discovery document, which the OpenID Connect handler's configuration manager fetches from <c>{Authority}/.well-known/openid-configuration</c> and refreshes.
/// </summary>
public sealed class IdentityProviderProfile(HttpClient httpClient, IOptionsMonitor<OpenIdConnectOptions> oidcOptions, ILogger<IdentityProviderProfile> logger)
{
    /// <summary>The authorization scheme an OAuth 2.0 access token is sent under (RFC 6750).</summary>
    private const string BearerScheme = "Bearer";

    public const string SignInAgainProblem = "Sign out and sign in again to see what the identity provider currently holds for you.";
    public const string NoEndpointProblem = "The identity provider does not publish a user info endpoint.";
    public const string UnreachableProblem = "The identity provider could not be reached. Try again later.";

    public async Task<ProviderProfile> GetAsync(string? accessToken, CancellationToken cancellationToken = default)
    {
        OpenIdConnectConfiguration configuration;
        try
        {
            configuration = await oidcOptions.Get(OpenIdConnectDefaults.AuthenticationScheme).ConfigurationManager!.GetConfigurationAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The identity provider's discovery document could not be read.");
            return new ProviderProfile(null, null, [], UnreachableProblem);
        }

        string? endpoint = string.IsNullOrWhiteSpace(configuration.UserInfoEndpoint) ? null : configuration.UserInfoEndpoint;
        if (endpoint is null || string.IsNullOrWhiteSpace(accessToken))
        {
            return new ProviderProfile(configuration.Issuer, endpoint, [], endpoint is null ? NoEndpointProblem : SignInAgainProblem);
        }

        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, accessToken);
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return new ProviderProfile(configuration.Issuer, endpoint, [], SignInAgainProblem);
            }

            response.EnsureSuccessStatusCode();
            using JsonDocument document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            KeyValuePair<string, string>[] claims = [.. document.RootElement.EnumerateObject().Select(property => KeyValuePair.Create(property.Name, ToText(property.Value)))];

            return new ProviderProfile(configuration.Issuer, endpoint, claims, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException)
        {
            logger.LogWarning(exception, "The identity provider's user info endpoint {UserInfoEndpoint} could not be read.", endpoint);
            return new ProviderProfile(configuration.Issuer, endpoint, [], UnreachableProblem);
        }
    }

    /// <summary>A value as one line of text: strings as they are, a list as its items joined, and anything nested as its JSON.</summary>
    private static string ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Array => string.Join(", ", value.EnumerateArray().Select(ToText)),
        JsonValueKind.Null => string.Empty,
        _ => value.GetRawText(),
    };
}
