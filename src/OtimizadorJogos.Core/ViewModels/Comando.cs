using System.Windows.Input;

namespace OtimizadorJogos.Core.ViewModels;

public sealed class Comando(Action executar, Func<bool>? podeExecutar = null) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => podeExecutar?.Invoke() ?? true;
    public void Execute(object? parameter) { if (CanExecute(parameter)) executar(); }
}
