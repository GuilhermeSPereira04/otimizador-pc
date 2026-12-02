using OtimizadorJogos.Core;

namespace OtimizadorJogos.Tests;

public class ValoresTests
{
    [Fact]
    public void Iguais_QualquerOrdem() =>
        Assert.True(Valores.Iguais(Valores.De(("a", "1"), ("b", "2")), Valores.De(("b", "2"), ("a", "1"))));

    [Fact]
    public void Iguais_FaltaChave() =>
        Assert.False(Valores.Iguais(Valores.De(("a", "1"), ("b", "2")), Valores.De(("a", "1"))));

    [Fact]
    public void Iguais_ChavesDiferentesMesmoTamanho() =>
        Assert.False(Valores.Iguais(Valores.De(("a", "1")), Valores.De(("b", "1"))));

    [Fact]
    public void Iguais_NuloComoValor()
    {
        Assert.True(Valores.Iguais(Valores.De(("a", null)), Valores.De(("a", null))));
        Assert.False(Valores.Iguais(Valores.De(("a", null)), Valores.De(("a", "x"))));
    }
}
