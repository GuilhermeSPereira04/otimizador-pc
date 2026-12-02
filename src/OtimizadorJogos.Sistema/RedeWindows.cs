using System.Net;
using System.Text.RegularExpressions;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

public partial class RedeWindows : IRede
{
    private const string ChaveInterfaces = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\";

    private readonly IRegistro _reg;
    private readonly IComando _cmd;

    public RedeWindows(IRegistro? reg = null, IComando? cmd = null)
    {
        _reg = reg ?? new RegistroWindows();
        _cmd = cmd ?? new ComandoWindows();
    }

    [GeneratedRegex(@"^\{[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\}$")]
    private static partial Regex GuidRegex();

    [GeneratedRegex(@"^[A-Za-z0-9_*]+$")]
    private static partial Regex PalavraRegex();

    private static string Normalizar(string guid)
    {
        var g = guid.Trim();
        if (!g.StartsWith('{')) g = "{" + g + "}";
        if (!GuidRegex().IsMatch(g)) throw new ArgumentException($"GUID de interface inválido: {guid}");
        return g.ToUpperInvariant();
    }

    public bool Existe(string guid) =>
        Wmi.Consultar(Wmi.StandardCimv2, "SELECT InterfaceGuid FROM MSFT_NetAdapter")
            .Any(a => string.Equals(Wmi.Texto(a, "InterfaceGuid"), Normalizar(guid), StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<PropriedadeNic> LerPropriedades(string guid)
    {
        var g = Normalizar(guid);
        var lista = new List<PropriedadeNic>();
        foreach (var o in Wmi.Consultar(Wmi.StandardCimv2,
                     "SELECT InstanceID, RegistryKeyword, RegistryValue FROM MSFT_NetAdapterAdvancedPropertySettingData"))
        {
            var id = Wmi.Texto(o, "InstanceID");
            if (id is null || !id.StartsWith(g, StringComparison.OrdinalIgnoreCase)) continue;
            var palavra = Wmi.Texto(o, "RegistryKeyword");
            if (palavra is null) continue;
            var valor = o["RegistryValue"] is string[] v && v.Length > 0 ? v[0] : "";
            lista.Add(new PropriedadeNic(palavra, valor));
        }
        return lista;
    }

    private const string SelecionaAdaptador = "Get-NetAdapter | Where-Object { $_.InterfaceGuid -eq '{0}' }";

    private void PowerShell(string script)
    {
        var r = _cmd.Executar("powershell", $"-NoProfile -NonInteractive -Command \"{script}\"");
        if (r.Codigo != 0) throw new InvalidOperationException($"PowerShell terminou com código {r.Codigo}: {r.Saida.Trim()}");
    }

    public void DefinirPropriedade(string guid, string palavra, string valor)
    {
        var g = Normalizar(guid);
        if (!PalavraRegex().IsMatch(palavra)) throw new ArgumentException($"Palavra-chave inválida: {palavra}");
        if (!Regex.IsMatch(valor, @"^[A-Za-z0-9_.\-]*$")) throw new ArgumentException($"Valor inválido: {valor}");
        PowerShell($"{SelecionaAdaptador.Replace("{0}", g)} | Set-NetAdapterAdvancedProperty -RegistryKeyword '{palavra}' -RegistryValue '{valor}'");
    }

    public IReadOnlyList<string> LerDns(string guid)
    {
        var v = _reg.Ler(ChaveInterfaces + Normalizar(guid), "NameServer");
        if (v is null || !v.StartsWith("sz:")) return Array.Empty<string>();
        return v[3..].Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    public void DefinirDns(string guid, IReadOnlyList<string> servidores)
    {
        var g = Normalizar(guid);
        foreach (var s in servidores)
            if (!IPAddress.TryParse(s, out _)) throw new ArgumentException($"Endereço DNS inválido: {s}");
        var sel = SelecionaAdaptador.Replace("{0}", g);
        var acao = servidores.Count == 0
            ? "-ResetServerAddresses"
            : "-ServerAddresses (" + string.Join(",", servidores.Select(s => $"'{s}'")) + ")";
        PowerShell($"{sel} | ForEach-Object {{ Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex {acao} }}");
    }
}
