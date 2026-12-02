using System.ComponentModel;

namespace OtimizadorJogos.Core.ViewModels;

public class ItemAjusteViewModel : INotifyPropertyChanged
{
    private bool _ligado;

    public ItemAjusteViewModel(IAjuste ajuste, bool noSistema, string? aviso)
    {
        Ajuste = ajuste;
        NoSistema = noSistema;
        Aviso = aviso;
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
            if (_ligado == value) return;
            _ligado = value;
            PropertyChanged?.Invoke(this, new(nameof(Ligado)));
            PropertyChanged?.Invoke(this, new(nameof(Pendente)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
