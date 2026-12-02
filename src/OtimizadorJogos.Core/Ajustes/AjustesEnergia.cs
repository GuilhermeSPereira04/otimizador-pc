using System.Globalization;
using System.Text.RegularExpressions;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class AjustesEnergia
{
    public static IReadOnlyList<IAjuste> Criar(IComando cmd) =>
    [
        new AjustePlanoEnergia(cmd),
        new AjusteProcessadorMaximo(cmd),
    ];
}

internal sealed class AjustePlanoEnergia(IComando cmd) : AjusteBase
{
    public const string AltoDesempenho = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    public const string UltimatePerformance = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    public const string Equilibrado = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string NomePlano = "Otimizador de Jogos";

    private static readonly Regex Guid = new(
        @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

    public override string Id => "plano-alto-desempenho";
    public override string Nome => "Plano de energia de alto desempenho";
    public override string Descricao =>
        "Troca o plano de energia para Alto desempenho, que não reduz a velocidade do processador. Ganho: menos quedas de FPS por economia de energia. Risco: mais consumo e calor, principalmente em notebooks.";
    public override Nivel Nivel => Nivel.Seguro;
    public override bool SeAplica(Hardware hw) => true;

    public override IReadOnlyDictionary<string, string?> ValoresOtimizados { get; } =
        Valores.De(("ativo", AltoDesempenho), ("criado", null));
    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; } =
        Valores.De(("ativo", Equilibrado), ("criado", null));

    public override IReadOnlyDictionary<string, string?> LerValores()
    {
        var ativo = Guid.Match(cmd.Rodar("powercfg", "/getactivescheme")).Value.ToLowerInvariant();
        if (ativo.Length == 0) throw new InvalidOperationException("Não foi possível ler o plano de energia ativo.");
        // A cópia criada pelo app conta como o plano otimizado; assim o valor lido depois de aplicar
        // bate com o "aplicado" guardado pelo motor. Ao desfazer, a cópia é achada pelo nome.
        if (ativo != AltoDesempenho && PlanoDoApp() == ativo) ativo = AltoDesempenho;
        return Valores.De(("ativo", ativo), ("criado", null));
    }

    public override bool EstaAplicado(IReadOnlyDictionary<string, string?> atuais)
    {
        var ativo = atuais.GetValueOrDefault("ativo")?.ToLowerInvariant();
        return ativo == AltoDesempenho || (ativo != null && ativo == PlanoDoApp());
    }

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        var ativo = valores.GetValueOrDefault("ativo")?.ToLowerInvariant();
        if (ativo is null) return;

        if (ativo == AltoDesempenho)
        {
            if (Planos().Any(p => p.Guid == AltoDesempenho))
            {
                cmd.Rodar("powercfg", $"/setactive {AltoDesempenho}");
                return;
            }
            var novo = Duplicar();
            cmd.Rodar("powercfg", $"/changename {novo} \"{NomePlano}\"");
            cmd.Rodar("powercfg", $"/setactive {novo}");
            return;
        }

        cmd.Rodar("powercfg", $"/setactive {ativo}");
        var criado = valores.GetValueOrDefault("criado") ?? PlanoDoApp();
        if (criado != null && criado != ativo) cmd.Rodar("powercfg", $"/delete {criado}");
    }

    private string Duplicar()
    {
        string saida;
        try { saida = cmd.Rodar("powercfg", $"-duplicatescheme {AltoDesempenho}"); }
        catch (InvalidOperationException) { saida = cmd.Rodar("powercfg", $"-duplicatescheme {UltimatePerformance}"); }
        var m = Guid.Match(saida);
        if (!m.Success) throw new InvalidOperationException("O powercfg não devolveu o GUID do plano duplicado.");
        return m.Value.ToLowerInvariant();
    }

    private List<(string Guid, string Nome)> Planos()
    {
        var lista = new List<(string, string)>();
        foreach (var linha in cmd.Rodar("powercfg", "/list").Split('\n'))
        {
            var g = Guid.Match(linha);
            if (!g.Success) continue;
            var ab = linha.IndexOf('(', g.Index + g.Length);
            var fe = linha.LastIndexOf(')');
            var nome = ab >= 0 && fe > ab ? linha[(ab + 1)..fe] : "";
            lista.Add((g.Value.ToLowerInvariant(), nome));
        }
        return lista;
    }

    private string? PlanoDoApp() => Planos().FirstOrDefault(p => p.Nome == NomePlano).Guid;
}

internal sealed class AjusteProcessadorMaximo(IComando cmd) : AjusteBase
{
    private static readonly Regex Hex = new(@"0x[0-9a-fA-F]{8}", RegexOptions.Compiled);

    public override string Id => "processador-maximo";
    public override string Nome => "Processador sempre a toda velocidade";
    public override string Descricao =>
        "Deixa o estado mínimo do processador em 100% e impede o estacionamento de núcleos no plano atual. Ganho: menos engasgos quando o jogo pede CPU de repente. Risco: mais consumo, calor e ruído, principalmente em notebooks.";
    public override Nivel Nivel => Nivel.Agressivo;
    public override bool SeAplica(Hardware hw) => true;

    public override IReadOnlyDictionary<string, string?> ValoresOtimizados { get; } =
        Valores.De(("procmin", "100"), ("cpmin", "100"));
    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; } =
        Valores.De(("procmin", "5"), ("cpmin", "0"));

    public override IReadOnlyDictionary<string, string?> LerValores() =>
        Valores.De(("procmin", LerAc("PROCTHROTTLEMIN")), ("cpmin", LerAc("CPMINCORES")));

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        Define("PROCTHROTTLEMIN", valores.GetValueOrDefault("procmin"));
        Define("CPMINCORES", valores.GetValueOrDefault("cpmin"));
        cmd.Rodar("powercfg", "/setactive SCHEME_CURRENT");
    }

    private void Define(string alias, string? n)
    {
        if (n is null) return;
        cmd.Rodar("powercfg", $"/setacvalueindex SCHEME_CURRENT SUB_PROCESSOR {alias} {n}");
    }

    /// <summary>
    /// A saída é localizada, então não procuramos o texto do índice. As duas últimas linhas com valor
    /// hexadecimal são sempre AC e DC (os limites mín./máx. vêm antes); o AC é o primeiro hex da penúltima.
    /// </summary>
    private string LerAc(string alias)
    {
        var saida = cmd.Rodar("powercfg", $"/qh SCHEME_CURRENT SUB_PROCESSOR {alias}");
        var comHex = saida.Split('\n').Where(l => Hex.IsMatch(l)).ToList();
        if (comHex.Count < 2) throw new InvalidOperationException($"Saída inesperada do powercfg para {alias}.");
        var hex = Hex.Match(comHex[^2]).Value;
        return int.Parse(hex[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            .ToString(CultureInfo.InvariantCulture);
    }
}
