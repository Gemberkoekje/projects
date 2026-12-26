namespace GpuStick.App.Gpu;

/// <summary>
/// Reads the GPU through NVML, the library behind nvidia-smi. It comes with the NVIDIA driver.
/// Not thread safe: only the monitor's own loop uses it.
/// </summary>
internal sealed partial class NvmlReader : IDisposable
{
    private const string Library = "nvml.dll";

    private nint device;
    private string name = string.Empty;

    /// <summary>
    /// Reads the first GPU. After a failure (such as a driver update) the next read starts afresh,
    /// so the app recovers by itself.
    /// </summary>
    /// <returns>The reading, or a message that says why there is none.</returns>
    public Result<GpuReading> Read()
    {
        try
        {
            var error = device == 0 ? Open() : 0;
            if (error != 0)
            {
                return Failed(error);
            }

            var memory = new NvmlMemory { Version = (uint)Marshal.SizeOf<NvmlMemory>() | (2 << 24) };
            uint[] errors =
            [
                GetUtilizationRates(device, out var usage),
                GetMemoryInfo(device, ref memory),
                GetTemperature(device, 0, out var temperature),
                GetPowerUsage(device, out var milliwatts),
                GetFanSpeed(device, out var fan),
            ];
            error = Array.Find(errors, e => e != 0);

            return error != 0
                ? Failed(error)
                : Result.For(new GpuReading
                {
                    Name = name,
                    UsagePercent = usage.Gpu,
                    MemoryUsed = memory.Used,
                    MemoryTotal = memory.Total,
                    TemperatureCelsius = temperature,
                    PowerWatts = milliwatts / 1000.0,
                    FanPercent = fan,
                });
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return Result.WithMessages<GpuReading>(ValidationMessage.Error("Can't read the GPU: no NVIDIA driver found."));
        }
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private uint Open()
    {
        var error = Init();
        if (error != 0)
        {
            return error;
        }

        error = GetHandleByIndex(0, out device);
        if (error == 0)
        {
            var buffer = new byte[96];
            error = GetName(device, buffer, (uint)buffer.Length);
            name = System.Text.Encoding.UTF8.GetString(buffer).TrimEnd('\0')
                .Replace("NVIDIA ", string.Empty, StringComparison.Ordinal)
                .Replace("GeForce ", string.Empty, StringComparison.Ordinal);
        }

        return error;
    }

    private Result<GpuReading> Failed(uint error)
    {
        Close();
        return Result.WithMessages<GpuReading>(ValidationMessage.Error($"Can't read the GPU (NVML error {error}). Trying again."));
    }

    private void Close()
    {
        if (device != 0)
        {
            device = 0;
            _ = Shutdown();
        }
    }

    [LibraryImport(Library, EntryPoint = "nvmlInit_v2")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint Init();

    [LibraryImport(Library, EntryPoint = "nvmlShutdown")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint Shutdown();

    [LibraryImport(Library, EntryPoint = "nvmlDeviceGetHandleByIndex_v2")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetHandleByIndex(uint index, out nint device);

    [LibraryImport(Library, EntryPoint = "nvmlDeviceGetName")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetName(nint device, [Out] byte[] name, uint length);

    [LibraryImport(Library, EntryPoint = "nvmlDeviceGetUtilizationRates")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetUtilizationRates(nint device, out NvmlUsage usage);

    [LibraryImport(Library, EntryPoint = "nvmlDeviceGetMemoryInfo_v2")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetMemoryInfo(nint device, ref NvmlMemory memory);

    [LibraryImport(Library, EntryPoint = "nvmlDeviceGetTemperature")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetTemperature(nint device, uint sensor, out uint celsius);

    [LibraryImport(Library, EntryPoint = "nvmlDeviceGetPowerUsage")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetPowerUsage(nint device, out uint milliwatts);

    [LibraryImport(Library, EntryPoint = "nvmlDeviceGetFanSpeed")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetFanSpeed(nint device, out uint percent);

    [StructLayout(LayoutKind.Sequential)]
    private struct NvmlUsage
    {
        public uint Gpu;
        public uint Memory;
    }

    /// <summary>nvmlMemory_v2_t: unlike the first version, it keeps the driver's own reserve out of "used".</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct NvmlMemory
    {
        public uint Version;
        public ulong Total;
        public ulong Reserved;
        public ulong Free;
        public ulong Used;
    }
}
