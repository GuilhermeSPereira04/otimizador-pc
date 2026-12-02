using OtimizadorJogos.Core;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class MotorDeAjustesTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "otj-" + Guid.NewGuid().ToString("N"));
    private readonly RelogioFake _relogio = new();
    private readonly LogFake _log = new();
    private static readonly Hardware Hw = new(false, false, true, null, false, "teste");

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
    }

    private ArmazemEstado NovoArmazem() => ArmazemEstado.Carregar(Path.Combine(_pasta, "estado.json"), out _);

    private MotorDeAjustes Motor(ArmazemEstado armazem, params IAjuste[] ajustes) =>
        new(ajustes, Hw, armazem, _relogio, _log);

    private static string K(IReadOnlyDictionary<string, string?> v) => v["k"]!;
    private static readonly Func<IAjuste, bool> Sim = _ => true;
    private static readonly Func<IAjuste, bool> Nao = _ => false;
    private static readonly string[] Nenhum = [];

    [Fact]
    public void Ligar_SalvaOriginalAntesDeGravar()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a");
        string? visto = null;
        var espiao = new AjusteEspiao(a, () =>
        {
            // no momento da gravação o backup já deve estar em disco
            var disco = ArmazemEstado.Carregar(Path.Combine(_pasta, "estado.json"), out _);
            visto = disco.Obter("a")?.Original["k"];
        });
        var r = Motor(armazem, espiao).Aplicar(["a"], Nenhum, Sim);
        Assert.Equal(["a"], r.Sucesso);
        Assert.Equal("0", visto);
        Assert.Equal("1", a.Atual["k"]);
        Assert.Equal("1", armazem.Obter("a")!.Aplicado["k"]);
    }

    [Fact]
    public void Ligar_SegundaVez_NaoSobrescreveOriginal()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a");
        var m = Motor(armazem, a);
        m.Aplicar(["a"], Nenhum, Sim);
        m.Aplicar(["a"], Nenhum, Sim);
        Assert.Equal("0", armazem.Obter("a")!.Original["k"]);
    }

    [Fact]
    public void Desligar_VoltaAoOriginal()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a");
        var m = Motor(armazem, a);
        m.Aplicar(["a"], Nenhum, Sim);
        var r = m.Aplicar(Nenhum, ["a"], Sim);
        Assert.Equal(["a"], r.Sucesso);
        Assert.Equal("0", a.Atual["k"]);
        Assert.Null(armazem.Obter("a"));
    }

    [Fact]
    public void Desligar_SemBackup_GravaPadraoWindows()
    {
        var a = new AjusteFake("a", original: "1");
        var r = Motor(NovoArmazem(), a).Aplicar(Nenhum, ["a"], Sim);
        Assert.Equal(["a"], r.Sucesso);
        Assert.Equal("9", a.Atual["k"]);
    }

    [Fact]
    public void Desligar_OriginalJaOtimizado_GravaPadraoWindows()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a", original: "1");
        var m = Motor(armazem, a);
        m.Aplicar(["a"], Nenhum, Sim);
        m.Aplicar(Nenhum, ["a"], Sim);
        Assert.Equal("9", a.Atual["k"]);
        Assert.Null(armazem.Obter("a"));
    }

    [Fact]
    public void Desligar_ValorMudouDepois_PerguntaENaoGravaSeRecusar()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a");
        var m = Motor(armazem, a);
        m.Aplicar(["a"], Nenhum, Sim);
        a.Atual["k"] = "5";
        var gravacoes = a.Gravacoes.Count;
        var perguntou = 0;
        var r = m.Aplicar(Nenhum, ["a"], _ => { perguntou++; return false; });
        Assert.Equal(1, perguntou);
        Assert.Equal(["a"], r.Ignorados);
        Assert.Empty(r.Sucesso);
        Assert.Equal(gravacoes, a.Gravacoes.Count);
        Assert.Equal("5", a.Atual["k"]);
        Assert.NotNull(armazem.Obter("a"));
    }

    [Fact]
    public void Desligar_ValorMudouDepois_GravaOriginalSeConfirmar()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a");
        var m = Motor(armazem, a);
        m.Aplicar(["a"], Nenhum, Sim);
        a.Atual["k"] = "5";
        var r = m.Aplicar(Nenhum, ["a"], Sim);
        Assert.Equal(["a"], r.Sucesso);
        Assert.Equal("0", a.Atual["k"]);
        Assert.Null(armazem.Obter("a"));
    }

    [Fact]
    public void Ligar_Agressivo_SemPontoHoje_FalhaPontoNecessario()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a", Nivel.Agressivo);
        var r = Motor(armazem, a).Aplicar(["a"], Nenhum, Sim);
        Assert.Equal([("a", "ponto-necessario")], r.Falhas);
        Assert.Empty(a.Gravacoes);
        Assert.Null(armazem.Obter("a"));
    }

    [Fact]
    public void Ligar_Agressivo_ComPontoHoje_Grava()
    {
        var armazem = NovoArmazem();
        armazem.UltimoPonto = _relogio.Agora;
        var a = new AjusteFake("a", Nivel.Agressivo);
        var m = Motor(armazem, a);
        Assert.True(m.TemPontoHoje);
        var r = m.Aplicar(["a"], Nenhum, Sim);
        Assert.Equal(["a"], r.Sucesso);
        Assert.Equal("1", a.Atual["k"]);
    }

    [Fact]
    public void Lote_FalhaEmUm_OutrosContinuamEOriginalFicaSalvo()
    {
        var armazem = NovoArmazem();
        var ruim = new AjusteFake("ruim") { ExcecaoNoGravar = new InvalidOperationException("boom") };
        var bom = new AjusteFake("bom");
        var r = Motor(armazem, ruim, bom).Aplicar(["ruim", "bom"], Nenhum, Sim);
        Assert.Equal([("ruim", "boom")], r.Falhas);
        Assert.Equal(["bom"], r.Sucesso);
        Assert.Equal("1", bom.Atual["k"]);
        Assert.Equal("0", armazem.Obter("ruim")!.Original["k"]);
    }

    [Fact]
    public void Desligar_AdaptadorAusente_MarcaOrfaoEIgnora()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a");
        var b = new AjusteFake("b");
        var m = Motor(armazem, a, b);
        m.Aplicar(["a", "b"], Nenhum, Sim);
        a.ExcecaoNoGravar = new AdaptadorAusenteException();
        var r = m.Aplicar(Nenhum, ["a", "b"], Sim);
        Assert.Equal(["a"], r.Ignorados);
        Assert.Equal(["b"], r.Sucesso);
        Assert.True(armazem.Obter("a")!.Orfao);
        var disco = ArmazemEstado.Carregar(Path.Combine(_pasta, "estado.json"), out _);
        Assert.True(disco.Obter("a")!.Orfao);
    }

    [Fact]
    public void ReverterTudo_PulaOrfaosEIdsDesconhecidos()
    {
        var armazem = NovoArmazem();
        var a = new AjusteFake("a");
        var orf = new AjusteFake("orf");
        var m = Motor(armazem, a, orf);
        m.Aplicar(["a", "orf"], Nenhum, Sim);
        armazem.Definir("orf", armazem.Obter("orf")! with { Orfao = true });
        armazem.Definir("fantasma", new Backup(new() { ["k"] = "0" }, new() { ["k"] = "1" }, _relogio.Agora));
        var orfaoGravacoes = orf.Gravacoes.Count;

        var r = m.ReverterTudo(Sim);

        Assert.Equal(["a"], r.Sucesso);
        Assert.Equal(["fantasma"], r.Ignorados);
        Assert.Equal("0", a.Atual["k"]);
        Assert.Equal(orfaoGravacoes, orf.Gravacoes.Count);
        Assert.NotNull(armazem.Obter("orf"));
    }

    [Fact]
    public void Ler_OcultaQuemNaoSeAplica()
    {
        var a = new AjusteFake("a");
        var b = new AjusteFake("b") { RespostaSeAplica = _ => false };
        var lista = Motor(NovoArmazem(), a, b).Ler();
        Assert.Equal(["a"], lista.Select(e => e.Ajuste.Id));
        Assert.False(lista[0].Aplicado);
    }

    [Fact]
    public void PrecisaReiniciar_SoQuandoAjusteComReinicioTeveSucesso()
    {
        var armazem = NovoArmazem();
        var sem = new AjusteFake("sem");
        var com = new AjusteFake("com", exigeReinicio: true);
        var m = Motor(armazem, sem, com);
        Assert.False(m.Aplicar(["sem"], Nenhum, Sim).PrecisaReiniciar);
        Assert.True(m.Aplicar(["com"], Nenhum, Sim).PrecisaReiniciar);

        com.ExcecaoNoGravar = new InvalidOperationException("x");
        Assert.False(m.Aplicar(Nenhum, ["com"], Sim).PrecisaReiniciar);
    }

    private sealed class AjusteEspiao(AjusteFake interno, Action aoGravar) : IAjuste
    {
        public string Id => interno.Id;
        public string Nome => interno.Nome;
        public string Descricao => interno.Descricao;
        public Nivel Nivel => interno.Nivel;
        public bool ExigeReinicio => interno.ExigeReinicio;
        public bool SeAplica(Hardware hw) => interno.SeAplica(hw);
        public string? Aviso(Hardware hw) => null;
        public IReadOnlyDictionary<string, string?> LerValores() => interno.LerValores();
        public IReadOnlyDictionary<string, string?> ValoresOtimizados => interno.ValoresOtimizados;
        public IReadOnlyDictionary<string, string?> ValoresPadraoWindows => interno.ValoresPadraoWindows;
        public bool EstaAplicado(IReadOnlyDictionary<string, string?> a) => interno.EstaAplicado(a);
        public void Gravar(IReadOnlyDictionary<string, string?> v) { aoGravar(); interno.Gravar(v); }
    }
}
