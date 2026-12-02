using System.ServiceProcess;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

public class ServicosWindows : IServicos
{
    private readonly IRegistro _reg;

    public ServicosWindows(IRegistro? reg = null) => _reg = reg ?? new RegistroWindows();

    private static string Chave(string nome) => $@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\{nome}";

    public bool Existe(string nome) => _reg.Ler(Chave(nome), "Start") != null;

    public string? LerInicio(string nome)
    {
        var s = _reg.Ler(Chave(nome), "Start");
        if (s is null || !s.StartsWith("dword:")) return null;
        return s["dword:".Length..] switch
        {
            "2" => _reg.Ler(Chave(nome), "DelayedAutostart") == "dword:1" ? "AutomaticDelayed" : "Automatic",
            "3" => "Manual",
            "4" => "Disabled",
            _ => null
        };
    }

    public void DefinirInicio(string nome, string inicio)
    {
        var (start, atraso) = inicio switch
        {
            "Automatic" => (2, 0),
            "AutomaticDelayed" => (2, 1),
            "Manual" => (3, 0),
            "Disabled" => (4, 0),
            _ => throw new ArgumentException($"Tipo de início inválido: {inicio}")
        };
        _reg.Gravar(Chave(nome), "Start", $"dword:{start}");
        _reg.Gravar(Chave(nome), "DelayedAutostart", $"dword:{atraso}");
        if (inicio == "Disabled") Parar(nome);
    }

    private static void Parar(string nome)
    {
        try
        {
            using var sc = new ServiceController(nome);
            if (sc.Status is ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending) return;
            sc.Stop();
            sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
        }
        catch (InvalidOperationException) { /* já parado ou não pode parar */ }
        catch (System.ServiceProcess.TimeoutException) { }
    }
}
