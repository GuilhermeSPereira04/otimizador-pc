using System.Management;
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

    /// <summary>Existe configuração de SR (WMI SystemRestoreConfig).</summary>
    public bool ProtecaoLigada()
    {
        try
        {
            using var s = new ManagementObjectSearcher(Escopo, new ObjectQuery("SELECT * FROM SystemRestoreConfig"));
            using var r = s.Get();
            return r.Count > 0;
        }
        catch { return false; }
    }

    public void LigarProtecao()
    {
        using var c = new ManagementClass(Escopo, new ManagementPath("SystemRestore"), null);
        using var args = c.GetMethodParameters("Enable");
        args["Drive"] = "C:\\";
        using var r = c.InvokeMethod("Enable", args, null);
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
