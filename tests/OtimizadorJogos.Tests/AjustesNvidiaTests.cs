using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class AjustesNvidiaTests
{
    private readonly NvidiaFake _nv = new();
    private static Hardware Hw(bool nvidia) => new(false, nvidia, true, null, false, "teste");
    private IAjuste Ajuste(string id) => AjustesNvidia.Criar(_nv).Single(a => a.Id == id);

    [Fact]
    public void SemNvidia_NaoSeAplica() =>
        Assert.All(AjustesNvidia.Criar(_nv), a => Assert.False(a.SeAplica(Hw(false))));

    [Fact]
    public void NvidiaIndisponivel_NaoSeAplica()
    {
        _nv.Disponivel = false;
        Assert.All(AjustesNvidia.Criar(_nv), a => Assert.False(a.SeAplica(Hw(true))));
    }

    [Fact]
    public void ComNvidiaDisponivel_SeAplica() =>
        Assert.All(AjustesNvidia.Criar(_nv), a => Assert.True(a.SeAplica(Hw(true))));

    [Fact]
    public void Gravar_Null_RestauraPadrao()
    {
        var a = Ajuste("nvidia-desempenho-maximo");
        a.Gravar(a.ValoresOtimizados);
        Assert.True(a.EstaAplicado(a.LerValores()));
        a.Gravar(a.ValoresPadraoWindows);
        Assert.Equal(["1057EB71=1", "1057EB71=padrao"], _nv.Operacoes);
        Assert.Null(a.LerValores()["1057EB71"]);
    }

    [Fact]
    public void ValorIndefinido_LeNull()
    {
        foreach (var a in AjustesNvidia.Criar(_nv))
        {
            Assert.All(a.LerValores().Values, Assert.Null);
            Assert.All(a.ValoresPadraoWindows.Values, Assert.Null);
        }
    }

    [Fact]
    public void IdsConferemComHeader()
    {
        Assert.Equal(0x1057EB71u, AjustesNvidia.IdPreferredPstate);
        Assert.Equal(0x00AC8497u, AjustesNvidia.IdTamanhoCacheShader);
        Assert.Equal(0x007BA09Eu, AjustesNvidia.IdPreRenderLimit);
        Assert.Equal(1u, AjustesNvidia.PstatePreferirMaximo);
        Assert.Equal(0xFFFFFFFFu, AjustesNvidia.CacheShaderIlimitado);
        Assert.Equal(1u, AjustesNvidia.PreRenderLimitUm);

        Assert.Equal("1", Ajuste("nvidia-desempenho-maximo").ValoresOtimizados["1057EB71"]);
        Assert.Equal("4294967295", Ajuste("nvidia-cache-shader").ValoresOtimizados["00AC8497"]);
        Assert.Equal("1", Ajuste("nvidia-baixa-latencia").ValoresOtimizados["007BA09E"]);
    }

    [Fact]
    public void BaixaLatencia_AvisaSobreReflex()
    {
        var a = Ajuste("nvidia-baixa-latencia");
        Assert.Equal("Jogos com Reflex (como Valorant) usam o Reflex no lugar deste ajuste.", a.Aviso(Hw(true)));
        Assert.All(AjustesNvidia.Criar(_nv), x => Assert.Equal(Nivel.Seguro, x.Nivel));
    }
}
