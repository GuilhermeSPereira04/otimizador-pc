# Valores conferidos no PC de desenvolvimento

Conferência feita só com `reg query` (somente leitura), em 02/12/2026. Valor ausente é normal: significa que o Windows usa o padrão interno.

| Ajuste | Chave \| valor | Situação neste PC |
|---|---|---|
| modo-jogo | HKCU\Software\Microsoft\GameBar \| AutoGameModeEnabled | chave existe, valor ausente (conta como aplicado) |
| game-dvr | HKCU\System\GameConfigStore \| GameDVR_Enabled | existe, `dword:1` (padrão do spec) |
| game-dvr | HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR \| AppCaptureEnabled | existe, `dword:1` |
| mouse-sem-aceleracao | HKCU\Control Panel\Mouse \| MouseSpeed / MouseThreshold1 / MouseThreshold2 | `sz:1` / `sz:6` / `sz:10` (iguais aos padrões do spec) |
| apps-segundo-plano | HKCU\...\BackgroundAccessApplications \| GlobalUserDisabled | chave existe, valor ausente |
| entrega-sem-p2p | HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization \| DODownloadMode | chave ausente (normal; a gravação cria a chave) |
| efeitos-visuais | HKCU\...\Explorer\VisualEffects \| VisualFXSetting | chave existe, valor ausente |
| efeitos-visuais | HKCU\...\Themes\Personalize \| EnableTransparency | existe, `dword:1` |
| hvci-desligado | HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity \| Enabled | existe, `dword:1` (HVCI ligado neste PC) |
| hags | HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers \| HwSchMode | chave existe, valor ausente |

## Divergências

Nenhuma. Todos os caminhos e nomes da tabela do plano conferem; a tabela e os padrões não precisaram de ajuste.

Observação: em `game-dvr`, `AppCaptureEnabled` está `dword:1` aqui, mas o padrão do spec é `null` (apagar), o que é válido (Windows trata ausente como ligado).

## NVIDIA (NvApiDriverSettings.h)

Conferido em 02/12/2026 contra `NvApiDriverSettings.h` do repositório oficial NVIDIA/nvapi (branch main, baixado fora do repositório do projeto, só lido).

| Ajuste | Constante no header | Valor usado | Situação |
|---|---|---|---|
| nvidia-desempenho-maximo | `PREFERRED_PSTATE_ID` = `0x1057EB71`; `PREFERRED_PSTATE_PREFER_MAX` = `0x1` | `1` | confere |
| nvidia-baixa-latencia | `PRERENDERLIMIT_ID` = `0x007BA09E` | `1` | ID confere. O header só nomeia `PRERENDERLIMIT_APP_CONTROLLED` = 0 (padrão), faixa 0..0xFF; não existe constante "On". `1` = limite de 1 quadro (comportamento do "Low Latency: On" do painel, por convenção) |
| nvidia-cache-shader | `PS_SHADERDISKCACHE_MAX_SIZE_ID` = `0x00AC8497`; faixa `0x0`..`0xFFFFFFFF`; padrão `0x4000` | `4294967295` (`0xFFFFFFFF`, "Ilimitado") | ID confere. O header não declara a unidade do tamanho (padrão `0x4000`), então o app não escolhe um tamanho: usa o máximo da faixa, que corresponde a "Ilimitado" no painel e nunca reduz o padrão. O painel deve mostrar "Ilimitado"/"Unlimited" após aplicar (ver roteiro, seção 8) |

Divergências: nenhuma nos IDs. Pendências: significado exato de PRERENDERLIMIT=1, acima.
