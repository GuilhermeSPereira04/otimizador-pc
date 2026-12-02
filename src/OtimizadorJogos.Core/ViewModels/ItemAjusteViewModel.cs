using System.ComponentModel;

namespace OtimizadorJogos.Core.ViewModels;

public class ItemAjusteViewModel : INotifyPropertyChanged
{
    private bool _ligado;
    private readonly bool _somenteLeitura;

    public ItemAjusteViewModel(IAjuste ajuste, bool noSistema, string? aviso, bool somenteLeitura = false)
    {
        Ajuste = ajuste;
        NoSistema = noSistema;
        Aviso = aviso;
        _somenteLeitura = somenteLeitura;
        _ligado = noSistema;
    }

    public IAjuste Ajuste { get; }
    public bool NoSistema { get; }
    public string? Aviso { get; }
    public bool Pendente => Ligado != NoSistema;

    /// <summary>Estado desejado pelo usuário.</summary>
    public bool Ligado
    {
        get => _ligado;
        set
        {
            if (_somenteLeitura || _ligado == value) return;
            _ligado = value;
            PropertyChanged?.Invoke(this, new(nameof(Ligado)));
            PropertyChanged?.Invoke(this, new(nameof(Pendente)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
