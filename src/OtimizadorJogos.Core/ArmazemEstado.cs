using System.Text.Json;

namespace OtimizadorJogos.Core;

public record Backup(
    Dictionary<string, string?> Original,
    Dictionary<string, string?> Aplicado,
    DateTimeOffset Data,
    bool Orfao = false);

public class ArmazemEstado
{
    private sealed class Dados
    {
        public DateTimeOffset? UltimoPonto { get; set; }
        public Dictionary<string, Backup> Backups { get; set; } = new();
    }

    private static readonly JsonSerializerOptions Opcoes = new() { WriteIndented = true };

    private readonly string _caminho;
    private Dados _dados = new();

    private ArmazemEstado(string caminho) => _caminho = caminho;

    public DateTimeOffset? UltimoPonto
    {
        get => _dados.UltimoPonto;
        set => _dados.UltimoPonto = value;
    }

    public IReadOnlyCollection<string> Ids => _dados.Backups.Keys;

    public Backup? Obter(string id) => _dados.Backups.GetValueOrDefault(id);

    public void Definir(string id, Backup b) => _dados.Backups[id] = b;

    public void Remover(string id) => _dados.Backups.Remove(id);

    public static ArmazemEstado Carregar(string caminho, out string? aviso)
    {
        aviso = null;
        var armazem = new ArmazemEstado(caminho);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(caminho))!);
        if (!File.Exists(caminho)) return armazem;

        try
        {
            var dados = JsonSerializer.Deserialize<Dados>(File.ReadAllText(caminho), Opcoes)
                        ?? throw new JsonException("Conteúdo vazio.");
            dados.Backups ??= new();
            armazem._dados = dados;
        }
        catch (JsonException)
        {
            var destino = caminho + ".corrompido";
            File.Move(caminho, destino, overwrite: true);
            aviso = $"O arquivo de estado estava corrompido e foi renomeado para '{destino}'. Os backups anteriores não puderam ser lidos.";
        }
        return armazem;
    }

    public void Salvar()
    {
        var tmp = _caminho + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_dados, Opcoes));
        File.Move(tmp, _caminho, overwrite: true);
    }
}
