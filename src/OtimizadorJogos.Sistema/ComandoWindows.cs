using System.Diagnostics;
using System.Text;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

/// <summary>Executa só binários de %WINDIR%\System32 (caminho absoluto), sem janela, com timeout de 60 s.</summary>
public class ComandoWindows : IComando
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);

    public static string ResolverExecutavel(string exe)
    {
        var nome = Path.GetFileName(exe);
        if (nome != exe) throw new ArgumentException($"Informe só o nome do executável: {exe}");
        if (!nome.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) nome += ".exe";
        var sys32 = Environment.SystemDirectory;
        var caminho = nome.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(sys32, "WindowsPowerShell", "v1.0", nome)
            : Path.Combine(sys32, nome);
        if (!File.Exists(caminho)) throw new FileNotFoundException($"Executável não encontrado: {caminho}");
        return caminho;
    }

    public ResultadoComando Executar(string exe, string args)
    {
        var psi = new ProcessStartInfo(ResolverExecutavel(exe), args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var p = new Process { StartInfo = psi };
        var saida = new StringBuilder();
        var trava = new object();
        p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (trava) saida.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (trava) saida.AppendLine(e.Data); };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        if (!p.WaitForExit(Limite))
        {
            try { p.Kill(true); } catch { }
            throw new TimeoutException($"'{exe} {args}' excedeu {Limite.TotalSeconds:0} s.");
        }
        p.WaitForExit(); // garante o esvaziamento dos buffers assíncronos
        lock (trava) return new ResultadoComando(p.ExitCode, saida.ToString());
    }
}
