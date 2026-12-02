using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class AjustesRedeTests
{
    private const string Guid = "{AAAA-1111}";
    private static readonly AdaptadorRede Nic = new("Ethernet", Guid, "Realtek");
    private static readonly Hardware Hw = new(false, false, true, Nic, false, "teste");
    private readonly RedeFake _rede = new();
    private IAjuste Ajuste(string id) => AjustesRede.Criar(_rede, Nic).Single(a => a.Id == id);

    [Fact]
    public void SemAdaptador_ListaVazia() => Assert.Empty(AjustesRede.Criar(_rede, null));

    [Fact]
    public void Eee_SoIncluiPalavrasExistentes()
    {
        _rede.ComAdaptador(Guid, ("*EEE", "1"), ("AdvancedEEE", "1"), ("Outra", "x"));
        var a = Ajuste("nic-economia-energia");
        Assert.True(a.SeAplica(Hw));
        Assert.Equal([$"{Guid}|*EEE", $"{Guid}|AdvancedEEE"], a.ValoresOtimizados.Keys.Order().ToArray());
        Assert.All(a.ValoresOtimizados.Values, v => Assert.Equal("0", v));
        Assert.All(a.ValoresPadraoWindows.Values, v => Assert.Equal("1", v));
        a.Gravar(a.ValoresOtimizados);
        Assert.True(a.EstaAplicado(a.LerValores()));
    }

    [Fact]
    public void Eee_NenhumaPalavra_NaoSeAplica()
    {
        _rede.ComAdaptador(Guid, ("Outra", "x"));
        Assert.False(Ajuste("nic-economia-energia").SeAplica(Hw));
    }

    [Fact]
    public void InterruptModeration_Agressivo_GravaZero()
    {
        _rede.ComAdaptador(Guid, ("*InterruptModeration", "1"));
        var a = Ajuste("nic-interrupt-moderation");
        Assert.Equal(Nivel.Agressivo, a.Nivel);
        a.Gravar(a.ValoresOtimizados);
        Assert.Equal([$"{Guid}|*InterruptModeration=0"], _rede.Operacoes);
    }

    [Fact]
    public void Dns_VazioEhAutomatico()
    {
        _rede.ComAdaptador(Guid);
        var a = Ajuste("dns-cloudflare");
        Assert.Equal("", a.LerValores()[$"{Guid}|dns"]);
        Assert.Equal("", a.ValoresPadraoWindows[$"{Guid}|dns"]);
        Assert.False(a.EstaAplicado(a.LerValores()));
    }

    [Fact]
    public void Dns_GravaEVolta()
    {
        _rede.ComAdaptador(Guid);
        var a = Ajuste("dns-cloudflare");
        a.Gravar(a.ValoresOtimizados);
        Assert.Equal(["1.1.1.1", "1.0.0.1"], _rede.Dns[Guid]);
        Assert.True(a.EstaAplicado(a.LerValores()));
        a.Gravar(a.ValoresPadraoWindows);
        Assert.Empty(_rede.Dns[Guid]);
        Assert.Equal("", a.LerValores()[$"{Guid}|dns"]);
    }

    [Fact]
    public void AdaptadorSumiu_GravarLancaAdaptadorAusente()
    {
        _rede.ComAdaptador(Guid, ("*EEE", "1"), ("*InterruptModeration", "1"));
        var todos = AjustesRede.Criar(_rede, Nic);
        _rede.Adaptadores.Clear();
        foreach (var a in todos)
        {
            Assert.Throws<AdaptadorAusenteException>(() => a.Gravar(a.ValoresOtimizados));
            Assert.Throws<AdaptadorAusenteException>(() => a.LerValores());
        }
    }

    [Fact]
    public void AdaptadorSumiu_NaoSeAplica()
    {
        _rede.ComAdaptador(Guid, ("*EEE", "1"), ("*InterruptModeration", "1"));
        var todos = AjustesRede.Criar(_rede, Nic);
        _rede.Adaptadores.Clear();
        Assert.All(todos, a => Assert.False(a.SeAplica(Hw)));
    }

    [Fact]
    public void Chaves_IncluemGuid()
    {
        _rede.ComAdaptador(Guid, ("*EEE", "1"), ("*InterruptModeration", "1"));
        foreach (var a in AjustesRede.Criar(_rede, Nic))
        {
            Assert.All(a.ValoresOtimizados.Keys, k => Assert.StartsWith($"{Guid}|", k));
            Assert.All(a.ValoresPadraoWindows.Keys, k => Assert.StartsWith($"{Guid}|", k));
        }
        Assert.Contains($"{Guid}|dns", Ajuste("dns-cloudflare").ValoresOtimizados.Keys);
    }
}
