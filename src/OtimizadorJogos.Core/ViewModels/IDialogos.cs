namespace OtimizadorJogos.Core.ViewModels;

public interface IDialogos
{
    bool Confirmar(string titulo, string texto);
    void Informar(string texto);
}
