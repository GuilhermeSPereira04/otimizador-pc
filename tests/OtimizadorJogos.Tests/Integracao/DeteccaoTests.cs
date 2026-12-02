using OtimizadorJogos.Sistema;

namespace OtimizadorJogos.Tests.Integracao;

/// <summary>Somente leitura, rodando no PC de desenvolvimento (sem NVIDIA, com placa Realtek).</summary>
[Trait("Categoria", "Integracao")]
public class DeteccaoTests
{
    [Fact]
    public void Detectar_NaoLanca_EPcDevNaoTemNvidia()
    {
        var hw = new DetectorHardware().Detectar();
        Assert.False(hw.TemNvidia);
        Assert.False(string.IsNullOrWhiteSpace(hw.Resumo));
    }

    [Fact]
    public void Detectar_AchaAdaptadorRealtek()
    {
        var a = new DetectorHardware().Detectar().Adaptador;
        Assert.NotNull(a);
        Assert.Contains("Realtek", a.Descricao, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("{", a.InterfaceGuid);
    }

    [Fact]
    public void Rede_LePropriedadesDoAdaptador()
    {
        var a = new DetectorHardware().Detectar().Adaptador!;
        var rede = new RedeWindows();
        Assert.True(rede.Existe(a.InterfaceGuid));
        Assert.NotEmpty(rede.LerPropriedades(a.InterfaceGuid));
        _ = rede.LerDns(a.InterfaceGuid); // não lança
    }

    [Fact]
    public void Nvidia_SemDll_Indisponivel()
    {
        var n = new NvidiaWindows();
        Assert.False(n.Disponivel);
        Assert.Null(n.LerGlobal(0x1234));
    }

    [Fact]
    public void Coletar_AchaPeloMenosUmMonitor()
    {
        var d = new ColetorDadosSistema().Coletar(cpuAmd: true);
        Assert.NotNull(d.Monitores);
        Assert.NotEmpty(d.Monitores);
        Assert.All(d.Monitores, m => Assert.True(m.HzMaximo >= m.HzAtual && m.HzAtual > 0));
        Assert.NotNull(d.MemoriaMhzNominal);
    }
}

public class NvidiaEstruturaTests
{
    [Fact]
    public void Setting_TemTamanhoEVersaoDoNvapi()
    {
        Assert.Equal(12320, NvidiaWindows.TamanhoSetting);
        Assert.Equal(0x13020u, NvidiaWindows.VersaoSetting);
    }
}
