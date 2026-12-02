using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class AjustesServicosBcdTests
{
    private readonly ComandoFake _cmd = new();
    private readonly ServicosFake _srv = new();
    private static Hardware Hw(bool ssd = true, bool vanguard = false) => new(false, false, ssd, null, vanguard, "teste");
    private IAjuste Servico(string id) => AjustesServicos.Criar(_srv).Single(a => a.Id == id);
    private IAjuste Bcd(string id) => AjustesBcd.Criar(_cmd).Single(a => a.Id == id);

    [Fact]
    public void SysMain_SoComSsd()
    {
        _srv.Inicios["SysMain"] = "Automatic";
        var a = Servico("sysmain-desligado");
        Assert.True(a.SeAplica(Hw(ssd: true)));
        Assert.False(a.SeAplica(Hw(ssd: false)));
        Assert.Equal("Disabled", a.ValoresOtimizados["inicio"]);
        Assert.Equal("Automatic", a.ValoresPadraoWindows["inicio"]);
        Assert.Equal("Automatic", a.LerValores()["inicio"]);
    }

    [Fact]
    public void Pesquisa_GravaInicioDoServico()
    {
        _srv.Inicios["WSearch"] = "AutomaticDelayed";
        var a = Servico("pesquisa-desligada");
        Assert.True(a.SeAplica(Hw(ssd: false)));
        Assert.Equal("AutomaticDelayed", a.ValoresPadraoWindows["inicio"]);
        a.Gravar(a.ValoresOtimizados);
        Assert.Equal(["WSearch=Disabled"], _srv.Operacoes);
        Assert.True(a.EstaAplicado(a.LerValores()));
    }

    [Fact]
    public void Servico_Inexistente_NaoSeAplica()
    {
        Assert.False(Servico("sysmain-desligado").SeAplica(Hw(ssd: true)));
        Assert.False(Servico("pesquisa-desligada").SeAplica(Hw()));
    }

    [Fact]
    public void Hypervisor_Ausente_LeNull()
    {
        _cmd.Responde("/enum {current}", ComandoFake.Fixture("bcdedit-current-sem-hypervisor.txt"));
        Assert.Null(Bcd("hypervisor-desligado").LerValores()["hypervisorlaunchtype"]);
    }

    [Fact]
    public void Hypervisor_Presente_LeValor()
    {
        _cmd.Responde("/enum {current}", ComandoFake.Fixture("bcdedit-current-hypervisor-auto.txt"));
        var a = Bcd("hypervisor-desligado");
        Assert.Equal("Auto", a.LerValores()["hypervisorlaunchtype"]);
        Assert.False(a.EstaAplicado(a.LerValores()));
        Assert.True(a.ExigeReinicio);
        Assert.Equal(Nivel.Agressivo, a.Nivel);
    }

    [Fact]
    public void Hypervisor_GravarOtimizado_UsaSet()
    {
        var a = Bcd("hypervisor-desligado");
        a.Gravar(a.ValoresOtimizados);
        Assert.Equal(["bcdedit /set {current} hypervisorlaunchtype Off"], _cmd.Chamadas);
    }

    [Fact]
    public void Hypervisor_GravarNull_UsaDeleteValue()
    {
        var a = Bcd("hypervisor-desligado");
        Assert.Null(a.ValoresPadraoWindows["hypervisorlaunchtype"]);
        a.Gravar(a.ValoresPadraoWindows);
        Assert.Equal(["bcdedit /deletevalue {current} hypervisorlaunchtype"], _cmd.Chamadas);
    }

    [Fact]
    public void Hypervisor_AvisoComVanguard()
    {
        var a = Bcd("hypervisor-desligado");
        var sem = a.Aviso(Hw(vanguard: false));
        var com = a.Aviso(Hw(vanguard: true));
        Assert.Equal("Quebra WSL2, Docker, Sandbox e emuladores Android.", sem);
        Assert.Equal(
            "Quebra WSL2, Docker, Sandbox e emuladores Android. Valorant: se aparecer VAN: Restriction, religue este ajuste e reinicie.",
            com);
    }

    [Fact]
    public void RelogioPadrao_SeguroComReinicio_EAplicadoQuandoAusente()
    {
        _cmd.Responde("/enum {current}", ComandoFake.Fixture("bcdedit-current-sem-hypervisor.txt"));
        var a = Bcd("relogio-padrao");
        Assert.Equal(Nivel.Seguro, a.Nivel);
        Assert.True(a.ExigeReinicio);
        Assert.Null(a.ValoresOtimizados["useplatformclock"]);
        Assert.Null(a.ValoresPadraoWindows["useplatformclock"]);
        Assert.True(a.EstaAplicado(a.LerValores()));
    }

    [Fact]
    public void RelogioPadrao_ComValorForcado_LeEGravaDeleteValue()
    {
        _cmd.Responde("/enum {current}", "useplatformclock        Yes\r\n");
        var a = Bcd("relogio-padrao");
        Assert.Equal("Yes", a.LerValores()["useplatformclock"]);
        a.Gravar(a.ValoresOtimizados);
        Assert.Equal(["bcdedit /deletevalue {current} useplatformclock"], _cmd.Chamadas[^1..]);
    }

    [Fact]
    public void Bcd_ComandoComCodigoDiferenteDeZero_LancaExcecao()
    {
        _cmd.Responde("/enum {current}", "Acesso negado.", 1);
        Assert.Throws<InvalidOperationException>(() => Bcd("hypervisor-desligado").LerValores());
    }
}
