using System.IO;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using OtimizadorJogos.Core;
using OtimizadorJogos.Core.Ajustes;
using OtimizadorJogos.Core.ViewModels;
using OtimizadorJogos.Sistema;

namespace OtimizadorJogos.App;

public partial class App : Application
{
    private readonly LogArquivo _log = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            _log.Registrar("Erro não tratado: " + args.Exception);
            MessageBox.Show(
                "Ocorreu um erro inesperado: " + args.Exception.Message +
                "\n\nOs detalhes foram gravados no arquivo de log. Se algo foi aplicado, use \"Reverter tudo\" para desfazer.",
                "Otimizador de Jogos", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        try
        {
            var soLer = e.Args.Contains("--so-ler", StringComparer.OrdinalIgnoreCase);

            var log = _log;
            var reg = new RegistroWindows();
            var cmd = new ComandoWindows();
            var servicos = new ServicosWindows(reg);
            var rede = new RedeWindows(reg, cmd);
            var nvidia = new NvidiaWindows(log);
            var relogio = new RelogioSistema();
            var pontoSistema = new PontoRestauracaoWindows();
            var dlg = new DialogosWpf();

            var caminho = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "OtimizadorJogos", "estado.json");
            var armazem = ArmazemEstado.Carregar(caminho, out var aviso);
            if (aviso is not null)
                MessageBox.Show(aviso, "Otimizador de Jogos", MessageBoxButton.OK, MessageBoxImage.Warning);

            var hw = new DetectorHardware(log, servicos).Detectar();
            var pastaInicializar = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            var arquivos = Directory.Exists(pastaInicializar)
                ? Directory.GetFiles(pastaInicializar).Select(Path.GetFileName).OfType<string>().ToList()
                : new List<string>();
            var catalogo = Catalogo.Criar(reg, cmd, servicos, rede, nvidia, hw, relogio, arquivos);
            var dados = new ColetorDadosSistema(log).Coletar(hw.CpuAmd);

            var motor = new MotorDeAjustes(catalogo, hw, armazem, relogio, log);
            var ponto = new ServicoPontoRestauracao(pontoSistema, reg, armazem, relogio);
            var pastasTemp = new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") };
            var vm = new PrincipalViewModel(motor, ponto, dlg, hw, dados, () => LimpadorTemporarios.Limpar(pastasTemp), soLer);

            var janela = new MainWindow { DataContext = vm };
            MainWindow = janela;
            janela.Show();

            if (ContaDiferenteDaSessao())
                dlg.Informar("O app está rodando com outra conta; ajustes de usuário (mouse, Game DVR...) vão para essa conta.");
        }
        catch (Exception ex)
        {
            _log.Registrar("Falha ao iniciar: " + ex);
            MessageBox.Show("Falha ao iniciar: " + ex.Message, "Otimizador de Jogos", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static bool ContaDiferenteDaSessao()
    {
        try
        {
            var atual = WindowsIdentity.GetCurrent().Name;
            var explorer = Process.GetProcessesByName("explorer").FirstOrDefault();
            if (explorer is null) return false;
            var dono = DonoDoProcesso(explorer.Id);
            return dono is not null && !string.Equals(dono, atual, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static string? DonoDoProcesso(int pid)
    {
        using var busca = new System.Management.ManagementObjectSearcher(
            $"SELECT * FROM Win32_Process WHERE ProcessId = {pid}");
        foreach (System.Management.ManagementObject p in busca.Get())
        {
            var saida = new string[2];
            if (Convert.ToInt32(p.InvokeMethod("GetOwner", saida)) == 0)
                return saida[1] + "\\" + saida[0];
        }
        return null;
    }
}
