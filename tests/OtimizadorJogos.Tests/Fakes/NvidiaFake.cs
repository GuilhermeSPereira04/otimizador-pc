using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Tests.Fakes;

public class NvidiaFake : INvidia
{
    public bool Disponivel { get; set; } = true;
    public Dictionary<uint, uint> Valores { get; } = new();
    public List<string> Operacoes { get; } = new();

    public uint? LerGlobal(uint settingId) => Valores.TryGetValue(settingId, out var v) ? v : null;

    public void GravarGlobal(uint settingId, uint valor)
    {
        Operacoes.Add($"{settingId:X8}={valor}");
        Valores[settingId] = valor;
    }

    public void RestaurarPadraoGlobal(uint settingId)
    {
        Operacoes.Add($"{settingId:X8}=padrao");
        Valores.Remove(settingId);
    }
}
