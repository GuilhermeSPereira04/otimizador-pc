using System.Text.RegularExpressions;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class AjustesBcd
{
    public static IReadOnlyList<IAjuste> Criar(IComando cmd) =>
    [
        new AjusteBcd(cmd, "hypervisor-desligado", "Desligar o hipervisor do Windows",
            "Desliga o hipervisor na inicialização, o que tira a camada de virtualização de baixo do jogo. Ganho: de 5% a 10% de FPS e menos latência em alguns PCs. Risco: quebra recursos que dependem de virtualização; exige reiniciar.",
            Nivel.Agressivo, "hypervisorlaunchtype", "Off", null,
            hw => hw.VanguardInstalado
                ? "Quebra WSL2, Docker, Sandbox e emuladores Android. Valorant: o Vanguard pode exigir o hipervisor em alguns PCs; se aparecer erro VAN, religue este ajuste e reinicie."
                : "Quebra WSL2, Docker, Sandbox e emuladores Android."),

        new AjusteBcd(cmd, "relogio-padrao", "Relógio do sistema no padrão",
            "Remove a opção que força o relógio de plataforma (HPET), que pode ter sido ligada por dicas antigas de internet. Ganho: evita travadas e latência extra de temporizador. Risco: nenhum; exige reiniciar.",
            Nivel.Seguro, "useplatformclock", null, null, null),
    ];
}

internal sealed class AjusteBcd(
    IComando cmd, string id, string nome, string descricao, Nivel nivel,
    string elemento, string? otimizado, string? padrao, Func<Hardware, string?>? aviso) : AjusteBase
{
    private readonly Regex _regex = new($@"{elemento}\s+(\w+)", RegexOptions.IgnoreCase);

    public override string Id => id;
    public override string Nome => nome;
    public override string Descricao => descricao;
    public override Nivel Nivel => nivel;
    public override bool ExigeReinicio => true;
    public override bool SeAplica(Hardware hw) => true;
    public override string? Aviso(Hardware hw) => aviso?.Invoke(hw);

    public override IReadOnlyDictionary<string, string?> ValoresOtimizados { get; } = Valores.De((elemento, otimizado));
    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows { get; } = Valores.De((elemento, padrao));

    public override IReadOnlyDictionary<string, string?> LerValores()
    {
        var m = _regex.Match(cmd.Rodar("bcdedit", "/enum {current}"));
        return Valores.De((elemento, m.Success ? m.Groups[1].Value : null));
    }

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (!valores.TryGetValue(elemento, out var v)) return;
        if (v is null) cmd.Rodar("bcdedit", $"/deletevalue {{current}} {elemento}");
        else cmd.Rodar("bcdedit", $"/set {{current}} {elemento} {v}");
    }
}
