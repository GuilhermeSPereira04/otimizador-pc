using OtimizadorJogos.Core;

namespace OtimizadorJogos.Tests;

public class ArmazemEstadoTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "otj-" + Guid.NewGuid().ToString("N"));
    private string Caminho => Path.Combine(_pasta, "estado.json");

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
    }

    [Fact]
    public void Carregar_BackupsNulo_TrataComoVazio()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(Caminho, "{\"Backups\": null}");
        var a = ArmazemEstado.Carregar(Caminho, out var aviso);
        Assert.Null(aviso);
        Assert.Empty(a.Ids);
        a.Definir("x", new Backup(new(), new(), DateTimeOffset.UnixEpoch));
        Assert.Single(a.Ids);
    }

    [Fact]
    public void Carregar_ArquivoAusente_ComecaVazio()
    {
        var a = ArmazemEstado.Carregar(Caminho, out var aviso);
        Assert.Null(aviso);
        Assert.Empty(a.Ids);
        Assert.Null(a.UltimoPonto);
    }

    [Fact]
    public void SalvarECarregar_PreservaTudo()
    {
        var data = new DateTimeOffset(2026, 12, 2, 10, 30, 0, TimeSpan.FromHours(-3));
        var ponto = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var a = ArmazemEstado.Carregar(Caminho, out _);
        a.Definir("x", new Backup(
            new Dictionary<string, string?> { ["k1"] = "dword:1", ["k2"] = null },
            new Dictionary<string, string?> { ["k1"] = "dword:0", ["k2"] = "sz:a" },
            data, Orfao: true));
        a.UltimoPonto = ponto;
        a.Salvar();

        var b = ArmazemEstado.Carregar(Caminho, out var aviso);
        Assert.Null(aviso);
        Assert.Equal(new[] { "x" }, b.Ids);
        Assert.Equal(ponto, b.UltimoPonto);
        var bk = b.Obter("x")!;
        Assert.Equal(2, bk.Original.Count);
        Assert.Equal("dword:1", bk.Original["k1"]);
        Assert.Null(bk.Original["k2"]);
        Assert.True(bk.Original.ContainsKey("k2"));
        Assert.Equal("sz:a", bk.Aplicado["k2"]);
        Assert.Equal(data, bk.Data);
        Assert.True(bk.Orfao);
    }

    [Fact]
    public void Remover_TiraDoArmazem()
    {
        var a = ArmazemEstado.Carregar(Caminho, out _);
        a.Definir("x", new Backup(new(), new(), DateTimeOffset.UnixEpoch));
        a.Remover("x");
        Assert.Null(a.Obter("x"));
        Assert.Empty(a.Ids);
    }

    [Fact]
    public void Carregar_JsonCorrompido_RenomeiaEAvisa()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(Caminho, "{lixo");
        var a = ArmazemEstado.Carregar(Caminho, out var aviso);
        Assert.NotNull(aviso);
        Assert.Empty(a.Ids);
        Assert.Equal("{lixo", File.ReadAllText(Caminho + ".corrompido"));
        Assert.False(File.Exists(Caminho));
    }

    [Fact]
    public void Salvar_NaoDeixaArquivoTemporario()
    {
        var a = ArmazemEstado.Carregar(Caminho, out _);
        a.Definir("x", new Backup(new(), new(), DateTimeOffset.UnixEpoch));
        a.Salvar();
        a.Salvar();
        Assert.Equal(new[] { Caminho }, Directory.GetFileSystemEntries(_pasta));
    }

    [Fact]
    public void Carregar_CriaPastaSeNaoExistir()
    {
        Assert.False(Directory.Exists(_pasta));
        ArmazemEstado.Carregar(Caminho, out _);
        Assert.True(Directory.Exists(_pasta));
    }
}
