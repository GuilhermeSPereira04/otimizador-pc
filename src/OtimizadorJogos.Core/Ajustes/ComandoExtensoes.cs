using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

internal static class ComandoExtensoes
{
    /// <summary>Executa e lança <see cref="InvalidOperationException"/> se o código de saída não for zero.</summary>
    public static string Rodar(this IComando cmd, string exe, string args)
    {
        var r = cmd.Executar(exe, args);
        if (r.Codigo != 0)
            throw new InvalidOperationException($"'{exe} {args}' terminou com código {r.Codigo}: {r.Saida.Trim()}");
        return r.Saida;
    }
}
