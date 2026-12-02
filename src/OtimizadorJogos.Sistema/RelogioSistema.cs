using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Sistema;

public class RelogioSistema : IRelogio
{
    public DateTimeOffset Agora => DateTimeOffset.Now;
}
