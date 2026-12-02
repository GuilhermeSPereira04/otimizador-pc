using System.Globalization;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class AjustesNvidia
{
    // IDs e valores conferidos em NvApiDriverSettings.h (NVIDIA/nvapi). Ver docs/valores-conferidos.md.
    public const uint IdPreferredPstate = 0x1057EB71;
    public const uint IdTamanhoCacheShader = 0x00AC8497;
    public const uint IdPreRenderLimit = 0x007BA09E;

    public const uint PstatePreferirMaximo = 1;
    /// <summary>
    /// 0xFFFFFFFF = "Ilimitado" (limite máximo da faixa 0..0xFFFFFFFF do header). Evita depender da unidade do tamanho,
    /// que o header não declara, e nunca reduz o padrão do driver (0x4000).
    /// </summary>
    public const uint CacheShaderIlimitado = 0xFFFFFFFF;
    public const uint PreRenderLimitUm = 1;

    public static IReadOnlyList<IAjuste> Criar(INvidia nv) =>
    [
        new AjusteNvidia(nv, "nvidia-desempenho-maximo", "NVIDIA: preferir desempenho máximo",
            "Mantém a placa de vídeo NVIDIA nos clocks altos em vez de baixar quando a carga oscila. Ganho: menos quedas de FPS e frametime mais estável. Risco: a placa gasta mais energia e esquenta um pouco mais, mesmo com pouca carga.",
            IdPreferredPstate, PstatePreferirMaximo, null),

        new AjusteNvidia(nv, "nvidia-cache-shader", "NVIDIA: cache de shaders sem limite de tamanho",
            "Tira o limite de espaço em disco que o driver usa para guardar shaders já compilados (painel NVIDIA: Ilimitado). Ganho: menos travadas ao entrar em jogos e mapas, porque os shaders antigos não são descartados e recompilados. Risco: o cache pode crescer e ocupar vários GB de disco; desfazer volta ao padrão do driver.",
            IdTamanhoCacheShader, CacheShaderIlimitado, null),

        new AjusteNvidia(nv, "nvidia-baixa-latencia", "NVIDIA: modo de baixa latência",
            "Limita a 1 o número de quadros que a CPU prepara antes da placa de vídeo. Ganho: menos atraso entre o clique e a imagem. Risco: pode baixar um pouco o FPS médio em jogos limitados pela CPU.",
            IdPreRenderLimit, PreRenderLimitUm, "Jogos com Reflex (como Valorant) usam o Reflex no lugar deste ajuste."),
    ];
}

internal sealed class AjusteNvidia(
    INvidia nv, string id, string nome, string descricao, uint settingId, uint otimizado, string? aviso) : AjusteBase
{
    private readonly string _chave = settingId.ToString("X8", CultureInfo.InvariantCulture);

    public override string Id => id;
    public override string Nome => nome;
    public override string Descricao => descricao;
    public override Nivel Nivel => Nivel.Seguro;
    public override bool SeAplica(Hardware hw) => hw.TemNvidia && nv.Disponivel;
    public override string? Aviso(Hardware hw) => aviso;

    public override IReadOnlyDictionary<string, string?> ValoresOtimizados =>
        Valores.De((_chave, otimizado.ToString(CultureInfo.InvariantCulture)));

    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows => Valores.De((_chave, null));

    public override IReadOnlyDictionary<string, string?> LerValores() =>
        Valores.De((_chave, nv.LerGlobal(settingId)?.ToString(CultureInfo.InvariantCulture)));

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (!valores.TryGetValue(_chave, out var v)) return;
        if (v is null) nv.RestaurarPadraoGlobal(settingId);
        else nv.GravarGlobal(settingId, uint.Parse(v, CultureInfo.InvariantCulture));
    }
}
