using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class AjustesRede
{
    private static readonly string[] PalavrasEee = ["*EEE", "EEE", "EnableGreenEthernet", "AdvancedEEE", "EnableEEE"];

    public static IReadOnlyList<IAjuste> Criar(IRede rede, AdaptadorRede? adaptador)
    {
        if (adaptador is null) return [];
        var guid = adaptador.InterfaceGuid;
        HashSet<string> existentes;
        try
        {
            existentes = rede.Existe(guid)
                ? rede.LerPropriedades(guid).Select(p => p.Palavra).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : [];
        }
        catch (Exception)
        {
            // Falha ao consultar a placa (WMI/PowerShell): sem propriedades, só o DNS fica disponível.
            existentes = [];
        }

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

    /// <summary>Separa "guid|sufixo". O backup guarda o adaptador na própria chave; é ele que o desfazer usa.</summary>
    internal static (string Guid, string Sufixo) Separar(string chave)
    {
        var i = chave.IndexOf('|');
        return i < 0 ? (chave, "") : (chave[..i], chave[(i + 1)..]);
    }
}

internal sealed class AjusteNic(
    IRede rede, string guid, string id, string nome, string descricao, Nivel nivel,
    string[] palavras, string otimizado, string padrao) : AjusteBase, IAjusteContextual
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

    public IReadOnlyDictionary<string, string?> LerValoresPara(IReadOnlyDictionary<string, string?> referencia)
    {
        var alvos = referencia.Keys.Select(AjustesRede.Separar).ToList();
        foreach (var g in alvos.Select(a => a.Guid).Distinct())
            if (!rede.Existe(g)) throw new AdaptadorAusenteException();
        return Valores.De(alvos.Select(a => (
            AjustesRede.Chave(a.Guid, a.Sufixo),
            rede.LerPropriedades(a.Guid)
                .FirstOrDefault(x => string.Equals(x.Palavra, a.Sufixo, StringComparison.OrdinalIgnoreCase))?.Valor)).ToArray());
    }

    /// <summary>Grava no adaptador indicado pelas chaves dos valores (o do backup), não no ativo agora.</summary>
    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        var alvos = valores.Keys.Select(AjustesRede.Separar).Select(a => a.Guid).Distinct().ToList();
        if (alvos.Count == 0) alvos.Add(guid);
        foreach (var g in alvos)
            if (!rede.Existe(g)) throw new AdaptadorAusenteException();
        foreach (var (chave, v) in valores)
        {
            if (v is null) continue;
            var (g, palavra) = AjustesRede.Separar(chave);
            rede.DefinirPropriedade(g, palavra, v);
        }
    }
}

internal sealed class AjusteDns(IRede rede, string guid) : AjusteBase, IAjusteContextual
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

    public IReadOnlyDictionary<string, string?> LerValoresPara(IReadOnlyDictionary<string, string?> referencia)
    {
        var chave = referencia.Keys.FirstOrDefault() ?? _chave;
        var g = AjustesRede.Separar(chave).Guid;
        if (!rede.Existe(g)) throw new AdaptadorAusenteException();
        return Valores.De((chave, string.Join(",", rede.LerDns(g))));
    }

    /// <summary>Grava no adaptador indicado pela chave dos valores (o do backup), não no ativo agora.</summary>
    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (valores.Count == 0) return;
        var (chave, v) = valores.First();
        var g = AjustesRede.Separar(chave).Guid;
        if (!rede.Existe(g)) throw new AdaptadorAusenteException();
        if (v is null) return;
        rede.DefinirDns(g, v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
