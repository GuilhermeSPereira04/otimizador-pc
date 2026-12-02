using Microsoft.Win32;
using OtimizadorJogos.Core;

namespace OtimizadorJogos.Tests;

public class ValorRegistroTests
{
    [Fact] public void Codifica_DWord() => Assert.Equal("dword:1", ValorRegistro.Codificar(1, RegistryValueKind.DWord));
    [Fact] public void Codifica_String() => Assert.Equal("sz:0", ValorRegistro.Codificar("0", RegistryValueKind.String));
    [Fact] public void Codifica_Binario() => Assert.Equal("bin:0300", ValorRegistro.Codificar(new byte[] { 3, 0 }, RegistryValueKind.Binary));
    [Fact] public void Codifica_Nulo() => Assert.Null(ValorRegistro.Codificar(null, RegistryValueKind.DWord));
    [Fact] public void Codifica_DWordNegativoComoUint() =>
        Assert.Equal("dword:4294967295", ValorRegistro.Codificar(unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord));

    [Fact]
    public void IdaEVolta_DWord()
    {
        var (v, t) = ValorRegistro.Decodificar(ValorRegistro.Codificar(unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord)!);
        Assert.Equal(RegistryValueKind.DWord, t);
        Assert.Equal(-1, v);
        Assert.Equal(42, ValorRegistro.Decodificar("dword:42").Valor);
    }

    [Fact]
    public void IdaEVolta_String()
    {
        var (v, t) = ValorRegistro.Decodificar(ValorRegistro.Codificar("abc:def", RegistryValueKind.String)!);
        Assert.Equal(RegistryValueKind.String, t);
        Assert.Equal("abc:def", v);
    }

    [Fact]
    public void IdaEVolta_Binario()
    {
        var (v, t) = ValorRegistro.Decodificar(ValorRegistro.Codificar(new byte[] { 0xAB, 0, 7 }, RegistryValueKind.Binary)!);
        Assert.Equal(RegistryValueKind.Binary, t);
        Assert.Equal(new byte[] { 0xAB, 0, 7 }, (byte[])v);
    }

    [Fact] public void Decodifica_Invalido_Lanca() => Assert.Throws<FormatException>(() => ValorRegistro.Decodificar("xyz:1"));
}
