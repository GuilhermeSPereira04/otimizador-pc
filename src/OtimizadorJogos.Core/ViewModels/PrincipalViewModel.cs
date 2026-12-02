using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;

namespace OtimizadorJogos.Core.ViewModels;

public class PrincipalViewModel : INotifyPropertyChanged
{
    private readonly MotorDeAjustes _motor;
    private readonly ServicoPontoRestauracao _ponto;
    private readonly IDialogos _dlg;
    private readonly Hardware _hw;
    private readonly Func<long> _limpar;
    private string _textoUltimoPonto = "";
    private string _textoPendentes = "";

    public PrincipalViewModel(MotorDeAjustes motor, ServicoPontoRestauracao ponto, IDialogos dlg,
        Hardware hw, DadosSistema dados, Func<long> limpar, bool soLer)
    {
        _motor = motor;
        _ponto = ponto;
        _dlg = dlg;
        _hw = hw;
        _limpar = limpar;
        SoLer = soLer;
        ResumoHardware = hw.Resumo;
        Verificacoes = Verificador.Avaliar(dados);
        Dicas = Verificador.Dicas(hw.TemNvidia);

        AplicarCmd = new Comando(Aplicar, () => !SoLer);
        ReverterTudoCmd = new Comando(ReverterTudo, () => !SoLer);
        CriarPontoCmd = new Comando(CriarPontoManual, () => !SoLer);
        LimparTempCmd = new Comando(LimparTemp, () => !SoLer);

        Recarregar();
    }

    public ObservableCollection<ItemAjusteViewModel> Seguros { get; } = new();
    public ObservableCollection<ItemAjusteViewModel> Agressivos { get; } = new();
    /// <summary>Ligado/NoSistema mantêm a semântica do ajuste ("aplicado" = desativado na inicialização).</summary>
    public ObservableCollection<ItemAjusteViewModel> Inicializacao { get; } = new();
    public IReadOnlyList<Verificacao> Verificacoes { get; }
    public IReadOnlyList<string> Dicas { get; }
    public string ResumoHardware { get; }
    public bool SoLer { get; }

    public string TextoUltimoPonto
    {
        get => _textoUltimoPonto;
        private set { _textoUltimoPonto = value; Notificar(nameof(TextoUltimoPonto)); }
    }

    public string TextoPendentes
    {
        get => _textoPendentes;
        private set { _textoPendentes = value; Notificar(nameof(TextoPendentes)); }
    }

    public ICommand AplicarCmd { get; }
    public ICommand ReverterTudoCmd { get; }
    public ICommand CriarPontoCmd { get; }
    public ICommand LimparTempCmd { get; }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notificar(string nome) => PropertyChanged?.Invoke(this, new(nome));

    private IEnumerable<ItemAjusteViewModel> Todos => Seguros.Concat(Agressivos).Concat(Inicializacao);

    private void Recarregar()
    {
        Seguros.Clear();
        Agressivos.Clear();
        Inicializacao.Clear();
        foreach (var e in _motor.Ler())
        {
            var item = new ItemAjusteViewModel(e.Ajuste, e.Aplicado, e.Ajuste.Aviso(_hw), SoLer);
            item.PropertyChanged += (_, _) => AtualizarPendentes();
            var destino = e.Ajuste.Id.StartsWith("inic:", StringComparison.Ordinal) ? Inicializacao
                : e.Ajuste.Nivel == Nivel.Agressivo ? Agressivos : Seguros;
            destino.Add(item);
        }
        AtualizarPendentes();
        AtualizarTextoUltimoPonto();
    }

    private void AtualizarTextoUltimoPonto() =>
        TextoUltimoPonto = _ponto.UltimoPonto is { } p
            ? "Último ponto de restauração: " + p.LocalDateTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
            : "Nenhum ponto de restauração criado pelo app.";

    private void AtualizarPendentes()
    {
        var pend = Todos.Where(i => i.Pendente).ToList();
        TextoPendentes = $"{pend.Count} mudanças pendentes · {pend.Count(i => i.Ajuste.ExigeReinicio)} pede(m) reinício";
    }

    private void Aplicar()
    {
        var pendentes = Todos.Where(i => i.Pendente).ToList();
        if (pendentes.Count == 0) return;
        var ligar = pendentes.Where(i => i.Ligado).ToList();
        var desligar = pendentes.Where(i => !i.Ligado).ToList();
        var agressivos = ligar.Where(i => i.Ajuste.Nivel == Nivel.Agressivo).ToList();

        foreach (var i in agressivos)
        {
            var texto = i.Ajuste.Descricao + (i.Aviso is null ? "" : "\n\n" + i.Aviso);
            if (!_dlg.Confirmar(i.Ajuste.Nome, texto)) return;
        }

        if (!_motor.TemPontoHoje)
        {
            if (agressivos.Count > 0)
            {
                if (!_dlg.Confirmar("Ponto de restauração necessário",
                        "Ajustes agressivos exigem um ponto de restauração de hoje. Criar agora?"))
                {
                    _dlg.Informar("Nada foi aplicado: é preciso um ponto de restauração para ajustes agressivos.");
                    return;
                }
                if (!TentarCriarPonto(out var motivo))
                {
                    _dlg.Informar("Nada foi aplicado: " + motivo);
                    return;
                }
            }
            else if (ligar.Count > 0 && _dlg.Confirmar("Criar ponto antes? (recomendado)",
                         "Criar um ponto de restauração antes de aplicar as mudanças?"))
            {
                if (!TentarCriarPonto(out var motivo))
                    _dlg.Informar("O ponto não foi criado (" + motivo + "). Aplicando mesmo assim.");
            }
        }

        var r = _motor.Aplicar(ligar.Select(i => i.Ajuste.Id).ToList(),
            desligar.Select(i => i.Ajuste.Id).ToList(), a => _dlg.Confirmar(a.Nome,
                "O valor foi alterado desde a aplicação. Desligar mesmo assim?"));
        Recarregar();
        Relatar(r);
    }

    private bool TentarCriarPonto(out string motivo)
    {
        motivo = "";
        var res = _ponto.Criar(false);
        if (res == ResultadoPonto.ProtecaoDesligada)
        {
            if (!_dlg.Confirmar("Proteção do sistema desligada",
                    "A Proteção do Sistema está desligada. Ligar e criar o ponto?"))
            {
                motivo = "a proteção do sistema está desligada.";
                return false;
            }
            res = _ponto.Criar(true);
        }
        if (res == ResultadoPonto.Criado) return true;
        motivo = "não foi possível criar o ponto de restauração.";
        return false;
    }

    private void CriarPontoManual()
    {
        if (TentarCriarPonto(out var motivo)) _dlg.Informar("Ponto de restauração criado.");
        else _dlg.Informar("Ponto não criado: " + motivo);
        AtualizarTextoUltimoPonto();
    }

    private void ReverterTudo()
    {
        if (!_dlg.Confirmar("Reverter tudo", "Desfazer todos os ajustes aplicados por este app?")) return;
        var r = _motor.ReverterTudo(a => _dlg.Confirmar(a.Nome,
            "O valor foi alterado desde a aplicação. Desligar mesmo assim?"));
        Recarregar();
        Relatar(r);
    }

    private void LimparTemp()
    {
        try
        {
            var bytes = _limpar();
            _dlg.Informar($"Liberados {bytes / (1024.0 * 1024.0):0.0} MB de arquivos temporários.");
        }
        catch (Exception ex)
        {
            _dlg.Informar("Não foi possível limpar os temporários: " + ex.Message);
        }
    }

    private void Relatar(ResultadoAplicacao r)
    {
        var linhas = new List<string>();
        if (r.Falhas.Count > 0)
            linhas.Add("Falhas: " + string.Join("; ", r.Falhas.Select(f => $"{f.Id} ({f.Erro})")));
        if (r.Ignorados.Count > 0)
            linhas.Add("Ignorados: " + string.Join(", ", r.Ignorados));
        if (r.PrecisaReiniciar)
            linhas.Add("Reinicie o computador para concluir.");
        if (linhas.Count > 0) _dlg.Informar(string.Join("\n", linhas));
    }
}
