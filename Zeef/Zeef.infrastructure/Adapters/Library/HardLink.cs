using System.Runtime.InteropServices;

namespace Zeef.infrastructure.Adapters.Library;

/// <summary>
/// A hardlink: a second name for the same file, so a promoted release takes no extra space and
/// qBittorrent can keep seeding the staging name (DESIGN.md 5.3). .NET has no API for it, so this
/// calls <c>link()</c> in libc, or <c>CreateHardLinkW</c> when developing on Windows.
/// </summary>
internal static partial class HardLink
{
    /// <summary>Makes <paramref name="target"/> a second name of <paramref name="source"/>.</summary>
    /// <param name="source">The existing file.</param>
    /// <param name="target">The new name; must not exist.</param>
    /// <returns>OK, or the system's error.</returns>
    internal static Result Create(string source, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            return CreateHardLink(target, source, 0)
                ? Result.OK
                : Result.WithMessages(ValidationMessage.Error($"Hardlink mislukt ({Marshal.GetLastPInvokeErrorMessage()}): {target}"));
        }

        return Link(source, target) == 0
            ? Result.OK
            : Result.WithMessages(ValidationMessage.Error($"Hardlink mislukt ({Marshal.GetLastPInvokeErrorMessage()}): {target}"));
    }

    [LibraryImport("libc", EntryPoint = "link", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Link(string oldPath, string newPath);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateHardLink(string fileName, string existingFileName, nint securityAttributes);
}
