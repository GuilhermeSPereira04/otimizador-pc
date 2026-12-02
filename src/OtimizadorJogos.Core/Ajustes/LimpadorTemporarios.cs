namespace OtimizadorJogos.Core.Ajustes;

public static class LimpadorTemporarios
{
    /// <summary>
    /// Só aceita caminho absoluto de uma pasta chamada "Temp" ou "TMP" (ou exatamente %WINDIR%\Temp). Recusa raiz de unidade,
    /// o perfil do usuário e a pasta do Windows: TEMP/TMP mal configurados não podem virar "apague tudo".
    /// </summary>
    public static bool EhPastaSegura(string? pasta)
    {
        if (string.IsNullOrWhiteSpace(pasta) || !Path.IsPathRooted(pasta)) return false;
        string completo;
        try { completo = Path.GetFullPath(pasta).TrimEnd('\\', '/'); }
        catch (Exception) { return false; }

        var raiz = (Path.GetPathRoot(completo) ?? "").TrimEnd('\\', '/');
        if (completo.Length == 0 || completo.Equals(raiz, StringComparison.OrdinalIgnoreCase)) return false;

        var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\', '/');
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\', '/');
        if (completo.Equals(perfil, StringComparison.OrdinalIgnoreCase) ||
            completo.Equals(windows, StringComparison.OrdinalIgnoreCase)) return false;

        if (windows.Length > 0 && completo.Equals(windows + "\\Temp", StringComparison.OrdinalIgnoreCase)) return true;
        var nome = Path.GetFileName(completo);
        return nome.Equals("Temp", StringComparison.OrdinalIgnoreCase) || nome.Equals("TMP", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Apaga o conteúdo das pastas seguras e devolve os bytes liberados. Ignora o que estiver em uso ou sem permissão.</summary>
    public static long Limpar(IEnumerable<string> pastas)
    {
        long total = 0;
        foreach (var pasta in pastas)
        {
            if (!EhPastaSegura(pasta) || !Directory.Exists(pasta)) continue;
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
