using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

public class LogArquivo : ILog
{
    private readonly string _caminho;
    private readonly object _trava = new();

    public LogArquivo(string? caminho = null)
    {
        _caminho = caminho ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OtimizadorJogos", "log.txt");
    }

    public void Registrar(string linha)
    {
        try
        {
            lock (_trava)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_caminho)!);
                File.AppendAllText(_caminho, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {linha}{Environment.NewLine}");
            }
        }
        catch { /* log nunca derruba o app */ }
    }
}
