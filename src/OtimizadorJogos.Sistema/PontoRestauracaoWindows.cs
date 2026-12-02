using System.Management;
using Microsoft.Win32;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

public class PontoRestauracaoWindows : IPontoRestauracao
{
    private static readonly ManagementScope Escopo = new(@"\\.\root\default");

    private static int Contar()
    {
        using var s = new ManagementObjectSearcher(Escopo, new ObjectQuery("SELECT * FROM SystemRestore"));
        using var r = s.Get();
        return r.Count;
    }

    /// <summary>
    /// SR está ligada quando RPSessionInterval = 1 em HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore
    /// (0 = desligada). O singleton WMI SystemRestoreConfig existe mesmo com a proteção desligada, então não serve.
    /// Qualquer dúvida (valor ausente, erro de leitura) conta como DESLIGADA: o app então oferece ligar, e ligar é idempotente.
    /// </summary>
    public bool ProtecaoLigada()
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var k = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore");
            return k?.GetValue("RPSessionInterval") is int v && v == 1;
        }
        catch { return false; }
    }

    public void LigarProtecao()
    {
        using var c = new ManagementClass(Escopo, new ManagementPath("SystemRestore"), null);
        using var args = c.GetMethodParameters("Enable");
        args["Drive"] = "C:\\";
        using var r = c.InvokeMethod("Enable", args, null);
        var retorno = r?["ReturnValue"] is { } rv ? Convert.ToUInt32(rv) : 0u;
        if (retorno != 0) throw new InvalidOperationException($"Não foi possível ligar a Proteção do Sistema (código {retorno}).");
    }

    public bool Criar(string descricao)
    {
        var antes = Contar();
        using var c = new ManagementClass(Escopo, new ManagementPath("SystemRestore"), null);
        using var args = c.GetMethodParameters("CreateRestorePoint");
        args["Description"] = descricao;
        args["RestorePointType"] = 12;
        args["EventType"] = 100;
        using var r = c.InvokeMethod("CreateRestorePoint", args, null);
        return Contar() > antes;
    }
}
