using System.Runtime.InteropServices;
using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Sistema;
using Monitor = OtimizadorJogos.Core.Monitor;

namespace OtimizadorJogos.Sistema;

/// <summary>Nunca lança: campo que falhar fica null e é registrado no log.</summary>
public class ColetorDadosSistema
{
    private readonly ILog? _log;

    public ColetorDadosSistema(ILog? log = null) => _log = log;

    public DadosSistema Coletar(bool cpuAmd)
    {
        var monitores = Seguro<IReadOnlyList<Monitor>?>("monitores", ColetarMonitores, null);
        var (configurada, nominal) = Seguro<(int?, int?)>("memória", ColetarMemoria, (null, null));
        bool? chipset = cpuAmd ? Seguro<bool?>("chipset AMD", ColetarChipsetAmd, null) : null;
        return new DadosSistema(monitores, configurada, nominal, cpuAmd, chipset);
    }

    private T Seguro<T>(string o, Func<T> f, T padrao)
    {
        try { return f(); }
        catch (Exception e)
        {
            _log?.Registrar($"Coleta de {o} falhou: {e.GetType().Name}: {e.Message}");
            return padrao;
        }
    }

    private static (int? Configurada, int? Nominal) ColetarMemoria()
    {
        var pentes = Wmi.Consultar(Wmi.Cimv2, "SELECT ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory");
        int? Menor(string p)
        {
            var v = pentes.Select(x => Wmi.Numero(x, p)).Where(n => n is > 0).Select(n => (int)n!.Value).ToList();
            return v.Count == 0 ? null : v.Min();
        }
        return (Menor("ConfiguredClockSpeed"), Menor("Speed"));
    }

    private static bool? ColetarChipsetAmd() =>
        Wmi.Consultar(Wmi.Cimv2, "SELECT DriverProviderName, DeviceClass FROM Win32_PnPSignedDriver WHERE DeviceClass = 'SYSTEM'")
            .Any(d => Wmi.Texto(d, "DriverProviderName") == "Advanced Micro Devices");

    private static IReadOnlyList<Monitor> ColetarMonitores()
    {
        var lista = new List<Monitor>();
        for (uint i = 0; ; i++)
        {
            var adaptador = NovoDevice();
            if (!EnumDisplayDevices(null, i, ref adaptador, 0)) break;
            if ((adaptador.StateFlags & DisplayDeviceAttachedToDesktop) == 0) continue;

            var modo = NovoModo();
            if (!EnumDisplaySettings(adaptador.DeviceName, EnumCurrentSettings, ref modo)) continue;
            var atual = (int)modo.dmDisplayFrequency;
            var maximo = atual;
            for (var m = 0; ; m++)
            {
                var outro = NovoModo();
                if (!EnumDisplaySettings(adaptador.DeviceName, m, ref outro)) break;
                if (outro.dmPelsWidth == modo.dmPelsWidth && outro.dmPelsHeight == modo.dmPelsHeight)
                    maximo = Math.Max(maximo, (int)outro.dmDisplayFrequency);
            }

            var tela = NovoDevice();
            var nome = EnumDisplayDevices(adaptador.DeviceName, 0, ref tela, 0) && !string.IsNullOrWhiteSpace(tela.DeviceString)
                ? tela.DeviceString
                : adaptador.DeviceString;
            lista.Add(new Monitor(nome, atual, maximo));
        }
        return lista;
    }

    private const uint DisplayDeviceAttachedToDesktop = 1;
    private const int EnumCurrentSettings = -1;

    private static DISPLAY_DEVICE NovoDevice() => new() { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
    private static DEVMODE NovoModo() => new() { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public uint dmFields;
        public int dmPositionX, dmPositionY;
        public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
}
