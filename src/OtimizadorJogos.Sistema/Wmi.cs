using System.Management;

namespace OtimizadorJogos.Sistema;

/// <summary>Consultas WMI somente leitura. Lança em caso de erro; quem chama decide o que fazer.</summary>
internal static class Wmi
{
    public const string Cimv2 = @"root\cimv2";
    public const string Storage = @"root\Microsoft\Windows\Storage";
    public const string StandardCimv2 = @"root\StandardCimv2";

    public static List<ManagementBaseObject> Consultar(string escopo, string wql)
    {
        using var s = new ManagementObjectSearcher(escopo, wql);
        var lista = new List<ManagementBaseObject>();
        foreach (var o in s.Get()) lista.Add(o);
        return lista;
    }

    public static string? Texto(ManagementBaseObject o, string prop) => o[prop]?.ToString();

    public static long? Numero(ManagementBaseObject o, string prop)
    {
        var v = o[prop];
        if (v is null) return null;
        try { return Convert.ToInt64(v, System.Globalization.CultureInfo.InvariantCulture); }
        catch { return null; }
    }
}
