using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class AjustesRegistroTests
{
    private readonly RegistroFake _reg = new();
    private static Hardware Hw(bool vanguard) => new(false, false, true, null, vanguard, "teste");
    private IAjuste Pega(string id) => CatalogoRegistro.Criar(_reg).Single(a => a.Id == id);

    [Fact]
    public void Ler_MontaChavesComBarraVertical()
    {
        _reg.Valores[(@"HKEY_CURRENT_USER\Control Panel\Mouse", "MouseSpeed")] = "sz:1";
        var v = Pega("mouse-sem-aceleracao").LerValores();
        Assert.Equal(3, v.Count);
        Assert.Equal("sz:1", v[@"HKEY_CURRENT_USER\Control Panel\Mouse|MouseSpeed"]);
        Assert.Null(v[@"HKEY_CURRENT_USER\Control Panel\Mouse|MouseThreshold1"]);
    }

    [Fact]
    public void Gravar_Null_ApagaValor()
    {
        const string chave = @"HKEY_CURRENT_USER\Software\Microsoft\GameBar";
        _reg.Valores[(chave, "AutoGameModeEnabled")] = "dword:1";
        Pega("modo-jogo").Gravar(Valores.De(($"{chave}|AutoGameModeEnabled", null)));
        Assert.Null(_reg.Ler(chave, "AutoGameModeEnabled"));
        Assert.Contains($"apagar {chave}|AutoGameModeEnabled", _reg.Operacoes);
    }

    [Fact]
    public void Gravar_Valor_GravaCodificado()
    {
        var a = Pega("hags");
        a.Gravar(a.ValoresOtimizados);
        Assert.Equal("dword:2", _reg.Ler(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode"));
    }

    [Fact]
    public void ModoJogo_ValorAusente_ContaComoAplicado()
    {
        var a = Pega("modo-jogo");
        Assert.True(a.EstaAplicado(a.LerValores()));
        _reg.Valores[(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled")] = "dword:0";
        Assert.False(a.EstaAplicado(a.LerValores()));
    }

    [Fact]
    public void Catalogo_TemOsOitoIdsComNiveisDoSpec()
    {
        var c = CatalogoRegistro.Criar(_reg).ToDictionary(a => a.Id);
        var seguros = new[] { "modo-jogo", "game-dvr", "mouse-sem-aceleracao", "apps-segundo-plano", "entrega-sem-p2p", "efeitos-visuais" };
        Assert.Equal(8, c.Count);
        foreach (var id in seguros) Assert.Equal(Nivel.Seguro, c[id].Nivel);
        Assert.Equal(Nivel.Agressivo, c["hvci-desligado"].Nivel);
        Assert.Equal(Nivel.Agressivo, c["hags"].Nivel);
        Assert.True(c["mouse-sem-aceleracao"].ExigeReinicio);
        Assert.False(c["game-dvr"].ExigeReinicio);
        Assert.All(c.Values, a => Assert.False(string.IsNullOrWhiteSpace(a.Descricao)));
    }

    [Fact]
    public void Hvci_ComVanguard_TemAvisoValorant()
        => Assert.Equal("Valorant: se aparecer VAN: Restriction, religue este ajuste e reinicie.", Pega("hvci-desligado").Aviso(Hw(true)));

    [Fact]
    public void Hvci_SemVanguard_SemAviso()
        => Assert.Null(Pega("hvci-desligado").Aviso(Hw(false)));
}
