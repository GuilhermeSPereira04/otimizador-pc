using OtimizadorJogos.Sistema;

namespace OtimizadorJogos.Tests.Integracao;

/// <summary>Somente leitura: nenhum teste aqui altera o estado do Windows.</summary>
[Trait("Categoria", "Integracao")]
public class SistemaLeituraTests
{
    [Fact]
    public void Registro_LeValorConhecido()
    {
        var v = new RegistroWindows().Ler(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild");
        Assert.NotNull(v);
        Assert.StartsWith("sz:", v);
    }

    [Fact]
    public void Registro_ChaveOuValorAusente_RetornaNull()
    {
        var r = new RegistroWindows();
        Assert.Null(r.Ler(@"HKEY_LOCAL_MACHINE\SOFTWARE\Inexistente_Otimizador", "X"));
        Assert.Null(r.Ler(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ValorInexistente"));
    }

    [Fact]
    public void Registro_NomesDeValores_ListaCurrentBuild()
    {
        var nomes = new RegistroWindows().NomesDeValores(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        Assert.Contains("CurrentBuild", nomes);
    }

    [Fact]
    public void Comando_PowercfgList_TemGuid()
    {
        var r = new ComandoWindows().Executar("powercfg", "/list");
        Assert.Equal(0, r.Codigo);
        Assert.Matches(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", r.Saida);
    }

    [Fact]
    public void Comando_RejeitaCaminho()
    {
        Assert.Throws<ArgumentException>(() => new ComandoWindows().Executar(@"C:\x\evil.exe", ""));
    }

    [Fact]
    public void Servicos_LeInicioDeWSearch()
    {
        var s = new ServicosWindows();
        Assert.True(s.Existe("WSearch"));
        Assert.Contains(s.LerInicio("WSearch"), new[] { "Automatic", "AutomaticDelayed", "Manual", "Disabled" });
        Assert.Null(s.LerInicio("ServicoQueNaoExiste_Otimizador"));
    }

    [Fact]
    public void Ponto_ProtecaoLigada_NaoLanca()
    {
        var ex = Record.Exception(() => new PontoRestauracaoWindows().ProtecaoLigada());
        Assert.Null(ex);
    }

    [Fact]
    public void Relogio_EhHorarioLocal()
    {
        Assert.Equal(DateTimeOffset.Now.Offset, new RelogioSistema().Agora.Offset);
    }
}
