using Microsoft.Win32;
using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

public class RegistroWindows : IRegistro
{
    private static (RegistryKey Raiz, string Sub) Dividir(string chave)
    {
        var i = chave.IndexOf('\\');
        var raiz = i < 0 ? chave : chave[..i];
        var sub = i < 0 ? "" : chave[(i + 1)..];
        var hive = raiz.ToUpperInvariant() switch
        {
            "HKEY_LOCAL_MACHINE" or "HKLM" => RegistryHive.LocalMachine,
            "HKEY_CURRENT_USER" or "HKCU" => RegistryHive.CurrentUser,
            "HKEY_CLASSES_ROOT" or "HKCR" => RegistryHive.ClassesRoot,
            "HKEY_USERS" or "HKU" => RegistryHive.Users,
            _ => throw new ArgumentException($"Raiz de registro desconhecida: {raiz}")
        };
        return (RegistryKey.OpenBaseKey(hive, RegistryView.Registry64), sub);
    }

    public string? Ler(string chave, string nome)
    {
        var (raiz, sub) = Dividir(chave);
        using (raiz)
        {
            using var k = raiz.OpenSubKey(sub, false);
            if (k is null) return null;
            var v = k.GetValue(nome, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (v is null) return null;
            return ValorRegistro.Codificar(v, k.GetValueKind(nome));
        }
    }

    public void Gravar(string chave, string nome, string valorCodificado)
    {
        var (valor, tipo) = ValorRegistro.Decodificar(valorCodificado);
        var (raiz, sub) = Dividir(chave);
        using (raiz)
        {
            using var k = raiz.CreateSubKey(sub, true);
            k.SetValue(nome, valor, tipo);
        }
    }

    public void Apagar(string chave, string nome)
    {
        var (raiz, sub) = Dividir(chave);
        using (raiz)
        {
            using var k = raiz.OpenSubKey(sub, true);
            k?.DeleteValue(nome, false);
        }
    }

    public IReadOnlyList<string> NomesDeValores(string chave)
    {
        var (raiz, sub) = Dividir(chave);
        using (raiz)
        {
            using var k = raiz.OpenSubKey(sub, false);
            return k is null ? Array.Empty<string>() : k.GetValueNames();
        }
    }
}
