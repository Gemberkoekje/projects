using Qowaiv.Customization;

namespace Kluskat.core.Models;

/// <summary>
/// Identity of an account, and with it of a household: every klus, completion and choice belongs to
/// exactly one. Random, not derived from a sign-in, so one account can carry several sign-ins.
/// </summary>
[Id<UuidBehavior, Uuid>]
public readonly partial struct GebruikerId
{
}
