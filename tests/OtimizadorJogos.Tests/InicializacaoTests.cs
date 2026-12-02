using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Core.Sistema;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class InicializacaoTests
{
    private const string RunHkcu = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AprovadoRun = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private readonly RegistroFake _reg = new();
    private sealed class RelogioFixo(DateTimeOffset t) : IRelogio { public DateTimeOffset Agora => t; }
    private static readonly DateTimeOffset Agora = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    private IAjuste Item()
    {
        _reg.Valores[(RunHkcu, "Discord")] = @"sz:C:\d.exe";
        return Inicializacao.Listar(_reg, new RelogioFixo(Agora), []).Single();
    }

    [Fact]
    public void Inic_ValorAusente_EhAtivado()
    {
        var a = Item();
        Assert.False(a.EstaAplicado(a.LerValores()));
    }

    [Fact]
    public void Inic_PrimeiroByteImpar_EhDesativado()
    {
        var a = Item();
        _reg.Valores[(AprovadoRun, "Discord")] = "bin:030000000000000000000000";
        Assert.True(a.EstaAplicado(a.LerValores()));
        _reg.Valores[(AprovadoRun, "Discord")] = "bin:020000000000000000000000";
        Assert.False(a.EstaAplicado(a.LerValores()));
    }

    [Fact]
    public void Inic_Desativar_GravaFiletime()
    {
        var a = Item();
        a.Gravar(a.ValoresOtimizados);
        var esperado = "bin:03000000" + Convert.ToHexString(BitConverter.GetBytes(Agora.ToFileTime())).ToLowerInvariant();
        Assert.Equal(esperado, _reg.Valores[(AprovadoRun, "Discord")]);
        Assert.Equal(28, esperado.Length);
        Assert.True(a.EstaAplicado(a.LerValores()));
        a.Gravar(a.ValoresPadraoWindows);
        Assert.Equal("bin:020000000000000000000000", _reg.Valores[(AprovadoRun, "Discord")]);
    }

    [Fact]
    public void Inic_IdsUnicosPorLocal()
    {
        _reg.Valores[(RunHkcu, "X")] = "sz:a";
        _reg.Valores[(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "X")] = "sz:b";
        var lista = Inicializacao.Listar(_reg, new RelogioFixo(Agora), ["X"]);
        Assert.Equal(["inic:Run:X", "inic:RunMachine:X", "inic:Pasta:X"], lista.Select(a => a.Id));
        Assert.Contains("StartupApproved\\StartupFolder|X", lista[2].ValoresPadraoWindows.Keys.Single());
        Assert.StartsWith("HKEY_LOCAL_MACHINE", lista[1].ValoresPadraoWindows.Keys.Single());
    }
}
