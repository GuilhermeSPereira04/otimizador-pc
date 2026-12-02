using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Tests.Fakes;

/// <summary>Devolve a saída gravada para cada argumento (texto exato) e registra as chamadas como "exe args".</summary>
public class ComandoFake : IComando
{
    public Dictionary<string, ResultadoComando> Respostas { get; } = new();
    public List<string> Chamadas { get; } = new();

    public ComandoFake Responde(string args, string saida, int codigo = 0)
    {
        Respostas[args] = new ResultadoComando(codigo, saida);
        return this;
    }

    public ResultadoComando Executar(string exe, string args)
    {
        Chamadas.Add($"{exe} {args}");
        return Respostas.GetValueOrDefault(args) ?? new ResultadoComando(0, "");
    }

    public static string Fixture(string nome) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", nome));
}

public class ServicosFake : IServicos
{
    public Dictionary<string, string> Inicios { get; } = new();
    public List<string> Operacoes { get; } = new();

    public string? LerInicio(string nome) => Inicios.GetValueOrDefault(nome);
    public bool Existe(string nome) => Inicios.ContainsKey(nome);

    public void DefinirInicio(string nome, string inicio)
    {
        Operacoes.Add($"{nome}={inicio}");
        Inicios[nome] = inicio;
    }
}
