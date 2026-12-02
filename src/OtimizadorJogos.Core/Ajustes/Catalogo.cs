using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class Catalogo
{
    public static IReadOnlyList<IAjuste> Criar(IRegistro reg, IComando cmd, IServicos s, IRede rede, INvidia nv,
        Hardware hw, IRelogio relogio, IReadOnlyList<string> arquivosPastaInicializar)
    {
        var todos = new List<IAjuste>();
        todos.AddRange(CatalogoRegistro.Criar(reg));
        todos.AddRange(AjustesEnergia.Criar(cmd));
        todos.AddRange(AjustesServicos.Criar(s));
        todos.AddRange(AjustesBcd.Criar(cmd));
        todos.AddRange(AjustesRede.Criar(rede, hw.Adaptador));
        if (hw.TemNvidia) todos.AddRange(AjustesNvidia.Criar(nv));

        var resultado = new List<IAjuste>();
        resultado.AddRange(todos.Where(a => a.Nivel == Nivel.Seguro));
        resultado.AddRange(Inicializacao.Listar(reg, relogio, arquivosPastaInicializar));
        resultado.AddRange(todos.Where(a => a.Nivel == Nivel.Agressivo));
        return resultado;
    }
}
