using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Tests.Fakes;

public class AjusteFake : IAjuste
{
    public Dictionary<string, string?> Atual { get; set; }
    public Exception? ExcecaoNoGravar { get; set; }
    public Func<Hardware, bool> RespostaSeAplica { get; set; } = _ => true;
    public List<IReadOnlyDictionary<string, string?>> Gravacoes { get; } = new();

    public AjusteFake(string id, Nivel nivel = Nivel.Seguro, bool exigeReinicio = false,
        string original = "0", string otimizado = "1", string padrao = "9")
    {
        Id = id;
        Nivel = nivel;
        ExigeReinicio = exigeReinicio;
        ValoresOtimizados = Valores.De(("k", otimizado));
        ValoresPadraoWindows = Valores.De(("k", padrao));
        Atual = new Dictionary<string, string?> { ["k"] = original };
    }

    public string Id { get; }
    public string Nome => Id;
    public string Descricao => Id;
    public Nivel Nivel { get; }
    public bool ExigeReinicio { get; }
    public bool SeAplica(Hardware hw) => RespostaSeAplica(hw);
    public string? Aviso(Hardware hw) => null;
    public IReadOnlyDictionary<string, string?> LerValores() => new Dictionary<string, string?>(Atual);
    public IReadOnlyDictionary<string, string?> ValoresOtimizados { get; }
    public IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; }
    public bool EstaAplicado(IReadOnlyDictionary<string, string?> atuais) => Valores.Iguais(atuais, ValoresOtimizados);

    public void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (ExcecaoNoGravar != null) throw ExcecaoNoGravar;
        Gravacoes.Add(valores);
        Atual = new Dictionary<string, string?>(valores);
    }
}

public class RelogioFake : IRelogio
{
    public DateTimeOffset Agora { get; set; } = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
}

public class LogFake : ILog
{
    public List<string> Linhas { get; } = new();
    public void Registrar(string linha) => Linhas.Add(linha);
}
