using System.Diagnostics.CodeAnalysis;

namespace Kluskat.application.Commands;

/// <summary>
/// The owner asks for an invite link, on the profile page. Returns the invite, so it is not an
/// <see cref="ICommand"/>.
/// </summary>
[SuppressMessage("Major Code Smell", "S2094:Classes should not be empty", Justification = "A command without fields: the handler takes the inviter from the current household.")]
public sealed record UitnodigingMaken;
