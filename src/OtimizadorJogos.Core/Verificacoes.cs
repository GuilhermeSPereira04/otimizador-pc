namespace OtimizadorJogos.Core;

public enum Situacao { Ok, Atencao, Desconhecido }

public record Verificacao(string Titulo, string Detalhe, Situacao Situacao);

public record Monitor(string Nome, int HzAtual, int HzMaximo);

/// <summary>Null em qualquer campo significa que a detecção falhou.</summary>
public record DadosSistema(
    IReadOnlyList<Monitor>? Monitores,
    int? MemoriaMhzConfigurada,
    int? MemoriaMhzNominal,
    bool CpuAmd,
    bool? ChipsetAmdInstalado);

public static class Verificador
{
    public static IReadOnlyList<Verificacao> Avaliar(DadosSistema d)
    {
        var lista = new List<Verificacao>();

        if (d.Monitores is null)
            lista.Add(new("Taxa de atualização do monitor", "Não foi possível detectar os monitores.", Situacao.Desconhecido));
        else
            foreach (var m in d.Monitores)
            {
                var titulo = $"Monitor: {m.Nome}";
                lista.Add(m.HzAtual < m.HzMaximo
                    ? new(titulo, $"Configurado em {m.HzAtual} Hz, suporta {m.HzMaximo} Hz. Configurações > Vídeo > Vídeo avançado.", Situacao.Atencao)
                    : new(titulo, $"Rodando em {m.HzAtual} Hz, o máximo do monitor.", Situacao.Ok));
            }

        if (d.MemoriaMhzConfigurada is not { } cfg || d.MemoriaMhzNominal is not { } nom)
            lista.Add(new("Velocidade da memória RAM", "Não foi possível detectar a velocidade da memória.", Situacao.Desconhecido));
        else if (cfg < nom * 0.95)
            lista.Add(new("Velocidade da memória RAM",
                $"A memória roda a {cfg} MHz, mas suporta {nom} MHz. Ligue o EXPO/XMP na BIOS.", Situacao.Atencao));
        else
            lista.Add(new("Velocidade da memória RAM", $"A memória roda a {cfg} MHz (nominal {nom} MHz).", Situacao.Ok));

        if (d.CpuAmd)
        {
            lista.Add(d.ChipsetAmdInstalado switch
            {
                null => new("Driver de chipset AMD", "Não foi possível detectar o driver de chipset.", Situacao.Desconhecido),
                true => new("Driver de chipset AMD", "Driver de chipset AMD instalado.", Situacao.Ok),
                false => new("Driver de chipset AMD", "Driver de chipset AMD não encontrado. Instale o mais recente no site da AMD.", Situacao.Atencao),
            });
        }

        return lista;
    }

    public static IReadOnlyList<string> Dicas(bool temNvidia)
    {
        var dicas = new List<string> { "No Valorant, ative o NVIDIA Reflex em \"On + Boost\"." };
        if (temNvidia)
            dicas.Add("Ligue o G-SYNC e o V-Sync no painel da NVIDIA e limite o FPS cerca de 3 abaixo da taxa do monitor.");
        return dicas;
    }
}
