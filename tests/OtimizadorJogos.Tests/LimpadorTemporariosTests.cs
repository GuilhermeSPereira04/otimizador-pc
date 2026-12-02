using OtimizadorJogos.Core.Ajustes;

namespace OtimizadorJogos.Tests;

public sealed class LimpadorTemporariosTests : IDisposable
{
    private readonly string _raiz = Path.Combine(Path.GetTempPath(), "otj-teste-" + Guid.NewGuid().ToString("N"));

    public LimpadorTemporariosTests() => Directory.CreateDirectory(_raiz);
    public void Dispose() { try { Directory.Delete(_raiz, true); } catch { } }

    [Fact]
    public void Limpar_ApagaEContaBytes()
    {
        File.WriteAllBytes(Path.Combine(_raiz, "a.tmp"), new byte[100]);
        Directory.CreateDirectory(Path.Combine(_raiz, "sub"));
        File.WriteAllBytes(Path.Combine(_raiz, "sub", "b.tmp"), new byte[50]);
        Assert.Equal(150, LimpadorTemporarios.Limpar([_raiz]));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_raiz));
    }

    [Fact]
    public void Limpar_ArquivoEmUso_Ignora()
    {
        var emUso = Path.Combine(_raiz, "uso.tmp");
        File.WriteAllBytes(Path.Combine(_raiz, "livre.tmp"), new byte[10]);
        using (var fs = new FileStream(emUso, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(new byte[40]);
            fs.Flush();
            Assert.Equal(10, LimpadorTemporarios.Limpar([_raiz]));
        }
        Assert.True(File.Exists(emUso));
    }

    [Fact]
    public void Limpar_PastaInexistente_Zero() =>
        Assert.Equal(0, LimpadorTemporarios.Limpar([Path.Combine(_raiz, "nao-existe")]));
}
