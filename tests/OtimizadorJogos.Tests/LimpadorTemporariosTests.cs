using OtimizadorJogos.Core.Ajustes;

namespace OtimizadorJogos.Tests;

public sealed class LimpadorTemporariosTests : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "otj-teste-" + Guid.NewGuid().ToString("N"));
    private readonly string _raiz;

    public LimpadorTemporariosTests()
    {
        _raiz = Path.Combine(_base, "Temp");
        Directory.CreateDirectory(_raiz);
    }

    public void Dispose() { try { Directory.Delete(_base, true); } catch { } }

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

    [Fact]
    public void Limpar_PastaQueNaoSeChamaTemp_NaoApagaNada()
    {
        var dados = Path.Combine(_base, "MeusDados");
        Directory.CreateDirectory(dados);
        var arquivo = Path.Combine(dados, "importante.txt");
        File.WriteAllBytes(arquivo, new byte[20]);
        Assert.Equal(0, LimpadorTemporarios.Limpar([dados]));
        Assert.True(File.Exists(arquivo));
    }

    [Theory]
    [InlineData("TMP")]
    [InlineData("tmp")]
    [InlineData("temp")]
    public void EhPastaSegura_NomeTempOuTmp_Aceita(string nome) =>
        Assert.True(LimpadorTemporarios.EhPastaSegura(Path.Combine(_base, nome)));

    [Fact]
    public void EhPastaSegura_WindowsTemp_Aceita() =>
        Assert.True(LimpadorTemporarios.EhPastaSegura(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")));

    [Fact]
    public void EhPastaSegura_RaizDeUnidade_Recusa()
    {
        var raiz = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows))!;
        Assert.False(LimpadorTemporarios.EhPastaSegura(raiz));
        Assert.False(LimpadorTemporarios.EhPastaSegura(raiz.TrimEnd(Path.DirectorySeparatorChar)));
    }

    [Fact]
    public void EhPastaSegura_PerfilDoUsuarioEWindows_Recusa()
    {
        Assert.False(LimpadorTemporarios.EhPastaSegura(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
        Assert.False(LimpadorTemporarios.EhPastaSegura(Environment.GetFolderPath(Environment.SpecialFolder.Windows)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Temp")]
    [InlineData("..")]
    [InlineData("pasta-relativa")]
    public void EhPastaSegura_NaoAbsoluta_Recusa(string caminho) =>
        Assert.False(LimpadorTemporarios.EhPastaSegura(caminho));

    [Fact]
    public void EhPastaSegura_OutroNome_Recusa()
    {
        Assert.False(LimpadorTemporarios.EhPastaSegura(Path.Combine(_base, "Documentos")));
        Assert.False(LimpadorTemporarios.EhPastaSegura(null));
    }
}
