using System.Globalization;
using MudBlazor;

namespace StandFast.Ui.Common;

/// <summary>Wording for the profile page, including a readable name for each standard OpenID Connect claim the identity provider may send.</summary>
public static class ProfileLabels
{
    public const string Profile = "Profile";
    public const string ProfileIcon = Icons.Material.Filled.Person;

    /// <summary>The standard claims of OpenID Connect Core 1.0, section 5.1, plus the ID token's sign-in time. Any other claim is shown under its own name.</summary>
    private static readonly IReadOnlyDictionary<string, string> ClaimNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["sub"] = "User ID",
        ["name"] = "Name",
        ["given_name"] = "Given name",
        ["family_name"] = "Family name",
        ["middle_name"] = "Middle name",
        ["nickname"] = "Nickname",
        ["preferred_username"] = "Preferred username",
        ["profile"] = "Profile page",
        [UserClaims.PictureType] = "Picture",
        ["website"] = "Website",
        ["email"] = "Email",
        ["email_verified"] = "Email verified",
        ["gender"] = "Gender",
        ["birthdate"] = "Birthdate",
        ["zoneinfo"] = "Time zone",
        ["locale"] = "Locale",
        ["phone_number"] = "Phone number",
        ["phone_number_verified"] = "Phone number verified",
        ["address"] = "Address",
        ["updated_at"] = "Profile last updated",
        ["auth_time"] = "Signed in at the provider",
    };

    /// <summary>Claims whose value is a count of seconds since 1 January 1970 UTC, which are shown as a date and time instead.</summary>
    private static readonly IReadOnlySet<string> EpochSecondClaims = new HashSet<string>(StringComparer.Ordinal) { "updated_at", "auth_time" };

    public static string ClaimName(string claimType) => ClaimNames.GetValueOrDefault(claimType, claimType);

    public static string ClaimValue(string claimType, string value, TimeZoneInfo timeZone) =>
        EpochSecondClaims.Contains(claimType) && long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds)
            ? ((DateTimeOffset?)DateTimeOffset.FromUnixTimeSeconds(seconds)).ToLocalDisplay(timeZone)
            : value;
}
