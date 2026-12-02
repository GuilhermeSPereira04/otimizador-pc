using OtimizadorJogos.Core;
using Monitor = OtimizadorJogos.Core.Monitor;

namespace OtimizadorJogos.Tests;

public class VerificacoesTests
{
    private static DadosSistema Dados(IReadOnlyList<Monitor>? mon = null, int? cfg = 6000, int? nom = 6000,
        bool amd = false, bool? chipset = true) => new(mon ?? [], cfg, nom, amd, chipset);

    [Fact]
    public void Monitor_AbaixoDoMaximo_Atencao()
    {
        var v = Verificador.Avaliar(Dados([new("Monitor 1", 60, 144)])).First();
        Assert.Equal(Situacao.Atencao, v.Situacao);
        Assert.Equal("Configurado em 60 Hz, suporta 144 Hz. Configurações > Vídeo > Vídeo avançado.", v.Detalhe);
    }

    [Fact]
    public void Monitor_NoMaximo_Ok() =>
        Assert.Equal(Situacao.Ok, Verificador.Avaliar(Dados([new("M", 144, 144)])).First().Situacao);

    [Fact]
    public void DoisMonitores_UmaVerificacaoCada()
    {
        var r = Verificador.Avaliar(Dados([new("A", 60, 144), new("B", 75, 75)]));
        Assert.Equal([Situacao.Atencao, Situacao.Ok], r.Take(2).Select(x => x.Situacao));
        Assert.Equal(2 + 1, r.Count); // 2 monitores + memória
    }

    [Fact]
    public void Monitores_Null_Desconhecido()
    {
        var r = Verificador.Avaliar(new DadosSistema(null, 6000, 6000, false, null));
        Assert.Equal(Situacao.Desconhecido, r.First().Situacao);
    }

    [Fact]
    public void Memoria_SemExpo_Atencao()
    {
        var v = Verificador.Avaliar(Dados(cfg: 4800, nom: 6000)).Single();
        Assert.Equal(Situacao.Atencao, v.Situacao);
        Assert.Contains("EXPO/XMP", v.Detalhe);
        Assert.Equal(Situacao.Ok, Verificador.Avaliar(Dados(cfg: 5800, nom: 6000)).Single().Situacao);
    }

    [Fact]
    public void Memoria_Null_Desconhecido()
    {
        Assert.Equal(Situacao.Desconhecido, Verificador.Avaliar(Dados(cfg: null)).Single().Situacao);
        Assert.Equal(Situacao.Desconhecido, Verificador.Avaliar(Dados(nom: null)).Single().Situacao);
    }

    [Fact]
    public void Chipset_SoComAmd()
    {
        Assert.Single(Verificador.Avaliar(Dados(amd: false, chipset: false)));
        var r = Verificador.Avaliar(Dados(amd: true, chipset: false));
        Assert.Equal(2, r.Count);
        Assert.Equal(Situacao.Atencao, r[1].Situacao);
        Assert.Equal(Situacao.Desconhecido, Verificador.Avaliar(Dados(amd: true, chipset: null))[1].Situacao);
    }

    [Fact]
    public void Dicas_GsyncSoComNvidia()
    {
        Assert.Single(Verificador.Dicas(false));
        var com = Verificador.Dicas(true);
        Assert.Equal(2, com.Count);
        Assert.Contains(com, d => d.Contains("G-SYNC"));
        Assert.Contains(Verificador.Dicas(false), d => d.Contains("Reflex"));
    }
}
