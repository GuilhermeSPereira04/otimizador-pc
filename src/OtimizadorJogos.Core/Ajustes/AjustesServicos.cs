using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class AjustesServicos
{
    public static IReadOnlyList<IAjuste> Criar(IServicos s) =>
    [
        new AjusteServico(s, "sysmain-desligado", "Desligar o SysMain (Superfetch)",
            "Desliga o serviço que pré-carrega programas na memória. Ganho: menos uso de disco e RAM em segundo plano; em SSD o pré-carregamento quase não faz diferença. Risco: programas podem abrir um pouco mais devagar na primeira vez.",
            "SysMain", "Disabled", "Automatic", soComSsd: true),

        new AjusteServico(s, "pesquisa-desligada", "Desligar a Pesquisa do Windows (indexação)",
            "Desliga a indexação de arquivos do Windows. Ganho: menos uso de disco e CPU em segundo plano. Risco: a busca do Windows e do Outlook fica mais lenta.",
            "WSearch", "Disabled", "AutomaticDelayed", soComSsd: false),
    ];
}

internal sealed class AjusteServico(
    IServicos servicos, string id, string nome, string descricao,
    string servico, string otimizado, string padrao, bool soComSsd) : AjusteBase
{
    public override string Id => id;
    public override string Nome => nome;
    public override string Descricao => descricao;
    public override Nivel Nivel => Nivel.Agressivo;
    public override bool SeAplica(Hardware hw) => (!soComSsd || hw.DiscoSistemaSsd) && servicos.Existe(servico);

    public override IReadOnlyDictionary<string, string?> ValoresOtimizados { get; } = Valores.De(("inicio", otimizado));
    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; } = Valores.De(("inicio", padrao));

    public override IReadOnlyDictionary<string, string?> LerValores() =>
        Valores.De(("inicio", servicos.LerInicio(servico)));

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (valores.GetValueOrDefault("inicio") is { } v) servicos.DefinirInicio(servico, v);
    }
}
