using OtimizadorJogos.Core.Sistema;

namespace OtimizadorJogos.Core.Ajustes;

public static class CatalogoRegistro
{
    private const string Hkcu = "HKEY_CURRENT_USER";
    private const string Hklm = "HKEY_LOCAL_MACHINE";

    public static IReadOnlyList<IAjuste> Criar(IRegistro reg) =>
    [
        new AjusteRegistro("modo-jogo", "Modo de Jogo do Windows",
            "Ativa o Modo de Jogo, que dá prioridade ao jogo em primeiro plano. Ganho pequeno, mais estabilidade de FPS. Risco: nenhum.",
            Nivel.Seguro, false, reg,
            [new($@"{Hkcu}\Software\Microsoft\GameBar", "AutoGameModeEnabled", "dword:1", null)],
            aplicado: v => v.Values.All(x => x is null || x == "dword:1")),

        new AjusteRegistro("game-dvr", "Desligar gravação em segundo plano (Game DVR)",
            "Desliga a captura de tela e vídeo em segundo plano da Xbox Game Bar. Ganho: menos uso de CPU/GPU e menos quedas de FPS. Risco: perde o atalho de gravar clipes.",
            Nivel.Seguro, false, reg,
            [
                new($@"{Hkcu}\System\GameConfigStore", "GameDVR_Enabled", "dword:0", "dword:1"),
                new($@"{Hkcu}\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", "dword:0", null),
            ]),

        new AjusteRegistro("mouse-sem-aceleracao", "Mouse sem aceleração",
            "Desliga a aceleração do ponteiro (\"Aprimorar precisão do ponteiro\") para a mira ficar consistente. Ganho: movimento 1:1 em jogos que usam o ponteiro do Windows. Risco: o mouse parece mais lento na área de trabalho; vale após sair e entrar de novo.",
            Nivel.Seguro, true, reg,
            [
                new($@"{Hkcu}\Control Panel\Mouse", "MouseSpeed", "sz:0", "sz:1"),
                new($@"{Hkcu}\Control Panel\Mouse", "MouseThreshold1", "sz:0", "sz:6"),
                new($@"{Hkcu}\Control Panel\Mouse", "MouseThreshold2", "sz:0", "sz:10"),
            ]),

        new AjusteRegistro("apps-segundo-plano", "Bloquear apps em segundo plano",
            "Impede que apps da Microsoft Store rodem em segundo plano. Ganho: um pouco menos de CPU, RAM e rede durante o jogo. Risco: alguns apps deixam de atualizar notificações.",
            Nivel.Seguro, false, reg,
            [new($@"{Hkcu}\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", "dword:1", null)]),

        new AjusteRegistro("entrega-sem-p2p", "Atualizações sem compartilhar banda (P2P)",
            "Desliga o envio de atualizações do Windows para outros PCs pela sua internet. Ganho: menos uso de banda e ping mais estável. Risco: nenhum relevante.",
            Nivel.Seguro, false, reg,
            [new($@"{Hklm}\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", "dword:0", null)]),

        new AjusteRegistro("efeitos-visuais", "Efeitos visuais reduzidos",
            "Usa o modo \"melhor desempenho\" nos efeitos visuais e desliga a transparência. Ganho: pequeno, útil em PCs fracos. Risco: o visual do Windows fica mais simples; vale após sair e entrar de novo.",
            Nivel.Seguro, true, reg,
            [
                new($@"{Hkcu}\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", "dword:2", null),
                new($@"{Hkcu}\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", "dword:0", "dword:1"),
            ]),

        new AjusteRegistro("hvci-desligado", "Desligar Integridade de Memória (HVCI)",
            "Desliga a Integridade de Memória, recurso de segurança que usa virtualização. Ganho: de 5% a 10% de FPS em alguns jogos. Risco: o PC fica menos protegido contra drivers maliciosos; exige reiniciar.",
            Nivel.Agressivo, true, reg,
            [new($@"{Hklm}\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", "dword:0", "dword:1")],
            aviso: hw => hw.VanguardInstalado
                ? "Valorant: se aparecer VAN: Restriction, religue este ajuste e reinicie."
                : null),

        new AjusteRegistro("hags", "Agendamento de GPU acelerado por hardware (HAGS)",
            "Liga o agendamento de GPU feito pela própria placa de vídeo. Ganho: pode reduzir a latência, varia conforme o jogo e o driver. Risco: em alguns drivers causa travadas; exige reiniciar.",
            Nivel.Agressivo, true, reg,
            [new($@"{Hklm}\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", "dword:2", "dword:1")]),
    ];
}
