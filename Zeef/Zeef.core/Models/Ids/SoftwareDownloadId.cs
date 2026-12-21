using Qowaiv.Customization;

namespace Zeef.core.Models;

/// <summary>Identity of a <see cref="SoftwareDownload"/>. Random, not derived from anything.</summary>
[Id<UuidBehavior, Uuid>]
public readonly partial struct SoftwareDownloadId
{
}
