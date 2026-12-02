using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Sistema;
using OtimizadorJogos.Core.ViewModels;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class PrincipalViewModelTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "otj-" + Guid.NewGuid().ToString("N"));
    private readonly RelogioFake _relogio = new();
    private readonly RegistroFake _reg = new();
    private readonly PontoFake _sis = new();
    private readonly DialogosFake _dlg = new();
    private readonly ArmazemEstado _armazem;
    private static readonly Hardware Hw = new(false, false, true, null, false, "hw teste");
    private static readonly DadosSistema Dados = new(null, null, null, false, null);

    public PrincipalViewModelTests()
    {
        _armazem = ArmazemEstado.Carregar(Path.Combine(_pasta, "estado.json"), out _);
    }

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
    }

    private class PontoFake : IPontoRestauracao
    {
        public bool Ligada { get; set; } = true;
        public bool Resultado { get; set; } = true;
        public int Criacoes { get; private set; }
        public bool ProtecaoLigada() => Ligada;
        public void LigarProtecao() => Ligada = true;
        public bool Criar(string descricao) { Criacoes++; return Resultado; }
    }

    private class DialogosFake : IDialogos
    {
        public Queue<bool> Respostas { get; } = new();
        public List<string> Titulos { get; } = new();
        public List<string> Infos { get; } = new();
        public bool Confirmar(string titulo, string texto)
        {
            Titulos.Add(titulo);
            return Respostas.Dequeue();
        }
        public void Informar(string texto) => Infos.Add(texto);
    }

    private PrincipalViewModel Vm(bool soLer, params IAjuste[] ajustes)
    {
        var motor = new MotorDeAjustes(ajustes, Hw, _armazem, _relogio, new LogFake());
        var ponto = new ServicoPontoRestauracao(_sis, _reg, _armazem, _relogio);
        return new PrincipalViewModel(motor, ponto, _dlg, Hw, Dados, () => 0, soLer);
    }

    [Fact]
    public void Abrir_InterruptoresRefletemSistema()
    {
        var on = new AjusteFake("a", original: "1");
        var off = new AjusteFake("b");
        var agr = new AjusteFake("c", Nivel.Agressivo);
        var ini = new AjusteFake("inic:x", original: "1");
        var vm = Vm(false, on, off, agr, ini);

        Assert.Equal(["a", "b"], vm.Seguros.Select(i => i.Ajuste.Id));
        Assert.Equal(["c"], vm.Agressivos.Select(i => i.Ajuste.Id));
        Assert.Equal(["inic:x"], vm.Inicializacao.Select(i => i.Ajuste.Id));
        Assert.True(vm.Seguros[0].Ligado);
        Assert.True(vm.Seguros[0].NoSistema);
        Assert.False(vm.Seguros[1].Ligado);
        Assert.DoesNotContain(vm.Seguros.Concat(vm.Agressivos).Concat(vm.Inicializacao), i => i.Pendente);
        Assert.Equal("hw teste", vm.ResumoHardware);
        Assert.NotEmpty(vm.Dicas);
        Assert.NotEmpty(vm.Verificacoes);
    }

    [Fact]
    public void MudarInterruptor_ContaPendente()
    {
        var vm = Vm(false, new AjusteFake("a"), new AjusteFake("b"));
        vm.Seguros[0].Ligado = true;
        Assert.True(vm.Seguros[0].Pendente);
        Assert.StartsWith("1 mudanças pendentes", vm.TextoPendentes);
        vm.Seguros[0].Ligado = false;
        Assert.StartsWith("0 mudanças pendentes", vm.TextoPendentes);
    }

    [Fact]
    public void Aplicar_AgressivoSemPonto_PedeECriaPonto()
    {
        var agr = new AjusteFake("c", Nivel.Agressivo);
        var vm = Vm(false, agr);
        vm.Agressivos[0].Ligado = true;
        _dlg.Respostas.Enqueue(true); // aviso
        _dlg.Respostas.Enqueue(true); // ponto

        vm.AplicarCmd.Execute(null);

        Assert.Equal(1, _sis.Criacoes);
        Assert.Equal("1", agr.Atual["k"]);
        Assert.Contains("Ponto de restauração necessário", _dlg.Titulos);
        Assert.True(vm.Agressivos[0].NoSistema);
        Assert.StartsWith("Último ponto", vm.TextoUltimoPonto);
    }

    [Fact]
    public void Aplicar_AgressivoRecusaPonto_NaoAplicaNada()
    {
        var seg = new AjusteFake("a");
        var agr = new AjusteFake("c", Nivel.Agressivo);
        var vm = Vm(false, seg, agr);
        vm.Seguros[0].Ligado = true;
        vm.Agressivos[0].Ligado = true;
        _dlg.Respostas.Enqueue(true);
        _dlg.Respostas.Enqueue(false);

        vm.AplicarCmd.Execute(null);

        Assert.Equal(0, _sis.Criacoes);
        Assert.Equal("0", agr.Atual["k"]);
        Assert.Equal("0", seg.Atual["k"]);
        Assert.NotEmpty(_dlg.Infos);
    }

    [Fact]
    public void Aplicar_PontoNaoCriado_CancelaEInforma()
    {
        _sis.Resultado = false;
        var agr = new AjusteFake("c", Nivel.Agressivo);
        var vm = Vm(false, agr);
        vm.Agressivos[0].Ligado = true;
        _dlg.Respostas.Enqueue(true);
        _dlg.Respostas.Enqueue(true);

        vm.AplicarCmd.Execute(null);

        Assert.Equal("0", agr.Atual["k"]);
        Assert.Single(_dlg.Infos);
        Assert.Contains("Nada foi aplicado", _dlg.Infos[0]);
    }

    [Fact]
    public void Aplicar_SoSeguros_RecusaPonto_AplicaMesmoAssim()
    {
        var seg = new AjusteFake("a");
        var vm = Vm(false, seg);
        vm.Seguros[0].Ligado = true;
        _dlg.Respostas.Enqueue(false);

        vm.AplicarCmd.Execute(null);

        Assert.Equal(0, _sis.Criacoes);
        Assert.Equal("1", seg.Atual["k"]);
        Assert.Contains("Criar ponto antes? (recomendado)", _dlg.Titulos);
    }

    [Fact]
    public void Aplicar_RecusaAvisoAgressivo_CancelaTudo()
    {
        var seg = new AjusteFake("a");
        var agr = new AjusteFake("c", Nivel.Agressivo);
        var vm = Vm(false, seg, agr);
        vm.Seguros[0].Ligado = true;
        vm.Agressivos[0].Ligado = true;
        _dlg.Respostas.Enqueue(false);

        vm.AplicarCmd.Execute(null);

        Assert.Single(_dlg.Titulos);
        Assert.Equal("0", seg.Atual["k"]);
        Assert.Equal("0", agr.Atual["k"]);
        Assert.Equal(0, _sis.Criacoes);
    }

    [Fact]
    public void SoLer_DesabilitaComandos()
    {
        var vm = Vm(true, new AjusteFake("a"));
        Assert.True(vm.SoLer);
        Assert.False(vm.AplicarCmd.CanExecute(null));
        Assert.False(vm.ReverterTudoCmd.CanExecute(null));
        Assert.False(vm.LimparTempCmd.CanExecute(null));
        Assert.False(vm.CriarPontoCmd.CanExecute(null));
    }

    [Fact]
    public void TextoPendentes_ContaReinicio()
    {
        var vm = Vm(false, new AjusteFake("a", exigeReinicio: true), new AjusteFake("b"), new AjusteFake("c"));
        vm.Seguros[0].Ligado = true;
        vm.Seguros[1].Ligado = true;
        Assert.Equal("2 mudanças pendentes · 1 pede(m) reinício", vm.TextoPendentes);
    }

    [Fact]
    public void SoLer_InterruptoresNaoMudam()
    {
        var vm = Vm(true, new AjusteFake("a"));
        vm.Seguros[0].Ligado = true;
        Assert.False(vm.Seguros[0].Ligado);
        Assert.StartsWith("0 mudanças pendentes", vm.TextoPendentes);
    }

    [Fact]
    public void CriarPonto_MantemPendentes()
    {
        var vm = Vm(false, new AjusteFake("a"));
        vm.Seguros[0].Ligado = true;
        vm.CriarPontoCmd.Execute(null);
        Assert.Equal(1, _sis.Criacoes);
        Assert.True(vm.Seguros[0].Pendente);
        Assert.StartsWith("1 mudanças pendentes", vm.TextoPendentes);
    }
}
