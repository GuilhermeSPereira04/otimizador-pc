using System.Globalization;
using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Core.Sistema;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

/// <summary>powercfg com estado: planos, plano ativo e índices AC do processador.</summary>
public sealed class PowercfgComEstado : IComando
{
    public const string Alto = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    public const string Equilibrado = "381b4222-f694-41f0-9685-ff5bb260df2e";

    public sealed class Plano(string nome, int procmin, int cpmin)
    {
        public string Nome { get; set; } = nome;
        public int Procmin { get; set; } = procmin;
        public int Cpmin { get; set; } = cpmin;
    }

    public Dictionary<string, Plano> Planos { get; } = new();
    public string Ativo { get; set; } = Equilibrado;
    private int _contador;

    public PowercfgComEstado()
    {
        Planos[Equilibrado] = new Plano("Equilibrado", 5, 0);
    }

    private string Resolve(string p) => p == "SCHEME_CURRENT" ? Ativo : p;

    public ResultadoComando Executar(string exe, string args)
    {
        var t = args.Split(' ');
        switch (t[0])
        {
            case "/getactivescheme":
                return new(0, $"GUID do Esquema de Energia: {Ativo}  ({Planos[Ativo].Nome})\r\n");
            case "/list":
                return new(0, string.Concat(Planos.Select(p =>
                    $"GUID do Esquema de Energia: {p.Key}  ({p.Value.Nome}){(p.Key == Ativo ? " *" : "")}\r\n")));
            case "-duplicatescheme":
            {
                var novo = $"00000000-0000-0000-0000-{++_contador:D12}";
                Planos[novo] = new Plano("Alto desempenho", 100, 100);
                return new(0, $"GUID do Esquema de Energia: {novo}  (Alto desempenho)\r\n");
            }
            case "/changename":
                Planos[t[1]].Nome = args[(args.IndexOf('"') + 1)..^1];
                return new(0, "");
            case "/setactive":
                if (!Planos.ContainsKey(Resolve(t[1]))) return new(1, "plano inexistente");
                Ativo = Resolve(t[1]);
                return new(0, "");
            case "/delete":
                Planos.Remove(t[1]);
                return new(0, "");
            case "/setacvalueindex":
            {
                if (!Planos.TryGetValue(Resolve(t[1]), out var p)) return new(1, "plano inexistente");
                if (t[3] == "PROCTHROTTLEMIN") p.Procmin = int.Parse(t[4], CultureInfo.InvariantCulture);
                else p.Cpmin = int.Parse(t[4], CultureInfo.InvariantCulture);
                return new(0, "");
            }
            case "/qh":
            {
                if (!Planos.TryGetValue(Resolve(t[1]), out var p)) return new(1, "plano inexistente");
                var ac = t[3] == "PROCTHROTTLEMIN" ? p.Procmin : p.Cpmin;
                return new(0, $"      Mín: 0x00000000\r\n      Máx: 0x00000064\r\n    Índice AC: 0x{ac:X8}\r\n    Índice DC: 0x00000005\r\n");
            }
        }
        return new(0, "");
    }
}

public sealed class CorrecoesRevisaoTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "otj-cr-" + Guid.NewGuid().ToString("N"));
    private readonly LogFake _log = new();
    private int _confirmacoes;
    private static readonly Hardware Hw = new(false, false, true, null, false, "teste");

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
    }

    private ArmazemEstado NovoArmazem() => ArmazemEstado.Carregar(Path.Combine(_pasta, "estado.json"), out _);

    private bool Confirma(IAjuste _) { _confirmacoes++; return true; }

    private sealed class RelogioQueAvanca : IRelogio
    {
        private DateTimeOffset _t = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset Agora { get { _t = _t.AddSeconds(1); return _t; } }
    }

    // ---------- I1: Inicialização ----------

    [Fact]
    public void Inic_RelogioQueAvanca_ReverterNaoPedeConfirmacao()
    {
        const string runHkcu = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
        const string aprovado = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        var reg = new RegistroFake();
        reg.Valores[(runHkcu, "Discord")] = @"sz:C:\d.exe";
        var relogio = new RelogioQueAvanca();
        var armazem = NovoArmazem();

        IReadOnlyList<IAjuste> Catalogo() => Inicializacao.Listar(reg, relogio, []);
        var r1 = new MotorDeAjustes(Catalogo(), Hw, armazem, relogio, _log).Aplicar(["inic:Run:Discord"], [], Confirma);
        Assert.Equal(["inic:Run:Discord"], r1.Sucesso);
        Assert.Equal(armazem.Obter("inic:Run:Discord")!.Aplicado.Values.Single(), reg.Valores[(aprovado, "Discord")]);

        // Novo motor e nova instância do ajuste, como numa sessão posterior.
        var r2 = new MotorDeAjustes(Catalogo(), Hw, armazem, relogio, _log).ReverterTudo(Confirma);
        Assert.Equal(0, _confirmacoes);
        Assert.Equal(["inic:Run:Discord"], r2.Sucesso);
        Assert.False(reg.Valores.ContainsKey((aprovado, "Discord")));  // não havia valor antes: volta a ausente
    }

    // ---------- I2: processador-maximo x plano ----------

    private MotorDeAjustes MotorEnergia(PowercfgComEstado cmd, ArmazemEstado armazem)
    {
        armazem.UltimoPonto = new RelogioFake().Agora;
        return new MotorDeAjustes(AjustesEnergia.Criar(cmd), Hw, armazem, new RelogioFake(), _log);
    }

    [Fact]
    public void ProcMax_PlanoEPlanoNoMesmoLote_ReverterTudoNaoTocaEquilibradoNemPedeConflito()
    {
        var cmd = new PowercfgComEstado();
        var armazem = NovoArmazem();
        var r = MotorEnergia(cmd, armazem).Aplicar(["plano-alto-desempenho", "processador-maximo"], [], Confirma);
        Assert.Equal(["plano-alto-desempenho", "processador-maximo"], r.Sucesso);
        Assert.NotEqual(PowercfgComEstado.Equilibrado, cmd.Ativo);

        var rev = MotorEnergia(cmd, NovoArmazem()).ReverterTudo(Confirma);
        Assert.Equal(0, _confirmacoes);
        Assert.Empty(rev.Falhas);
        Assert.Equal(PowercfgComEstado.Equilibrado, cmd.Ativo);
        var eq = cmd.Planos[PowercfgComEstado.Equilibrado];
        Assert.Equal((5, 0), (eq.Procmin, eq.Cpmin));
    }

    [Fact]
    public void ProcMax_PlanoAltoExistente_ReverteNoPlanoRegistradoMesmoInativo()
    {
        var cmd = new PowercfgComEstado();
        cmd.Planos[PowercfgComEstado.Alto] = new PowercfgComEstado.Plano("Alto desempenho", 50, 0);
        var armazem = NovoArmazem();
        MotorEnergia(cmd, armazem).Aplicar(["plano-alto-desempenho", "processador-maximo"], [], Confirma);
        Assert.Equal(PowercfgComEstado.Alto, cmd.Ativo);
        Assert.Equal(100, cmd.Planos[PowercfgComEstado.Alto].Procmin);

        var rev = MotorEnergia(cmd, NovoArmazem()).ReverterTudo(Confirma);
        Assert.Equal(0, _confirmacoes);
        Assert.Empty(rev.Falhas);
        Assert.Equal(PowercfgComEstado.Equilibrado, cmd.Ativo);
        var alto = cmd.Planos[PowercfgComEstado.Alto];
        Assert.Equal((50, 0), (alto.Procmin, alto.Cpmin));
        var eq = cmd.Planos[PowercfgComEstado.Equilibrado];
        Assert.Equal((5, 0), (eq.Procmin, eq.Cpmin));
    }

    [Fact]
    public void ProcMax_AplicadoNoEquilibrado_PlanoAplicadoDepois_ReverteNoEquilibrado()
    {
        var cmd = new PowercfgComEstado();
        cmd.Planos[PowercfgComEstado.Alto] = new PowercfgComEstado.Plano("Alto desempenho", 50, 0);
        MotorEnergia(cmd, NovoArmazem()).Aplicar(["processador-maximo"], [], Confirma);
        var eq = cmd.Planos[PowercfgComEstado.Equilibrado];
        Assert.Equal((100, 100), (eq.Procmin, eq.Cpmin));

        MotorEnergia(cmd, NovoArmazem()).Aplicar(["plano-alto-desempenho"], [], Confirma);
        Assert.Equal(PowercfgComEstado.Alto, cmd.Ativo);

        var rev = MotorEnergia(cmd, NovoArmazem()).ReverterTudo(Confirma);
        Assert.Equal(0, _confirmacoes);
        Assert.Empty(rev.Falhas);
        Assert.Equal((5, 0), (eq.Procmin, eq.Cpmin));
        var alto = cmd.Planos[PowercfgComEstado.Alto];
        Assert.Equal((50, 0), (alto.Procmin, alto.Cpmin));
        Assert.Equal(PowercfgComEstado.Equilibrado, cmd.Ativo);
    }

    // ---------- I3: adaptador mudou ----------

    private const string Eth = "{ETH-1}";
    private const string Wifi = "{WIFI-2}";

    private static MotorDeAjustes MotorRede(RedeFake rede, string ativo, ArmazemEstado armazem, ILog log)
    {
        var adaptador = new AdaptadorRede(ativo, ativo, "x");
        return new MotorDeAjustes(AjustesRede.Criar(rede, adaptador),
            new Hardware(false, false, true, adaptador, false, "t"), armazem, new RelogioFake(), log);
    }

    [Fact]
    public void Rede_AdaptadorAtivoMudou_ReverteNoAdaptadorDoBackup()
    {
        var rede = new RedeFake().ComAdaptador(Eth, ("*EEE", "1")).ComAdaptador(Wifi, ("*EEE", "1"));
        rede.Dns[Wifi] = ["8.8.8.8"];
        var r = MotorRede(rede, Eth, NovoArmazem(), _log).Aplicar(["nic-economia-energia", "dns-cloudflare"], [], Confirma);
        Assert.Equal(2, r.Sucesso.Count);
        Assert.Equal("0", rede.Propriedades[Eth]["*EEE"]);

        var rev = MotorRede(rede, Wifi, NovoArmazem(), _log).ReverterTudo(Confirma);
        Assert.Equal(0, _confirmacoes);
        Assert.Equal(2, rev.Sucesso.Count);
        Assert.Equal("1", rede.Propriedades[Eth]["*EEE"]);
        Assert.Empty(rede.Dns[Eth]);
        Assert.Equal(["8.8.8.8"], rede.Dns[Wifi]);
        Assert.Equal("1", rede.Propriedades[Wifi]["*EEE"]);
        Assert.Empty(NovoArmazem().Ids);
    }

    [Fact]
    public void Rede_AdaptadorAtivoSemAPalavra_AindaReverteNoOriginal()
    {
        var rede = new RedeFake().ComAdaptador(Eth, ("*EEE", "1")).ComAdaptador(Wifi, ("Outra", "x"));
        MotorRede(rede, Eth, NovoArmazem(), _log).Aplicar(["nic-economia-energia"], [], Confirma);
        var rev = MotorRede(rede, Wifi, NovoArmazem(), _log).ReverterTudo(Confirma);
        Assert.Equal(["nic-economia-energia"], rev.Sucesso);
        Assert.Equal("1", rede.Propriedades[Eth]["*EEE"]);
    }

    [Fact]
    public void Rede_AdaptadorDoBackupSumiu_VirarOrfaoEMantemBackup()
    {
        var rede = new RedeFake().ComAdaptador(Eth, ("*EEE", "1")).ComAdaptador(Wifi, ("*EEE", "1"));
        MotorRede(rede, Eth, NovoArmazem(), _log).Aplicar(["nic-economia-energia", "dns-cloudflare"], [], Confirma);
        rede.Adaptadores.Remove(Eth);
        rede.Operacoes.Clear();

        var armazem = NovoArmazem();
        var rev = MotorRede(rede, Wifi, armazem, _log).ReverterTudo(Confirma);
        Assert.Equal(0, _confirmacoes);
        Assert.Empty(rev.Sucesso);
        Assert.Equal(["nic-economia-energia", "dns-cloudflare"], rev.Ignorados);
        Assert.Empty(rede.Operacoes);
        Assert.True(armazem.Obter("nic-economia-energia")!.Orfao);
        Assert.True(NovoArmazem().Obter("dns-cloudflare")!.Orfao);
    }

    // ---------- I5: Ler tolerante ----------

    private sealed class AjusteQueFalhaNaLeitura(string id) : IAjuste
    {
        public string Id => id;
        public string Nome => id;
        public string Descricao => id;
        public Nivel Nivel => Nivel.Seguro;
        public bool ExigeReinicio => false;
        public bool SeAplica(Hardware hw) => true;
        public string? Aviso(Hardware hw) => null;
        public IReadOnlyDictionary<string, string?> LerValores() => throw new InvalidOperationException("saida estranha");
        public IReadOnlyDictionary<string, string?> ValoresOtimizados => Valores.De(("k", "1"));
        public IReadOnlyDictionary<string, string?> ValoresPadraoWindows => Valores.De(("k", "0"));
        public bool EstaAplicado(IReadOnlyDictionary<string, string?> a) => false;
        public void Gravar(IReadOnlyDictionary<string, string?> v) { }
    }

    [Fact]
    public void Ler_UmAjusteFalha_OutrosContinuamEFalhaVaiParaOLog()
    {
        var bom = new AjusteFake("bom");
        var motor = new MotorDeAjustes([new AjusteQueFalhaNaLeitura("ruim"), bom], Hw, NovoArmazem(), new RelogioFake(), _log);
        var lista = motor.Ler();
        Assert.Equal(["bom"], lista.Select(e => e.Ajuste.Id));
        Assert.Contains(_log.Linhas, l => l.Contains("ruim") && l.Contains("saida estranha"));
    }
}
