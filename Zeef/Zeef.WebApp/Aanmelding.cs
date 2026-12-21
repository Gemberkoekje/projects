using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Zeef.WebApp;

/// <summary>
/// Zeef's one password (DESIGN.md 2, "Users"): checked in constant time, then remembered on the
/// device for a year in a sliding cookie.
/// </summary>
public static class Aanmelding
{
    /// <summary>How long a device stays signed in without using Zeef.</summary>
    public static readonly TimeSpan Geldigheid = TimeSpan.FromDays(365);

    /// <summary>The rate-limit policy of the sign-in page.</summary>
    public const string RateLimitPolicy = "aanmelden";

    /// <summary>Whether a typed password is the configured one.</summary>
    /// <param name="ingevuld">What was typed.</param>
    /// <param name="ingesteld">The password from <c>Auth:Password</c>.</param>
    /// <returns>True when they match.</returns>
    public static bool Klopt(string ingevuld, string ingesteld)
    {
        ArgumentNullException.ThrowIfNull(ingevuld);
        ArgumentException.ThrowIfNullOrEmpty(ingesteld);

        // Hash first, so both sides have the same length and the comparison leaks nothing.
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(ingevuld)),
            SHA256.HashData(Encoding.UTF8.GetBytes(ingesteld)));
    }

    /// <summary>The signed-in identity: there is only one user.</summary>
    /// <returns>A principal for the cookie.</returns>
    public static ClaimsPrincipal Principal()
        => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "zeef")], CookieAuthenticationDefaults.AuthenticationScheme));
}
