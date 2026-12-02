using Microsoft.Win32;

namespace OtimizadorJogos.Core;

/// <summary>Codec de valores de registro como texto: dword:&lt;decimal&gt;, sz:&lt;texto&gt;, bin:&lt;hex&gt;. null = ausente.</summary>
public static class ValorRegistro
{
    public static string? Codificar(object? valor, RegistryValueKind tipo)
    {
        if (valor is null) return null;
        switch (tipo)
        {
            case RegistryValueKind.DWord:
                uint u = valor is uint uu ? uu : unchecked((uint)Convert.ToInt32(valor));
                return "dword:" + u.ToString(System.Globalization.CultureInfo.InvariantCulture);
            case RegistryValueKind.String:
                return "sz:" + (string)valor;
            case RegistryValueKind.Binary:
                return "bin:" + Convert.ToHexString((byte[])valor).ToLowerInvariant();
            default:
                throw new NotSupportedException($"Tipo de registro não suportado: {tipo}");
        }
    }

    public static (object Valor, RegistryValueKind Tipo) Decodificar(string codificado)
    {
        if (codificado.StartsWith("dword:", StringComparison.Ordinal))
        {
            var u = uint.Parse(codificado[6..], System.Globalization.CultureInfo.InvariantCulture);
            return (unchecked((int)u), RegistryValueKind.DWord);
        }
        if (codificado.StartsWith("sz:", StringComparison.Ordinal))
            return (codificado[3..], RegistryValueKind.String);
        if (codificado.StartsWith("bin:", StringComparison.Ordinal))
            return (Convert.FromHexString(codificado[4..]), RegistryValueKind.Binary);
        throw new FormatException($"Valor codificado inválido: {codificado}");
    }
}
