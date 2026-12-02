using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Core.Sistema;
using OtimizadorJogos.Tests.Fakes;

namespace OtimizadorJogos.Tests;

public class AjustesEnergiaTests
{
    private const string Alto = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private const string Equilibrado = "381b4222-f694-41f0-9685-ff5bb260df2e";
    private const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    private const string Novo = "11111111-2222-3333-4444-555555555555";

    private readonly ComandoFake _cmd = new();
    private IAjuste Pega(string id) => AjustesEnergia.Criar(_cmd).Single(a => a.Id == id);

    private static string Lista(params (string Guid, string Nome, bool Ativo)[] planos) =>
        "Esquemas de Energia Existentes (* Ativos)\r\n-----------------------------------\r\n" +
        string.Concat(planos.Select(p => $"GUID do Esquema de Energia: {p.Guid}  ({p.Nome}){(p.Ativo ? " *" : "")}\r\n"));

    private static string Ativo(string guid, string nome) => $"GUID do Esquema de Energia: {guid}  ({nome})\r\n";

    [Fact]
    public void Plano_SaidaEmPortugues_LeGuid()
    {
        _cmd.Responde("/getactivescheme", ComandoFake.Fixture("powercfg-getactivescheme.txt"))
            .Responde("/list", ComandoFake.Fixture("powercfg-list.txt"));
        var v = Pega("plano-alto-desempenho").LerValores();
        Assert.Equal(Alto, v["ativo"]);
        Assert.Null(v["criado"]);
    }

    [Fact]
    public void Plano_Existe_SoAtiva()
    {
        _cmd.Responde("/list", Lista((Equilibrado, "Equilibrado", true), (Alto, "Alto desempenho", false)));
        Pega("plano-alto-desempenho").Gravar(Valores.De(("ativo", Alto), ("criado", null)));
        Assert.Equal([$"powercfg /list", $"powercfg /setactive {Alto}"], _cmd.Chamadas);
    }

    [Fact]
    public void Plano_Ausente_DuplicaRenomeiaEAtiva()
    {
        _cmd.Responde("/list", Lista((Equilibrado, "Equilibrado", true)))
            .Responde($"-duplicatescheme {Alto}", Ativo(Novo, "Alto desempenho"));
        Pega("plano-alto-desempenho").Gravar(Valores.De(("ativo", Alto), ("criado", null)));
        Assert.Equal(
        [
            "powercfg /list",
            $"powercfg -duplicatescheme {Alto}",
            $"powercfg /changename {Novo} \"Otimizador de Jogos\"",
            $"powercfg /setactive {Novo}",
        ], _cmd.Chamadas);
    }

    [Fact]
    public void Plano_DuplicarFalha_UsaUltimate()
    {
        _cmd.Responde("/list", Lista((Equilibrado, "Equilibrado", true)))
            .Responde($"-duplicatescheme {Alto}", "erro", 1)
            .Responde($"-duplicatescheme {Ultimate}", Ativo(Novo, "Desempenho Máximo"));
        Pega("plano-alto-desempenho").Gravar(Valores.De(("ativo", Alto), ("criado", null)));
        Assert.Contains($"powercfg -duplicatescheme {Ultimate}", _cmd.Chamadas);
        Assert.Contains($"powercfg /changename {Novo} \"Otimizador de Jogos\"", _cmd.Chamadas);
        Assert.Equal($"powercfg /setactive {Novo}", _cmd.Chamadas[^1]);
    }

    [Fact]
    public void Plano_Desfazer_AtivaOriginalEApagaCriado()
    {
        Pega("plano-alto-desempenho").Gravar(Valores.De(("ativo", Equilibrado), ("criado", Novo)));
        Assert.Equal([$"powercfg /setactive {Equilibrado}", $"powercfg /delete {Novo}"], _cmd.Chamadas);
    }

    [Fact]
    public void Plano_Desfazer_SemCriadoNoBackup_ApagaPlanoDoAppPeloNome()
    {
        _cmd.Responde("/list", Lista((Equilibrado, "Equilibrado", false), (Novo, "Otimizador de Jogos", true)));
        Pega("plano-alto-desempenho").Gravar(Valores.De(("ativo", Equilibrado), ("criado", null)));
        Assert.Equal([$"powercfg /setactive {Equilibrado}", "powercfg /list", $"powercfg /delete {Novo}"], _cmd.Chamadas);
    }

    [Fact]
    public void Plano_CopiaDoApp_CountComoAplicadoELeComoOtimizado()
    {
        var lista = Lista((Equilibrado, "Equilibrado", false), (Novo, "Otimizador de Jogos", true));
        _cmd.Responde("/list", lista).Responde("/getactivescheme", Ativo(Novo, "Otimizador de Jogos"));
        var a = Pega("plano-alto-desempenho");
        var v = a.LerValores();
        Assert.Equal(Alto, v["ativo"]);
        Assert.True(a.EstaAplicado(Valores.De(("ativo", Novo), ("criado", null))));
        Assert.True(a.EstaAplicado(v));
        Assert.False(a.EstaAplicado(Valores.De(("ativo", Equilibrado), ("criado", null))));
    }

    [Fact]
    public void ProcMax_LePrimeiroHexComoAC()
    {
        _cmd.Responde("/getactivescheme", Ativo(Equilibrado, "Equilibrado"))
            .Responde($"/qh {Equilibrado} SUB_PROCESSOR PROCTHROTTLEMIN", ComandoFake.Fixture("powercfg-procthrottlemin.txt"))
            .Responde($"/qh {Equilibrado} SUB_PROCESSOR CPMINCORES", ComandoFake.Fixture("powercfg-cpmincores.txt"));
        var v = Pega("processador-maximo").LerValores();
        // AC = 0x64 (100) e DC = 0x05; os 0x00000000/0x00000064 de mín./máx. vêm antes e não valem.
        Assert.Equal("100", v["procmin"]);
        Assert.Equal("100", v["cpmin"]);
        Assert.Equal(Equilibrado, v["plano"]);
    }

    [Fact]
    public void ProcMax_AcDiferenteDeDc_NaoConfundeComLimites()
    {
        _cmd.Responde("/getactivescheme", Ativo(Equilibrado, "Equilibrado"))
            .Responde($"/qh {Equilibrado} SUB_PROCESSOR PROCTHROTTLEMIN",
                "      Configuração Mínima Possível: 0x00000000\r\n      Configuração Máxima Possível: 0x00000064\r\n" +
                "      Incremento: 0x00000001\r\n    Índice AC: 0x00000005\r\n    Índice DC: 0x00000064\r\n")
            .Responde($"/qh {Equilibrado} SUB_PROCESSOR CPMINCORES",
                "      Mín: 0x00000000\r\n      Máx: 0x00000064\r\n    Índice AC: 0x00000000\r\n    Índice DC: 0x00000032\r\n");
        var v = Pega("processador-maximo").LerValores();
        Assert.Equal("5", v["procmin"]);
        Assert.Equal("0", v["cpmin"]);
        Assert.Equal(Equilibrado, v["plano"]);
    }

    [Fact]
    public void ProcMax_GravaEReativaPlano()
    {
        Pega("processador-maximo").Gravar(Valores.De(("procmin", "100"), ("cpmin", "100")));
        Assert.Equal(
        [
            "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 100",
            "powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100",
            "powercfg /setactive SCHEME_CURRENT",
        ], _cmd.Chamadas);
    }

    [Fact]
    public void ProcMax_ValoresOtimizadoEPadrao()
    {
        _cmd.Responde("/getactivescheme", Ativo(Equilibrado, "Equilibrado"));
        var a = Pega("processador-maximo");
        Assert.Equal(Equilibrado, a.ValoresOtimizados["plano"]);
        Assert.Equal("100", a.ValoresOtimizados["procmin"]);
        Assert.Equal("100", a.ValoresOtimizados["cpmin"]);
        Assert.Equal("5", a.ValoresPadraoWindows["procmin"]);
        Assert.Equal("0", a.ValoresPadraoWindows["cpmin"]);
        Assert.Equal(Nivel.Agressivo, a.Nivel);
        Assert.False(a.ExigeReinicio);
    }

    [Fact]
    public void ComandoCodigoDiferenteDeZero_LancaExcecao()
    {
        _cmd.Responde("/getactivescheme", "falhou", 5);
        var ex = Assert.Throws<InvalidOperationException>(() => Pega("plano-alto-desempenho").LerValores());
        Assert.Contains("5", ex.Message);
    }
}
