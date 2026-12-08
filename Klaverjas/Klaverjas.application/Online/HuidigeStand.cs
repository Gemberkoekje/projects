using System.Security.Cryptography;
using System.Text.Json;

namespace Klaverjas.application.Online;

/// <summary>The standings as they would go online now (D2), and how to tell them apart from what is online.</summary>
internal static class HuidigeStand
{
    /// <summary>The standings of the latest entered evening's season, as the players see them: the month and the whole season.</summary>
    /// <param name="spelers">Every player.</param>
    /// <param name="avonden">Every entered evening.</param>
    /// <param name="instellingen">The settings.</param>
    /// <returns>The month's standings and every evening of the season.</returns>
    public static Huidig Bereken(IReadOnlyList<Speler> spelers, IReadOnlyList<Avond> avonden, Instellingen instellingen)
    {
        var jaar = avonden.Count == 0 ? Kalender.Vandaag().Year : avonden.Max(a => a.Datum).Year;
        var stand = StandBerekening.Bereken(spelers, avonden, instellingen, jaar);
        return new Huidig(StandWeergave.Van(stand, instellingen), SeizoenWeergave.Van(stand, instellingen));
    }

    /// <summary>A fingerprint of what the players see: equal fingerprints, equal pages.</summary>
    /// <param name="huidig">The standings and the season as shown.</param>
    /// <returns>A hex string.</returns>
    public static string Vingerafdruk(Huidig huidig)
        => Hash(new { huidig.Stand, huidig.Seizoen });

    /// <summary>Whether the standings or any evening of the season changed after they were put online.</summary>
    /// <param name="online">What is online.</param>
    /// <param name="huidig">The standings now.</param>
    /// <returns><see langword="true"/> when something is online and it differs from now.</returns>
    /// <remarks>
    /// Standings put online before "Alle uitslagen" existed carry no season, and their fingerprint is of
    /// the month alone: those compare on the month, so they don't look changed. The season then reaches
    /// the players with Dad's next "Zet de stand online".
    /// </remarks>
    public static bool IsGewijzigd(OnlineStand online, Huidig huidig)
    {
        if (online.IsLeeg)
        {
            return false;
        }

        var nu = online.Seizoen.IsLeeg ? Hash(huidig.Stand) : Vingerafdruk(huidig);
        return online.Vingerafdruk != nu;
    }

    private static string Hash<T>(T waarde)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(waarde)));
}

/// <summary>The standings as they would go online now.</summary>
/// <param name="Stand">The month's standings, for the players' page, the mail and the PDF.</param>
/// <param name="Seizoen">Every evening of the season, for "Alle uitslagen".</param>
internal sealed record Huidig(StandWeergave Stand, SeizoenWeergave Seizoen);
