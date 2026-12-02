using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Tests.Fakes;

public class RedeFake : IRede
{
    public HashSet<string> Adaptadores { get; } = new();
    public Dictionary<string, Dictionary<string, string>> Propriedades { get; } = new();
    public Dictionary<string, List<string>> Dns { get; } = new();
    public List<string> Operacoes { get; } = new();

    public RedeFake ComAdaptador(string guid, params (string palavra, string valor)[] props)
    {
        Adaptadores.Add(guid);
        Propriedades[guid] = props.ToDictionary(p => p.palavra, p => p.valor);
        return this;
    }

    public bool Existe(string guid) => Adaptadores.Contains(guid);

    public IReadOnlyList<PropriedadeNic> LerPropriedades(string guid) =>
        Propriedades.GetValueOrDefault(guid)?.Select(p => new PropriedadeNic(p.Key, p.Value)).ToList() ?? [];

    public void DefinirPropriedade(string guid, string palavra, string valor)
    {
        Operacoes.Add($"{guid}|{palavra}={valor}");
        Propriedades[guid][palavra] = valor;
    }

    public IReadOnlyList<string> LerDns(string guid) => Dns.GetValueOrDefault(guid) ?? [];

    public void DefinirDns(string guid, IReadOnlyList<string> servidores)
    {
        Operacoes.Add($"{guid}|dns={string.Join(",", servidores)}");
        Dns[guid] = servidores.ToList();
    }
}
