using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Sistema;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class ServicoPontoRestauracaoTests : IDisposable
{
    private const string Chave = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    private const string Nome = "SystemRestorePointCreationFrequency";

    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "otj-" + Guid.NewGuid().ToString("N"));
    private readonly RelogioFake _relogio = new() { Agora = new(2026, 12, 2, 14, 2, 0, TimeSpan.Zero) };
    private readonly RegistroFake _reg = new();
    private readonly SistemaFake _sis = new();
    private readonly ArmazemEstado _armazem;

    public ServicoPontoRestauracaoTests()
    {
        _armazem = ArmazemEstado.Carregar(Path.Combine(_pasta, "estado.json"), out _);
    }

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
    }

    private class SistemaFake : IPontoRestauracao
    {
        public bool Ligada { get; set; } = true;
        public bool Resultado { get; set; } = true;
        public Exception? Excecao { get; set; }
        public Exception? ExcecaoAoLigar { get; set; }
        public int LigarChamadas { get; private set; }
        public List<string> Descricoes { get; } = new();
        public Action? AoCriar { get; set; }

        public bool ProtecaoLigada() => Ligada;
        public void LigarProtecao() { LigarChamadas++; if (ExcecaoAoLigar != null) throw ExcecaoAoLigar; Ligada = true; }
        public bool Criar(string descricao)
        {
            Descricoes.Add(descricao);
            AoCriar?.Invoke();
            if (Excecao != null) throw Excecao;
            return Resultado;
        }
    }

    private ServicoPontoRestauracao Servico() => new(_sis, _reg, _armazem, _relogio);

    [Fact]
    public void ProtecaoDesligada_SemPermissao_RetornaProtecaoDesligadaENaoCria()
    {
        _sis.Ligada = false;
        Assert.Equal(ResultadoPonto.ProtecaoDesligada, Servico().Criar(false));
        Assert.Equal(0, _sis.LigarChamadas);
        Assert.Empty(_sis.Descricoes);
        Assert.Empty(_reg.Operacoes);
    }

    [Fact]
    public void ProtecaoDesligada_ComPermissao_LigaECria()
    {
        _sis.Ligada = false;
        Assert.Equal(ResultadoPonto.Criado, Servico().Criar(true));
        Assert.Equal(1, _sis.LigarChamadas);
        Assert.Single(_sis.Descricoes);
    }

    [Fact]
    public void Criado_AtualizaUltimoPontoESalva()
    {
        Assert.Equal(ResultadoPonto.Criado, Servico().Criar(false));
        Assert.Equal(_relogio.Agora, _armazem.UltimoPonto);
        var disco = ArmazemEstado.Carregar(Path.Combine(_pasta, "estado.json"), out _);
        Assert.Equal(_relogio.Agora, disco.UltimoPonto);
    }

    [Fact]
    public void SistemaIgnorou_RetornaNaoCriadoENaoAtualizaUltimoPonto()
    {
        _sis.Resultado = false;
        Assert.Equal(ResultadoPonto.NaoCriado, Servico().Criar(false));
        Assert.Null(_armazem.UltimoPonto);
    }

    [Fact]
    public void Frequencia_ValorAusente_EApagadaDepois()
    {
        string? durante = null;
        _sis.AoCriar = () => durante = _reg.Ler(Chave, Nome);
        Servico().Criar(false);
        Assert.Equal("dword:0", durante);
        Assert.Null(_reg.Ler(Chave, Nome));
        Assert.Equal($"apagar {Chave}|{Nome}", _reg.Operacoes[^1]);
    }

    [Fact]
    public void Frequencia_ValorExistente_EhRestaurado()
    {
        _reg.Valores[(Chave, Nome)] = "dword:1440";
        string? durante = null;
        _sis.AoCriar = () => durante = _reg.Ler(Chave, Nome);
        Servico().Criar(false);
        Assert.Equal("dword:0", durante);
        Assert.Equal("dword:1440", _reg.Ler(Chave, Nome));
    }

    [Fact]
    public void Frequencia_RestauradaMesmoComExcecao()
    {
        _reg.Valores[(Chave, Nome)] = "dword:1440";
        _sis.Excecao = new InvalidOperationException("falhou");
        Assert.Throws<InvalidOperationException>(() => Servico().Criar(false));
        Assert.Equal("dword:1440", _reg.Ler(Chave, Nome));
        Assert.Null(_armazem.UltimoPonto);
    }

    [Fact]
    public void Descricao_TemFormatoDoSpec()
    {
        Servico().Criar(false);
        Assert.Equal("Otimizador de Jogos — antes de 02/12/2026 14:02", _sis.Descricoes[0]);
    }

    [Fact]
    public void CriarFalha_ComPermissao_LigaProtecaoETentaDeNovoUmaVez()
    {
        var chamadas = 0;
        _sis.AoCriar = () => { chamadas++; _sis.Resultado = chamadas > 1; };
        Assert.Equal(ResultadoPonto.Criado, Servico().Criar(true));
        Assert.Equal(1, _sis.LigarChamadas);
        Assert.Equal(2, chamadas);
    }

    [Fact]
    public void CriarFalha_SemPermissao_NaoLigaNemRepete()
    {
        _sis.Resultado = false;
        Assert.Equal(ResultadoPonto.NaoCriado, Servico().Criar(false));
        Assert.Equal(0, _sis.LigarChamadas);
        Assert.Single(_sis.Descricoes);
    }

    [Fact]
    public void LigarProtecaoFalha_RetornaNaoCriado()
    {
        _sis.Ligada = false;
        _sis.ExcecaoAoLigar = new InvalidOperationException("código 5");
        Assert.Equal(ResultadoPonto.NaoCriado, Servico().Criar(true));
        Assert.Empty(_sis.Descricoes);
    }
}
