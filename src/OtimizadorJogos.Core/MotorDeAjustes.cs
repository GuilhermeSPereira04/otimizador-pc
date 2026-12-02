using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core;

public record EstadoAjuste(IAjuste Ajuste, bool Aplicado);

public record ResultadoAplicacao(
    IReadOnlyList<string> Sucesso,
    IReadOnlyList<(string Id, string Erro)> Falhas,
    IReadOnlyList<string> Ignorados,
    bool PrecisaReiniciar);

public class MotorDeAjustes(
    IReadOnlyList<IAjuste> catalogo, Hardware hw, ArmazemEstado armazem, IRelogio relogio, ILog log)
{
    public const string ErroPontoNecessario = "ponto-necessario";

    /// <summary>Um ajuste que falha ao ler é registrado no log e omitido; não derruba a lista inteira.</summary>
    public IReadOnlyList<EstadoAjuste> Ler()
    {
        var lista = new List<EstadoAjuste>();
        foreach (var a in catalogo)
        {
            try
            {
                if (!a.SeAplica(hw)) continue;
                lista.Add(new EstadoAjuste(a, a.EstaAplicado(a.LerValores())));
            }
            catch (Exception ex)
            {
                log.Registrar($"{a.Id}: não foi possível ler o estado ({ex.Message}); item omitido.");
            }
        }
        return lista;
    }

    public bool TemPontoHoje =>
        armazem.UltimoPonto?.LocalDateTime.Date == relogio.Agora.LocalDateTime.Date;

    public ResultadoAplicacao Aplicar(
        IReadOnlyCollection<string> ligar, IReadOnlyCollection<string> desligar,
        Func<IAjuste, bool> confirmarConflito)
    {
        var r = new Acumulador();
        foreach (var id in ligar) Processar(id, true, r, confirmarConflito);
        foreach (var id in desligar) Processar(id, false, r, confirmarConflito);
        return r.Montar();
    }

    public ResultadoAplicacao ReverterTudo(Func<IAjuste, bool> confirmarConflito)
    {
        var r = new Acumulador();
        foreach (var id in armazem.Ids.ToList())
        {
            if (armazem.Obter(id)?.Orfao == true) continue;
            Processar(id, false, r, confirmarConflito);
        }
        return r.Montar();
    }

    private sealed class Acumulador
    {
        public List<string> Sucesso { get; } = new();
        public List<(string Id, string Erro)> Falhas { get; } = new();
        public List<string> Ignorados { get; } = new();
        public bool PrecisaReiniciar { get; set; }
        public ResultadoAplicacao Montar() => new(Sucesso, Falhas, Ignorados, PrecisaReiniciar);
    }

    private void Processar(string id, bool ligar, Acumulador r, Func<IAjuste, bool> confirmarConflito)
    {
        var ajuste = catalogo.FirstOrDefault(a => a.Id == id);
        // Ajustes contextuais com backup desfazem o alvo registrado, mesmo que o atual não "se aplique" mais.
        var desfazContextual = !ligar && ajuste is IAjusteContextual && armazem.Obter(id) != null;
        if (ajuste == null || (!ajuste.SeAplica(hw) && !desfazContextual))
        {
            log.Registrar($"{id}: ignorado (não existe ou não se aplica).");
            r.Ignorados.Add(id);
            return;
        }

        if (ligar && ajuste.Nivel == Nivel.Agressivo && !TemPontoHoje)
        {
            log.Registrar($"{id}: recusado, falta ponto de restauração de hoje.");
            r.Falhas.Add((id, ErroPontoNecessario));
            return;
        }

        try
        {
            var gravou = ligar ? Ligar(ajuste) : Desligar(ajuste, confirmarConflito);
            if (!gravou) { r.Ignorados.Add(id); return; }
            r.Sucesso.Add(id);
            if (ajuste.ExigeReinicio) r.PrecisaReiniciar = true;
        }
        catch (AlvoAusenteException)
        {
            var b = armazem.Obter(id);
            if (b != null)
            {
                armazem.Definir(id, b with { Orfao = true });
                armazem.Salvar();
            }
            log.Registrar($"{id}: alvo do backup ausente (adaptador/plano), backup marcado como órfão.");
            r.Ignorados.Add(id);
        }
        catch (Exception ex)
        {
            log.Registrar($"{id}: falha - {ex.Message}");
            r.Falhas.Add((id, ex.Message));
        }
    }

    private bool Ligar(IAjuste ajuste)
    {
        var atuais = ajuste.LerValores();
        // Lido uma única vez: valores que dependem do relógio não podem mudar entre o backup e a gravação.
        var existente = armazem.Obter(ajuste.Id);
        // Com backup de ajuste contextual, reaplica no alvo já registrado (plano/adaptador), não no ativo agora.
        IReadOnlyDictionary<string, string?> otimizados = existente != null && ajuste is IAjusteContextual
            ? existente.Aplicado
            : ajuste.ValoresOtimizados;
        if (existente == null)
        {
            armazem.Definir(ajuste.Id, new Backup(
                new Dictionary<string, string?>(atuais),
                new Dictionary<string, string?>(otimizados),
                relogio.Agora));
            armazem.Salvar();
        }
        else if (ajuste is not IAjusteContextual && !Valores.Iguais(existente.Aplicado, otimizados))
        {
            armazem.Definir(ajuste.Id, existente with { Aplicado = new Dictionary<string, string?>(otimizados) });
            armazem.Salvar();
        }
        ajuste.Gravar(otimizados);
        log.Registrar($"{ajuste.Id}: ligado. Antes: {Formatar(atuais)}; depois: {Formatar(otimizados)}");
        return true;
    }

    private bool Desligar(IAjuste ajuste, Func<IAjuste, bool> confirmarConflito)
    {
        var backup = armazem.Obter(ajuste.Id);
        var atuais = backup != null && ajuste is IAjusteContextual ctx
            ? ctx.LerValoresPara(backup.Aplicado)
            : ajuste.LerValores();
        IReadOnlyDictionary<string, string?> alvo;

        if (backup == null)
        {
            alvo = ajuste.ValoresPadraoWindows;
        }
        else
        {
            if (!Valores.Iguais(atuais, backup.Aplicado) && !confirmarConflito(ajuste))
            {
                log.Registrar($"{ajuste.Id}: valor mudou desde a aplicação; mantido (backup preservado).");
                return false;
            }
            alvo = Valores.Iguais(backup.Original, ajuste.ValoresOtimizados)
                ? ajuste.ValoresPadraoWindows
                : backup.Original;
        }

        ajuste.Gravar(alvo);
        log.Registrar($"{ajuste.Id}: desligado. Antes: {Formatar(atuais)}; depois: {Formatar(alvo)}");
        if (backup != null)
        {
            armazem.Remover(ajuste.Id);
            armazem.Salvar();
        }
        return true;
    }

    private static string Formatar(IReadOnlyDictionary<string, string?> v) =>
        string.Join(", ", v.Select(p => $"{p.Key}={p.Value ?? "<ausente>"}"));
}
