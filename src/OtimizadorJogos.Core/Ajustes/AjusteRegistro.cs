using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public record ItemRegistro(string Chave, string Nome, string? Otimizado, string? Padrao);

/// <summary>Ajuste baseado em valores de registro. Chaves do dicionário: "&lt;Chave&gt;|&lt;Nome&gt;".</summary>
public class AjusteRegistro : AjusteBase
{
    private readonly IRegistro _reg;
    private readonly IReadOnlyList<ItemRegistro> _itens;
    private readonly Func<Hardware, string?>? _aviso;
    private readonly Func<IReadOnlyDictionary<string, string?>, bool>? _aplicado;

    public AjusteRegistro(string id, string nome, string descricao, Nivel nivel, bool exigeReinicio,
        IRegistro reg, IReadOnlyList<ItemRegistro> itens,
        Func<Hardware, string?>? aviso = null,
        Func<IReadOnlyDictionary<string, string?>, bool>? aplicado = null)
    {
        Id = id;
        Nome = nome;
        Descricao = descricao;
        Nivel = nivel;
        ExigeReinicio = exigeReinicio;
        _reg = reg;
        _itens = itens;
        _aviso = aviso;
        _aplicado = aplicado;
        ValoresOtimizados = Monta(i => i.Otimizado);
        ValoresPadraoWindows = Monta(i => i.Padrao);
    }

    public override string Id { get; }
    public override string Nome { get; }
    public override string Descricao { get; }
    public override Nivel Nivel { get; }
    public override bool ExigeReinicio { get; }
    public override IReadOnlyDictionary<string, string?> ValoresOtimizados { get; }
    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; }

    public override bool SeAplica(Hardware hw) => true;
    public override string? Aviso(Hardware hw) => _aviso?.Invoke(hw);

    public override IReadOnlyDictionary<string, string?> LerValores()
    {
        var d = new Dictionary<string, string?>();
        foreach (var i in _itens) d[Chave(i)] = _reg.Ler(i.Chave, i.Nome);
        return d;
    }

    public override bool EstaAplicado(IReadOnlyDictionary<string, string?> atuais)
        => _aplicado?.Invoke(atuais) ?? base.EstaAplicado(atuais);

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        foreach (var i in _itens)
        {
            if (!valores.TryGetValue(Chave(i), out var v)) continue;
            if (v is null) _reg.Apagar(i.Chave, i.Nome);
            else _reg.Gravar(i.Chave, i.Nome, v);
        }
    }

    private static string Chave(ItemRegistro i) => i.Chave + "|" + i.Nome;

    private IReadOnlyDictionary<string, string?> Monta(Func<ItemRegistro, string?> sel)
    {
        var d = new Dictionary<string, string?>();
        foreach (var i in _itens) d[Chave(i)] = sel(i);
        return d;
    }
}
