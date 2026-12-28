namespace GpuStick.App.Gpu;

/// <summary>
/// Reads the GPU counters Windows keeps per process. NVML can't give these for a desktop card.
/// Usage is measured between two calls of <see cref="Collect" />, so the first one gives none.
/// Not thread safe: only the monitor's own loop uses it.
/// </summary>
internal sealed partial class GpuCounters : IDisposable
{
    private const string Library = "pdh.dll";
    private const uint MoreData = 0x800007D2;
    private const uint AsDouble = 0x00000200;
    private const uint NoCap = 0x00008000;

    private readonly nint query;
    private readonly nint engines;
    private readonly nint memory;

    public GpuCounters()
    {
        _ = OpenQuery(0, 0, out query);
        _ = AddCounter(query, @"\GPU Engine(*)\Utilization Percentage", 0, out engines);

        // Not "Dedicated Usage", which Task Manager shows: it gave 6 GB for a program that had 0.4 GB.
        _ = AddCounter(query, @"\GPU Process Memory(*)\Local Usage", 0, out memory);
    }

    /// <summary>Takes a new measurement.</summary>
    public void Collect() => _ = CollectQueryData(query);

    /// <summary>Gives the usage per process and engine since the measurement before, in percent.</summary>
    /// <returns>The values, or none when Windows has none.</returns>
    public IReadOnlyList<CounterSample> Engines() => Values(engines);

    /// <summary>Gives the memory each process has on the GPU now, in bytes.</summary>
    /// <returns>The values, or none when Windows has none.</returns>
    public IReadOnlyList<CounterSample> Memory() => Values(memory);

    /// <inheritdoc />
    public void Dispose() => _ = CloseQuery(query);

    private static List<CounterSample> Values(nint counter)
    {
        uint size = 0;
        if (GetFormattedCounterArray(counter, AsDouble | NoCap, ref size, out _, 0) != MoreData)
        {
            return [];
        }

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetFormattedCounterArray(counter, AsDouble | NoCap, ref size, out var count, buffer) != 0)
            {
                return [];
            }

            var samples = new List<CounterSample>((int)count);
            for (var i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + (i * Marshal.SizeOf<CounterItem>()));

                // 0 and 1 are "valid" and "valid and new"; the rest are errors of that one value.
                if (item.Status <= 1)
                {
                    samples.Add(new CounterSample(Marshal.PtrToStringUni(item.Name) ?? string.Empty, item.Value));
                }
            }

            return samples;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [LibraryImport(Library, EntryPoint = "PdhOpenQueryW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint OpenQuery(nint source, nint userData, out nint query);

    /// <summary>The "English" variant: counter names are translated on a Windows in another language.</summary>
    [LibraryImport(Library, EntryPoint = "PdhAddEnglishCounterW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint AddCounter(nint query, string path, nint userData, out nint counter);

    [LibraryImport(Library, EntryPoint = "PdhCollectQueryData")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint CollectQueryData(nint query);

    [LibraryImport(Library, EntryPoint = "PdhGetFormattedCounterArrayW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetFormattedCounterArray(nint counter, uint format, ref uint size, out uint count, nint buffer);

    [LibraryImport(Library, EntryPoint = "PdhCloseQuery")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint CloseQuery(nint query);

    /// <summary>PDH_FMT_COUNTERVALUE_ITEM_W on 64-bit Windows.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct CounterItem
    {
        [FieldOffset(0)]
        public nint Name;

        [FieldOffset(8)]
        public uint Status;

        [FieldOffset(16)]
        public double Value;
    }
}
