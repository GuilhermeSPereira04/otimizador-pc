using System.Globalization;
using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core;

public enum ResultadoPonto { Criado, ProtecaoDesligada, NaoCriado }

public class ServicoPontoRestauracao(IPontoRestauracao sistema, IRegistro reg, ArmazemEstado armazem, IRelogio relogio)
{
    private const string ChaveFrequencia = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    private const string NomeFrequencia = "SystemRestorePointCreationFrequency";

    public DateTimeOffset? UltimoPonto => armazem.UltimoPonto;

    public ResultadoPonto Criar(bool ligarProtecaoSeNecessario)
    {
        var jaLigou = false;
        if (!sistema.ProtecaoLigada())
        {
            if (!ligarProtecaoSeNecessario) return ResultadoPonto.ProtecaoDesligada;
            if (!TentarLigar()) return ResultadoPonto.NaoCriado;
            jaLigou = true;
        }

        var agora = relogio.Agora;
        var descricao = "Otimizador de Jogos — antes de " + agora.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // O Windows ignora pontos criados em menos de 24h; zera a frequência só durante a chamada.
        var original = reg.Ler(ChaveFrequencia, NomeFrequencia);
        bool criado;
        try
        {
            reg.Gravar(ChaveFrequencia, NomeFrequencia, "dword:0");
            criado = sistema.Criar(descricao);
            // Se a proteção estava desligada sem que a detecção percebesse, ligar (idempotente) e tentar de novo uma vez.
            if (!criado && ligarProtecaoSeNecessario && !jaLigou && TentarLigar())
                criado = sistema.Criar(descricao);
        }
        finally
        {
            if (original is null) reg.Apagar(ChaveFrequencia, NomeFrequencia);
            else reg.Gravar(ChaveFrequencia, NomeFrequencia, original);
        }

        if (!criado) return ResultadoPonto.NaoCriado;
        armazem.UltimoPonto = agora;
        armazem.Salvar();
        return ResultadoPonto.Criado;
    }

    private bool TentarLigar()
    {
        try { sistema.LigarProtecao(); return true; }
        catch (Exception) { return false; }
    }
}
