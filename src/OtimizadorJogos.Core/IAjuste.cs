namespace OtimizadorJogos.Core;

public interface IAjuste
{
    string Id { get; }
    string Nome { get; }
    string Descricao { get; }
    Nivel Nivel { get; }
    bool ExigeReinicio { get; }
    bool SeAplica(Hardware hw);
    string? Aviso(Hardware hw);
    IReadOnlyDictionary<string, string?> LerValores();
    IReadOnlyDictionary<string, string?> ValoresOtimizados { get; }
    IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; }
    bool EstaAplicado(IReadOnlyDictionary<string, string?> atuais);
    void Gravar(IReadOnlyDictionary<string, string?> valores);
}

public abstract class AjusteBase : IAjuste
{
    public abstract string Id { get; }
    public abstract string Nome { get; }
    public abstract string Descricao { get; }
    public abstract Nivel Nivel { get; }
    public virtual bool ExigeReinicio => false;
    public abstract bool SeAplica(Hardware hw);
    public virtual string? Aviso(Hardware hw) => null;
    public abstract IReadOnlyDictionary<string, string?> LerValores();
    public abstract IReadOnlyDictionary<string, string?> ValoresOtimizados { get; }
    public abstract IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; }
    public virtual bool EstaAplicado(IReadOnlyDictionary<string, string?> atuais)
        => Valores.Iguais(atuais, ValoresOtimizados);
    public abstract void Gravar(IReadOnlyDictionary<string, string?> valores);
}
