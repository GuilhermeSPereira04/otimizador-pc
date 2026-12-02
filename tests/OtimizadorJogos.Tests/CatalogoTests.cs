using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Core.Sistema;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class CatalogoTests
{
    private sealed class RelogioFixo : IRelogio { public DateTimeOffset Agora => DateTimeOffset.UnixEpoch; }
    private sealed class ServicosFixo : IServicos
    {
        public string? LerInicio(string nome) => "Automatic";
        public void DefinirInicio(string nome, string inicio) { }
        public bool Existe(string nome) => true;
    }
    private static readonly AdaptadorRede Nic = new("Ethernet", "{GUID}", "Intel");

    private static IReadOnlyList<IAjuste> Cria(bool nvidia, AdaptadorRede? nic)
    {
        var hw = new Hardware(false, nvidia, true, nic, false, "teste");
        var rede = new RedeFake();
        if (nic is not null) rede.ComAdaptador(nic.InterfaceGuid, ("*EEE", "1"), ("*InterruptModeration", "1"));
        var reg = new RegistroFake();
        reg.Valores[(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "App")] = "sz:x";
        return Catalogo.Criar(reg, new ComandoFake(), new ServicosFixo(), rede, new NvidiaFake(), hw, new RelogioFixo(), ["atalho.lnk"]);
    }

    [Fact]
    public void Catalogo_SemNvidiaSemAdaptador_NaoTemNvidiaNemRede()
    {
        var ids = Cria(false, null).Select(a => a.Id).ToList();
        Assert.DoesNotContain(ids, i => i.StartsWith("nvidia") || i.StartsWith("nic-") || i.StartsWith("dns-"));
        Assert.Contains("modo-jogo", ids);
    }

    [Fact]
    public void Catalogo_ComNvidiaEAdaptador_TemNvidiaERede()
    {
        var ids = Cria(true, Nic).Select(a => a.Id).ToList();
        Assert.Contains(ids, i => i.StartsWith("nvidia"));
        Assert.Contains(ids, i => i.StartsWith("nic-"));
        Assert.Contains(ids, i => i.StartsWith("dns-"));
        Assert.Contains("inic:Run:App", ids);
        Assert.Contains("inic:Pasta:atalho.lnk", ids);
    }

    [Fact]
    public void Catalogo_SegurosAntesDeAgressivos()
    {
        var niveis = Cria(true, Nic).Select(a => a.Nivel).ToList();
        var primeiroAgressivo = niveis.IndexOf(Nivel.Agressivo);
        Assert.True(primeiroAgressivo > 0);
        Assert.All(niveis.Skip(primeiroAgressivo), n => Assert.Equal(Nivel.Agressivo, n));
    }

    [Fact]
    public void Catalogo_IdsUnicos()
    {
        var ids = Cria(true, Nic).Select(a => a.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }
}
