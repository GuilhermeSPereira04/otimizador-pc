using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

/// <summary>Programas que iniciam com o Windows. "Aplicado" = desativado (primeiro byte ímpar em StartupApproved).</summary>
public static class Inicializacao
{
    private const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
    private const string RunHkcu = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunHklm = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    public static IReadOnlyList<IAjuste> Listar(IRegistro reg, IRelogio relogio, IReadOnlyList<string> arquivosPastaInicializar)
    {
        var lista = new List<IAjuste>();
        foreach (var n in reg.NomesDeValores(RunHkcu))
            lista.Add(new AjusteInicializacao(reg, relogio, "Run", n, $@"HKEY_CURRENT_USER\{Explorer}\Run"));
        foreach (var n in reg.NomesDeValores(RunHklm))
            lista.Add(new AjusteInicializacao(reg, relogio, "RunMachine", n, $@"HKEY_LOCAL_MACHINE\{Explorer}\Run"));
        foreach (var n in arquivosPastaInicializar)
            lista.Add(new AjusteInicializacao(reg, relogio, "Pasta", n, $@"HKEY_CURRENT_USER\{Explorer}\StartupFolder"));
        return lista;
    }
}

public class AjusteInicializacao(IRegistro reg, IRelogio relogio, string local, string entrada, string chaveAprovado) : AjusteBase
{
    private const string Padrao = "bin:020000000000000000000000";
    private string Chave => chaveAprovado + "|" + entrada;

    public override string Id => $"inic:{local}:{entrada}";
    public override string Nome => entrada;
    public override string Descricao =>
        "Impede que este programa abra sozinho quando o Windows inicia. Ganho: boot mais rápido e menos RAM/CPU em segundo plano. Risco: o programa não abre mais sozinho; dá para reativar aqui.";
    public override Nivel Nivel => Nivel.Seguro;
    public override bool SeAplica(Hardware hw) => true;

    public override IReadOnlyDictionary<string, string?> LerValores() =>
        Valores.De((Chave, reg.Ler(chaveAprovado, entrada)));

    private IReadOnlyDictionary<string, string?>? _otimizados;

    /// <summary>Calculado uma vez por instância: o FILETIME gravado e o guardado como "aplicado" precisam ser idênticos.</summary>
    public override IReadOnlyDictionary<string, string?> ValoresOtimizados =>
        _otimizados ??= Valores.De((Chave, "bin:03000000" + Convert.ToHexString(BitConverter.GetBytes(relogio.Agora.ToFileTime())).ToLowerInvariant()));

    public override IReadOnlyDictionary<string, string?> ValoresPadraoWindows => Valores.De((Chave, Padrao));

    public override bool EstaAplicado(IReadOnlyDictionary<string, string?> atuais)
    {
        if (!atuais.TryGetValue(Chave, out var v) || v is null || !v.StartsWith("bin:", StringComparison.Ordinal) || v.Length < 6)
            return false;
        return (Convert.ToByte(v.Substring(4, 2), 16) & 1) == 1;
    }

    public override void Gravar(IReadOnlyDictionary<string, string?> valores)
    {
        if (!valores.TryGetValue(Chave, out var v)) return;
        if (v is null) reg.Apagar(chaveAprovado, entrada);
        else reg.Gravar(chaveAprovado, entrada, v);
    }
}
