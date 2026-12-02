using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class AjustesRede
{
    private static readonly string[] PalavrasEee = ["*EEE", "EEE", "EnableGreenEthernet", "AdvancedEEE", "EnableEEE"];

    public static IReadOnlyList<IAjuste> Criar(IRede rede, AdaptadorRede? adaptador)
    {
        if (adaptador is null) return [];
        var guid = adaptador.InterfaceGuid;
        var existentes = rede.Existe(guid)
            ? rede.LerPropriedades(guid).Select(p => p.Palavra).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

        return
        [
            new AjusteNic(rede, guid, "nic-economia-energia", "Desligar a economia de energia da placa de rede",
                "Desliga o Ethernet de Eficiência Energética, que coloca a placa em repouso entre pacotes. Ganho: menos picos de ping e latência. Risco: nenhum relevante; a placa gasta um pouco mais de energia.",
                Nivel.Seguro, PalavrasEee.Where(existentes.Contains).ToArray(), "0", "1"),

            new AjusteNic(rede, guid, "nic-interrupt-moderation", "Desligar a moderação de interrupções da placa de rede",
                "Faz a placa avisar o processador a cada pacote, sem agrupar. Ganho: menos latência de rede. Risco: usa um pouco mais de CPU, principalmente em downloads grandes.",
                Nivel.Agressivo, existentes.Contains("*InterruptModeration") ? ["*InterruptModeration"] : [], "0", "1"),

            new AjusteDns(rede, guid),
        ];
    }

    internal static string Chave(string guid, string sufixo) => $"{guid}|{sufixo}";
}

internal sealed class AjusteNic(
    IRede rede, string guid, string id, string nome, string descricao, Nivel nivel,
    string[] palavras, string otimizado, string padrao) : AjusteBase
{
    public override string Id => id;
    public override string Nome => nome;
    public override string Descricao => descricao;
    public override Nivel Nivel => nivel;
    public override bool SeAplica(Hardware hw) => palavras.Length > 0 && rede.Existe(guid);

    public override IReadOnlyDictionary<string, string?> ValoresOtimizados { get; } =
        Valores.De(palavras.Select(p => (AjustesRede.Chave(guid, p), (string?)otimizado)).ToArray());

    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; } =
        Valores.De(palavras.Select(p => (AjustesRede.Chave(guid, p), (string?)padrao)).ToArray());

    public override IReadOnlyDictionary<string, string?> LerValores()
    {
        if (!rede.Existe(guid)) throw new AdaptadorAusenteException();
        var atuais = rede.LerPropriedades(guid);
        return Valores.De(palavras.Select(p => (
            AjustesRede.Chave(guid, p),
            atuais.FirstOrDefault(x => string.Equals(x.Palavra, p, StringComparison.OrdinalIgnoreCase))?.Valor)).ToArray());
    }

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (!rede.Existe(guid)) throw new AdaptadorAusenteException();
        foreach (var p in palavras)
        {
            if (valores.GetValueOrDefault(AjustesRede.Chave(guid, p)) is { } v) rede.DefinirPropriedade(guid, p, v);
        }
    }
}

internal sealed class AjusteDns(IRede rede, string guid) : AjusteBase
{
    private readonly string _chave = AjustesRede.Chave(guid, "dns");

    public override string Id => "dns-cloudflare";
    public override string Nome => "Usar o DNS da Cloudflare";
    public override string Descricao =>
        "Troca o DNS da placa de rede para 1.1.1.1 e 1.0.0.1. Ganho: resolução de nomes mais rápida em muitas conexões. Risco: nenhum relevante; desfazer volta ao DNS automático.";
    public override Nivel Nivel => Nivel.Seguro;
    public override bool SeAplica(Hardware hw) => rede.Existe(guid);

    public override IReadOnlyDictionary<string, string?> ValoresOtimizados => Valores.De((_chave, "1.1.1.1,1.0.0.1"));
    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows => Valores.De((_chave, ""));

    public override IReadOnlyDictionary<string, string?> LerValores()
    {
        if (!rede.Existe(guid)) throw new AdaptadorAusenteException();
        return Valores.De((_chave, string.Join(",", rede.LerDns(guid))));
    }

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (!rede.Existe(guid)) throw new AdaptadorAusenteException();
        if (valores.GetValueOrDefault(_chave) is not { } v) return;
        rede.DefinirDns(guid, v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
