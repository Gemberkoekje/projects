using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;

namespace GemberFit.Api.Auth;

/// <summary>
/// The one device token (config <c>Auth:DeviceToken</c>) the phone sends as a bearer header. Only
/// its hash is kept, and comparing hashes in fixed time leaks neither the token nor its length.
/// </summary>
public sealed class DeviceToken
{
    /// <summary>The shortest token accepted: a long random value, never a word.</summary>
    public const int MinimumLength = 32;

    private readonly byte[] hash;

    private DeviceToken(byte[] hash) => this.hash = hash;

    /// <summary>Reads the token from config, refusing to start without a long enough one.</summary>
    /// <param name="configuration">The app's configuration.</param>
    /// <returns>The token.</returns>
    /// <exception cref="InvalidOperationException">When <c>Auth:DeviceToken</c> is missing or too short.</exception>
    public static DeviceToken FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var token = configuration["Auth:DeviceToken"];
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Auth:DeviceToken is not set.");
        }

        if (token.Trim().Length < MinimumLength)
        {
            throw new InvalidOperationException($"Auth:DeviceToken must be at least {MinimumLength} characters long.");
        }

        return new DeviceToken(Hash(token.Trim()));
    }

    /// <summary>Whether the presented token is the device token.</summary>
    /// <param name="presented">The token from the request.</param>
    /// <returns>True when it is the device token.</returns>
    public bool Matches(string presented)
        => CryptographicOperations.FixedTimeEquals(hash, Hash(presented ?? string.Empty));

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
