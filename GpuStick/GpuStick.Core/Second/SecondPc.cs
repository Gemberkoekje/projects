namespace GpuStick.Core.Second;

/// <summary>The second PC, which can run tests for this one: where it is, and how to get in.</summary>
public sealed record SecondPc
{
    /// <summary>
    /// The name under which its key is in the known_hosts file. Not its address, because that can change. The key says
    /// whether it is the right PC.
    /// </summary>
    public const string KnownAs = "second-pc";

    /// <summary>Its name or address in the network. A name is better: the router may give it another address.</summary>
    public required string Address { get; init; }

    /// <summary>The account for the tests, without administrator rights.</summary>
    public required string Account { get; init; }

    /// <summary>The path of the private key on this PC that opens the account.</summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gives the arguments for ssh.exe. It only uses this key and never asks anything, and it refuses a PC that doesn't have the
    /// key from <paramref name="knownHosts" />. The user's own settings for ssh don't count.
    /// </summary>
    /// <param name="knownHosts">The path of the file with the key of the second PC.</param>
    /// <param name="command">What to run there. Its command prompt reads it.</param>
    /// <returns>The arguments.</returns>
    public IReadOnlyList<string> Ssh(string knownHosts, string command) =>
    [
        "-T",
        "-F", "none",
        "-i", Key,
        "-l", Account,
        "-o", "IdentitiesOnly=yes",
        "-o", "BatchMode=yes",
        "-o", "ConnectTimeout=5",
        "-o", "StrictHostKeyChecking=yes",
        "-o", $"HostKeyAlias={KnownAs}",
        "-o", $"UserKnownHostsFile=\"{knownHosts}\"",
        "--", Address, command,
    ];
}
