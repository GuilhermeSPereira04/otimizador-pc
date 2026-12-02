using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

/// <summary>Nunca lança: o que falhar vira "desconhecido" (false/null) e é registrado no log.</summary>
public class DetectorHardware
{
    private readonly ILog? _log;
    private readonly IServicos _servicos;

    public DetectorHardware(ILog? log = null, IServicos? servicos = null)
    {
        _log = log;
        _servicos = servicos ?? new ServicosWindows();
    }

    public Hardware Detectar()
    {
        var cpuAmd = Seguro("CPU", false, DetectarCpuAmd);
        var nvidia = Seguro("GPU", false, DetectarNvidia);
        var ssd = Seguro("SSD", false, DetectarSsd);
        var adaptador = Seguro<AdaptadorRede?>("adaptador de rede", null, DetectarAdaptador);
        var vanguard = Seguro("Vanguard", false, () => _servicos.Existe("vgc"));

        var resumo = string.Join(", ", new[]
        {
            cpuAmd ? "CPU AMD" : "CPU não-AMD",
            nvidia ? "GPU NVIDIA" : "sem GPU NVIDIA",
            ssd ? "disco do sistema SSD" : "disco do sistema não-SSD/desconhecido",
            adaptador is null ? "sem adaptador de rede ativo" : $"rede: {adaptador.Descricao}",
            vanguard ? "Vanguard instalado" : "Vanguard ausente",
        });
        return new Hardware(cpuAmd, nvidia, ssd, adaptador, vanguard, resumo);
    }

    private T Seguro<T>(string o, T padrao, Func<T> f)
    {
        try { return f(); }
        catch (Exception e)
        {
            _log?.Registrar($"Detecção de {o} falhou: {e.GetType().Name}: {e.Message}");
            return padrao;
        }
    }

    private static bool DetectarCpuAmd() =>
        Wmi.Consultar(Wmi.Cimv2, "SELECT Manufacturer FROM Win32_Processor")
            .Any(p => Wmi.Texto(p, "Manufacturer") == "AuthenticAMD");

    private static bool DetectarNvidia() =>
        Wmi.Consultar(Wmi.Cimv2, "SELECT Name FROM Win32_VideoController")
            .Any(v => (Wmi.Texto(v, "Name") ?? "").Contains("NVIDIA", StringComparison.OrdinalIgnoreCase));

    private static bool DetectarSsd()
    {
        var letra = (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:")[0];
        var particao = Wmi.Consultar(Wmi.Storage, "SELECT DriveLetter, DiskNumber FROM MSFT_Partition")
            .FirstOrDefault(p => Wmi.Numero(p, "DriveLetter") is long l && char.ToUpperInvariant((char)l) == char.ToUpperInvariant(letra));
        if (particao is null) return false;
        var disco = Wmi.Numero(particao, "DiskNumber");
        if (disco is null) return false;
        return Wmi.Consultar(Wmi.Storage, "SELECT DeviceId, MediaType FROM MSFT_PhysicalDisk")
            .Any(d => Wmi.Texto(d, "DeviceId") == disco.Value.ToString() && Wmi.Numero(d, "MediaType") == 4);
    }

    private static AdaptadorRede? DetectarAdaptador()
    {
        var candidatos = Wmi.Consultar(Wmi.StandardCimv2,
                "SELECT Name, InterfaceGuid, InterfaceDescription, InterfaceOperationalStatus, HardwareInterface, NdisPhysicalMedium FROM MSFT_NetAdapter")
            .Where(a => Wmi.Numero(a, "InterfaceOperationalStatus") == 1 && a["HardwareInterface"] is true)
            .ToList();
        var escolhido = candidatos.FirstOrDefault(a => Wmi.Numero(a, "NdisPhysicalMedium") == 14) ?? candidatos.FirstOrDefault();
        if (escolhido is null) return null;
        return new AdaptadorRede(
            Wmi.Texto(escolhido, "Name") ?? "",
            Wmi.Texto(escolhido, "InterfaceGuid") ?? "",
            Wmi.Texto(escolhido, "InterfaceDescription") ?? "");
    }
}
