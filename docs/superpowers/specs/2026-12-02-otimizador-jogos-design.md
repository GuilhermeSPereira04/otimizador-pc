# Otimizador de Jogos — Design

Data: 2026-12-02

## Intenção

App para Windows 11 que deixa o PC no máximo de FPS e no mínimo de input lag para jogar, com uma parte de rede voltada à estabilidade da conexão. A pessoa liga e desliga cada ajuste individualmente, cria um ponto de restauração pelo próprio app e consegue desfazer tudo.

**Para quem:** o dono do projeto e mais uma pessoa (uso pessoal, distribuição manual do `.exe`, não é produto público).

**Por quê:** o dono não tem um problema específico hoje; quer espremer o máximo de FPS e o mínimo de input lag. O jogo principal é **Valorant**.

**PC de referência (de jogo):** Ryzen 7 5700X, RTX 3060, 32 GB RAM, Windows 11, Ethernet. O PC da outra pessoa é desconhecido, então o app detecta o hardware e só mostra o que se aplica.

**PC de desenvolvimento (diferente):** i5-10500T, Intel UHD 630 (sem NVIDIA), Hyper-V/WSL ligados. A parte NVIDIA só pode ser testada de verdade no PC de jogo.

## Objetivos

- Catálogo de ajustes com efeito real ou plausível, cada um com interruptor liga/desliga, separados em **Seguro** e **Agressivo**.
- Agressivos são "por conta e risco do usuário": aviso claro do efeito colateral antes de ligar.
- Criar ponto de restauração do Windows pelo app, inclusive quando a Proteção do Sistema está desligada e quando já houve um ponto nas últimas 24 h.
- Desfazer cada ajuste individualmente, voltando ao valor que estava antes (não só ao padrão do Windows), e um botão "Reverter tudo".
- O app não precisa ficar aberto: todo ajuste é persistente (registro, powercfg, serviços, BCD, perfil do driver NVIDIA) e sobrevive a reinícios.
- Interface em português (Brasil).

## Não-objetivos

- Não reduz ping de partida (isso depende da conexão e da rota até o servidor). A parte de rede mira estabilidade: menos tráfego em segundo plano, NIC sem economia de energia, DNS opcional.
- Não mexe em BIOS (PBO, Curve Optimizer, EXPO/XMP): só detecta e orienta.
- Não mexe em TPM nem Secure Boot (o Vanguard exige ambos).
- Não fica residente, não tem serviço em segundo plano, não faz overclock de GPU.
- Não é produto público: sem instalador, sem auto-update, sem assinatura de código (o SmartScreen vai avisar; aceitável).

## Anti-objetivos (seria fracasso mesmo funcionando)

- Incluir tweaks placebo ou que pioram, só porque são populares.
- Deixar o PC de alguém num estado que o app não consegue desfazer.
- Quebrar o Valorant sem avisar.
- Interruptor que mostra um estado diferente do estado real do sistema.

## Abordagens consideradas

1. **C# .NET 10 + WPF, um `.exe` que pede administrador — ESCOLHIDA.** Acesso direto a registro, WMI, serviços, powercfg, restore point e à API oficial da NVIDIA (DRS). Fácil de mandar para outra pessoa. Como nada precisa ficar rodando, o peso do runtime .NET não importa (o dono condicionou a escolha a isso; se precisasse ficar aberto, a pedida seria Rust).
2. Script PowerShell com janela: rápido, mas UI pobre, política de execução bloqueia, antivírus implica, NVIDIA difícil.
3. Electron/Tauri: UI mais bonita, mas Electron pesa e Tauri traz Rust e complexidade sem ganho aqui.

## Catálogo de ajustes

Valores de registro e padrões abaixo vieram de pesquisa e **precisam ser conferidos** (Microsoft Learn ou leitura de um Windows 11 limpo) antes de virar código. O estado "aplicado" de cada ajuste é sempre lido do sistema.

### Seguros

| Ajuste | Mecanismo | Aplica-se quando |
|---|---|---|
| Plano de energia Alto Desempenho | `powercfg /setactive` (salvar GUID ativo antes) | sempre |
| Modo de Jogo ligado | `HKCU\Software\Microsoft\GameBar\AutoGameModeEnabled=1` | sempre |
| Gravação em segundo plano (Game DVR) desligada | `HKCU\System\GameConfigStore\GameDVR_Enabled=0`, `HKCU\...\GameDVR\AppCaptureEnabled=0` | sempre |
| Aceleração do mouse desligada | `HKCU\Control Panel\Mouse` MouseSpeed/Threshold1/Threshold2 = 0/0/0 | sempre |
| Apps em segundo plano desligados | `HKCU\...\BackgroundAccessApplications\GlobalUserDisabled=1` | sempre |
| Otimização de Entrega sem P2P | `DODownloadMode=0` (política) | sempre |
| Ethernet sem economia de energia (EEE / Green Ethernet) | `Set-NetAdapterAdvancedProperty` (nome da propriedade varia por driver) | adaptador ativo expõe a propriedade |
| DNS Cloudflare (opcional) | `Set-DnsClientServerAddress` / reverter com o DNS anterior salvo | adaptador ativo |
| Efeitos visuais e transparência reduzidos (opcional) | `VisualFXSetting`, `EnableTransparency` | sempre |
| NVIDIA: modo de energia "Desempenho máximo" | perfil global via NVAPI DRS | GPU NVIDIA |
| NVIDIA: cache de shader ampliado | perfil global via NVAPI DRS | GPU NVIDIA |
| NVIDIA: modo de baixa latência "Ativado" | perfil global via NVAPI DRS (jogos com Reflex, como Valorant, usam o Reflex no lugar) | GPU NVIDIA |

### Agressivos (aviso obrigatório; exigem ponto de restauração, ver abaixo)

| Ajuste | Mecanismo | Efeito colateral que o aviso precisa dizer |
|---|---|---|
| Desligar Integridade de Memória (HVCI) | `HKLM\...\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity\Enabled=0`, reinício | Menos proteção do kernel. **Valorant:** se aparecer "VAN: Restriction", religue aqui. Ganho medido: de ~0 a ~10% conforme o jogo. |
| Desligar o hypervisor (Hyper-V / VBS) | `bcdedit /set hypervisorlaunchtype off`, reinício | Quebra WSL2, Docker, Sandbox, emuladores Android. |
| Processador sempre no máximo | `PROCTHROTTLEMIN=100`, `CPMINCORES=100` no plano ativo | Mais calor e consumo em repouso. |
| NIC: Interrupt Moderation desligado | `Set-NetAdapterAdvancedProperty` | Mais uso de CPU; ganho de microssegundos. |
| Desligar SysMain | serviço → Desativado | Só oferecido se o disco do sistema for SSD. |
| Desligar Pesquisa do Windows | serviço `WSearch` → Desativado | Busca do menu Iniciar fica lenta. |
| Agendamento de GPU por hardware (HAGS) | `HwSchMode` 1/2, reinício | Resultado varia por jogo; interruptor para testar. |

### Ações (não são interruptores)

- **Programas de inicialização:** lista das entradas (Run do usuário e da máquina, pasta Inicializar) com liga/desliga via `StartupApproved`, que é reversível.
- **Limpar temporários:** `%TEMP%` e temporários do Windows. Não é reversível, mas é inofensivo; mostra quanto espaço liberou.

### Verificações e dicas (só leitura, com orientação)

Proposta do design, pelo alto ganho real com custo baixo:

- **Monitor rodando abaixo da taxa máxima** (ex.: 144 Hz configurado em 60 Hz): detectar e indicar onde mudar.
- **Memória abaixo da velocidade nominal** (EXPO/XMP desligado na BIOS): comparar `ConfiguredClockSpeed` com `Speed` via WMI e orientar.
- **`useplatformclock` presente no BCD** (HPET forçado por "otimizadores" antigos): oferecer remover.
- **Valorant:** Reflex em "On + Boost" no jogo.
- **G-SYNC + V-Sync no painel + FPS limitado ~3 abaixo da taxa do monitor.**
- **Driver de chipset AMD** instalado (Ryzen).

### Fora do catálogo (pesquisa indicou mito, placebo ou piora)

Nagle/TcpAckFrequency/TCPNoDelay, NetworkThrottlingIndex/SystemResponsiveness, QoS 20%, desligar TCP autotuning, forçar HPET, disabledynamictick, "limpadores de RAM", desligar telemetria e serviços Xbox, MPO, desligar fullscreen optimizations, Win32PrioritySeparation, RSS desligado, flow control. **Timer resolution** também fica de fora: o Windows 11 trata o timer por processo, e torná-lo global exigiria um processo residente, o que o app não terá; o Valorant já pede o próprio timer.

## Ponto de restauração e reversão

- Botão **"Criar ponto de restauração"** sempre visível, mostrando a data do último ponto criado pelo app.
- Se a Proteção do Sistema estiver desligada em C:, o app oferece ligá-la (`Enable-ComputerRestore` / WMI) antes de criar.
- Para contornar o limite de 24 h: grava `SystemRestorePointCreationFrequency=0` só durante a criação e restaura o valor anterior (ou remove) logo depois.
- Criação via WMI `SystemRestore.CreateRestorePoint`, tipo MODIFY_SETTINGS, descrição "Otimizador de Jogos — antes de <data>". Confirmar que o ponto foi realmente criado (o Windows pode ignorar em silêncio).
- **Regra:** ligar qualquer ajuste Agressivo exige um ponto criado pelo app no mesmo dia; se não houver, o app oferece criar na hora. Para ajustes Seguros, o app recomenda mas não obriga.
- **Backup próprio:** antes de aplicar um ajuste pela primeira vez, o app grava o valor original (incluindo "valor ausente") em `%ProgramData%\OtimizadorJogos\estado.json`. Desligar o ajuste devolve esse valor. Isso cobre o que o ponto de restauração não cobre (perfil NVIDIA, propriedades da NIC). Sem backup, o desligar usa o padrão do Windows.
- **"Reverter tudo":** desliga todos os ajustes que o app aplicou, usando os backups.

## Interface

Uma janela, com o fluxo "marca o que quer → Aplicar":

```
┌ Otimizador de Jogos ───────────────────────────────────────┐
│ Ryzen 7 5700X · RTX 3060 · 32 GB · Ethernet                │
│ Último ponto de restauração: hoje 14:02  [Criar agora]     │
├────────────────────────────────────────────────────────────┤
│ [Seguros] [Agressivos] [Inicialização] [Verificações]      │
│                                                            │
│ (●) Plano Alto Desempenho              ⓘ                   │
│ ( ) Aceleração do mouse desligada      ⓘ                   │
│ (●) Game DVR desligado                 ⓘ                   │
│ ...                                                        │
├────────────────────────────────────────────────────────────┤
│ 2 mudanças pendentes · 1 pede reinício                     │
│                 [Reverter tudo]   [Aplicar]                │
└────────────────────────────────────────────────────────────┘
```

- Os interruptores mostram o estado real lido do sistema ao abrir.
- O ⓘ explica em uma ou duas linhas o que o ajuste faz, o ganho esperado e o risco.
- Ajustes que não se aplicam ao hardware nem aparecem.
- Mudanças ficam pendentes até "Aplicar", para que um único ponto de restauração cubra o lote.
- Depois de aplicar, aviso de reinício quando algum ajuste exigir.

## Decisões técnicas (do design, não do dono)

- .NET 10 (LTS), WPF, `.exe` single-file self-contained, manifesto `requireAdministrator`. Mudou de .NET 8 para .NET 10 porque o suporte ao .NET 8 terminou em novembro de 2026; o SDK 10 já está instalado.
- Cada ajuste é uma classe com: id, nome, descrição, nível, se exige reinício, `SeAplica(hardware)`, `LerEstado()`, `Aplicar()`, `Reverter()`. O catálogo é a lista dessas classes.
- Acesso ao sistema (registro, serviços, comandos, WMI, NVAPI) atrás de interfaces, para testar a lógica dos ajustes com fakes no PC de desenvolvimento.
- NVIDIA via NVAPI DRS (ex.: biblioteca NvAPIWrapper.Net), perfil global.
- Detecção de hardware via WMI: fabricante da CPU e GPU, tipo do disco do sistema (SSD/HDD), adaptador de rede ativo, monitores e memória.
- Log em `%ProgramData%\OtimizadorJogos\log.txt` de cada mudança feita (antes/depois).

## Decisões tomadas após a revisão (do design; o dono pode corrigir)

- **Vanguard:** o app detecta se o Vanguard está instalado (serviço `vgc`). Se estiver, os ajustes de HVCI e hypervisor mostram um aviso específico do Valorant, mas não são bloqueados ("por conta e risco").
- **Modelo do backup:** para cada ajuste, `estado.json` guarda o valor original, o valor aplicado e a data. Ao desligar:
  - se o valor atual for igual ao aplicado, volta ao original;
  - se alguém tiver mudado o valor depois, o app avisa e pede confirmação antes de sobrescrever;
  - se o ajuste já estava no valor "otimizado" antes do app, o interruptor aparece ligado, e desligá-lo grava o padrão do Windows (desligar significa "quero desligado").
- **Plano de energia:** se o Alto Desempenho não existir, o app cria uma cópia dele com nome próprio ("Otimizador de Jogos") e a apaga ao desfazer, voltando ao plano que estava ativo. "Processador sempre no máximo" escreve no plano ativo e guarda os valores anteriores desse plano.
- **NVIDIA:** a validação é manual, no PC de jogo. A biblioteca precisa ser conferida com .NET 10 single-file. Se não funcionar, a alternativa é chamar a `nvapi64.dll` direto via P/Invoke. Essa parte fica isolada atrás de uma interface e entra por último.
- **NIC:**
  - o catálogo traz uma lista de nomes conhecidos de cada propriedade, com variações por driver (Realtek, Intel, Killer);
  - o backup é feito por adaptador, identificado pelo `InterfaceGuid`;
  - se o adaptador não existir mais ao desfazer, o backup é marcado como órfão e ignorado, com aviso.
- **HKCU:** assume que quem usa o app é administrador da própria conta, que é o caso do uso pessoal. Se a conta elevada for diferente da conta logada, o app avisa que os ajustes de usuário vão para a conta errada.
- **Verificações na primeira versão:**
  - detecção da taxa do monitor (para vários monitores, compara cada um com a sua taxa máxima);
  - detecção da velocidade da memória;
  - remoção do `useplatformclock`, com backup;
  - driver de chipset;
  - Reflex e G-SYNC aparecem só como dicas fixas, porque não dá para ler esses valores do sistema.
- **Programas de inicialização:** o liga/desliga usa o `StartupApproved`, que já é reversível. A mudança também vai para o `estado.json` e entra no "Reverter tudo".

## Testes (decisão do dono)

- No PC de desenvolvimento: só testes de unidade com fakes. Nenhum ajuste real é aplicado nele.
- **Os testes reais de aplicar e desfazer são feitos no PC de jogo do dono**, sempre com um ponto de restauração criado antes. O `.exe` é copiado para lá.
- Por isso o plano precisa incluir um **roteiro de teste manual** curto, para o dono seguir no PC de jogo. Para cada ajuste:
  1. Ler o estado.
  2. Aplicar e conferir.
  3. Reiniciar, se o ajuste exigir.
  4. Desfazer e conferir que voltou ao original.
- O roteiro também cobre "Reverter tudo" e a criação do ponto de restauração.
- Ordem sugerida: primeiro os Seguros, depois os Agressivos, com a parte NVIDIA por último.
- O app deve ter um modo **"só ler"**, que mostra o estado detectado de todos os ajustes sem mudar nada. É o primeiro passo seguro no PC de jogo.

## Fica a critério de quem construir

- Visual da interface (cores, ícones), dentro do esboço acima.
- Estrutura de pastas e projetos da solução, bibliotecas de apoio.
- Como medir/confirmar cada valor de registro no Windows 11 limpo.
- Estratégia de testes além dos testes de unidade com fakes.
