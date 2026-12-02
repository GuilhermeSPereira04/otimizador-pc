using System.Windows;
using OtimizadorJogos.Core.ViewModels;

namespace OtimizadorJogos.App;

public sealed class DialogosWpf : IDialogos
{
    private const string Titulo = "Otimizador de Jogos";

    public bool Confirmar(string titulo, string texto) =>
        MessageBox.Show(texto, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void Informar(string texto) =>
        MessageBox.Show(texto, Titulo, MessageBoxButton.OK, MessageBoxImage.Information);
}
