using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace StandFast.Ui.Common;

/// <summary>
/// The one place identity is read out of a principal, used by both the request-scoped current user and the components that hold a circuit's
/// authentication state. Inbound claim mapping is switched off on the OpenID Connect handler, so claims arrive under their standard OIDC names
/// rather than the legacy SOAP URIs.
/// </summary>
public static class UserClaims
{
    /// <summary>Marks the claims StandFast adds to the session itself, which are never shown as identity claims.</summary>
    private const string SessionClaimPrefix = "standfast:";

    /// <summary>The provider's access token, kept in the encrypted session cookie only so the profile page can ask the provider for the user's current details.</summary>
    public const string AccessTokenType = $"{SessionClaimPrefix}access_token";

    public const string AccessTokenExpiresType = $"{SessionClaimPrefix}access_token_expires";

    public const string SignedInType = $"{SessionClaimPrefix}signed_in";

    /// <summary>The standard OpenID Connect claim holding the address of the user's profile picture.</summary>
    public const string PictureType = "picture";

    /// <summary>The provider's stable subject identifier: what audit records are attributed to and what per-user settings are keyed by.</summary>
    public static string? UserId(this ClaimsPrincipal? principal) => principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);

    public static string? DisplayName(this ClaimsPrincipal? principal) => principal?.FindFirstValue(JwtRegisteredClaimNames.Name) ?? principal?.Identity?.Name;

    public static string? Email(this ClaimsPrincipal? principal) => principal?.FindFirstValue(JwtRegisteredClaimNames.Email);

    public static string? Picture(this ClaimsPrincipal? principal) => principal?.FindFirstValue(PictureType) is { Length: > 0 } picture ? picture : null;

    public static string? AccessToken(this ClaimsPrincipal? principal) => principal?.FindFirstValue(AccessTokenType);

    public static DateTimeOffset? AccessTokenExpiresUtc(this ClaimsPrincipal? principal) => principal.FindMoment(AccessTokenExpiresType);

    public static DateTimeOffset? SignedInUtc(this ClaimsPrincipal? principal) => principal.FindMoment(SignedInType);

    /// <summary>The claims the identity provider issued, leaving out the ones StandFast adds to the session.</summary>
    public static IEnumerable<Claim> IdentityClaims(this ClaimsPrincipal? principal) =>
        principal?.Claims.Where(claim => !claim.Type.StartsWith(SessionClaimPrefix, StringComparison.Ordinal)) ?? [];

    /// <summary>A moment written into the session, stored as round-trip text so it reads back exactly.</summary>
    public static Claim MomentClaim(string type, DateTimeOffset moment) => new(type, moment.ToString("O", CultureInfo.InvariantCulture));

    private static DateTimeOffset? FindMoment(this ClaimsPrincipal? principal, string type) =>
        DateTimeOffset.TryParse(principal?.FindFirstValue(type), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset moment) ? moment : null;
}
