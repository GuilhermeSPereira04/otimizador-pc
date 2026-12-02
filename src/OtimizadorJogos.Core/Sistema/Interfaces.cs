namespace OtimizadorJogos.Core.Sistema;

public record ResultadoComando(int Codigo, string Saida);

public interface IRegistro
{
    string? Ler(string chave, string nome);
    void Gravar(string chave, string nome, string valorCodificado);
    void Apagar(string chave, string nome);
    IReadOnlyList<string> NomesDeValores(string chave);
}

public interface IComando
{
    ResultadoComando Executar(string exe, string args);
}

public interface IServicos
{
    /// <summary>"Automatic", "AutomaticDelayed", "Manual", "Disabled" ou null se o serviço não existir.</summary>
    string? LerInicio(string nome);
    void DefinirInicio(string nome, string inicio);
    bool Existe(string nome);
}

public interface IRelogio
{
    DateTimeOffset Agora { get; }
}

public interface ILog
{
    void Registrar(string linha);
}

public interface IPontoRestauracao
{
    bool ProtecaoLigada();
    void LigarProtecao();
    /// <summary>Verdadeiro só se o número de pontos de restauração aumentou.</summary>
    bool Criar(string descricao);
}
