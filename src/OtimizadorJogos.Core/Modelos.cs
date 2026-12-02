namespace OtimizadorJogos.Core;

public enum Nivel { Seguro, Agressivo }

public record AdaptadorRede(string Nome, string InterfaceGuid, string Descricao);

public record Hardware(
    bool CpuAmd,
    bool TemNvidia,
    bool DiscoSistemaSsd,
    AdaptadorRede? Adaptador,
    bool VanguardInstalado,
    string Resumo);

public static class Valores
{
    public static IReadOnlyDictionary<string, string?> De(params (string, string?)[] pares)
    {
        var d = new Dictionary<string, string?>();
        foreach (var (k, v) in pares) d[k] = v;
        return d;
    }

    public static bool Iguais(IReadOnlyDictionary<string, string?> a, IReadOnlyDictionary<string, string?> b)
    {
        if (a.Count != b.Count) return false;
        foreach (var (k, v) in a)
        {
            if (!b.TryGetValue(k, out var outro) || outro != v) return false;
        }
        return true;
    }
}

/// <summary>O alvo do backup (adaptador de rede, plano de energia...) não existe mais; o backup vira órfão.</summary>
public class AlvoAusenteException : Exception
{
    public AlvoAusenteException(string mensagem) : base(mensagem) { }
}

public class AdaptadorAusenteException : AlvoAusenteException
{
    public AdaptadorAusenteException() : base("Adaptador de rede não encontrado.") { }
    public AdaptadorAusenteException(string mensagem) : base(mensagem) { }
}
