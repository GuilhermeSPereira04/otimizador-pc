namespace OtimizadorJogos.Core.Ajustes;

public static class LimpadorTemporarios
{
    /// <summary>Apaga o conteúdo das pastas e devolve os bytes liberados. Ignora o que estiver em uso ou sem permissão.</summary>
    public static long Limpar(IEnumerable<string> pastas)
    {
        long total = 0;
        foreach (var pasta in pastas)
        {
            if (!Directory.Exists(pasta)) continue;
            total += LimparPasta(new DirectoryInfo(pasta));
        }
        return total;
    }

    private static long LimparPasta(DirectoryInfo dir)
    {
        long total = 0;
        try
        {
            foreach (var f in dir.EnumerateFiles())
            {
                try
                {
                    var tam = f.Length;
                    f.Delete();
                    total += tam;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            foreach (var d in dir.EnumerateDirectories())
            {
                if (d.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                total += LimparPasta(d);
                try { d.Delete(false); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return total;
    }
}
