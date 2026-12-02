using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Tests.Fakes;

public class RegistroFake : IRegistro
{
    public Dictionary<(string Chave, string Nome), string> Valores { get; } = new();
    public List<string> Operacoes { get; } = new();

    public string? Ler(string chave, string nome) => Valores.GetValueOrDefault((chave, nome));

    public void Gravar(string chave, string nome, string valorCodificado)
    {
        Operacoes.Add($"gravar {chave}|{nome}={valorCodificado}");
        Valores[(chave, nome)] = valorCodificado;
    }

    public void Apagar(string chave, string nome)
    {
        Operacoes.Add($"apagar {chave}|{nome}");
        Valores.Remove((chave, nome));
    }

    public IReadOnlyList<string> NomesDeValores(string chave) =>
        Valores.Keys.Where(k => k.Chave == chave).Select(k => k.Nome).ToList();
}
