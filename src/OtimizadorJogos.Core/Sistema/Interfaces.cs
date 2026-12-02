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

/// <summary>Propriedade avançada da placa de rede. Palavra é o RegistryKeyword (não traduzido).</summary>
public record PropriedadeNic(string Palavra, string Valor);

public interface IRede
{
    bool Existe(string guid);
    IReadOnlyList<PropriedadeNic> LerPropriedades(string guid);
    void DefinirPropriedade(string guid, string palavra, string valor);
    /// <summary>Lista vazia quando o DNS é automático.</summary>
    IReadOnlyList<string> LerDns(string guid);
    /// <summary>Lista vazia volta para automático.</summary>
    void DefinirDns(string guid, IReadOnlyList<string> servidores);
}

public interface INvidia
{
    bool Disponivel { get; }
    /// <summary>Null quando o valor não está definido no perfil global.</summary>
    uint? LerGlobal(uint settingId);
    void GravarGlobal(uint settingId, uint valor);
    void RestaurarPadraoGlobal(uint settingId);
}
