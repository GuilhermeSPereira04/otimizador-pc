# Otimizador de Jogos — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** App WPF para Windows 11 que liga/desliga ajustes de desempenho (Seguros e Agressivos), cria ponto de restauração e desfaz cada ajuste voltando ao valor original.

**Architecture:** Três projetos. `Core` contém o domínio sem tocar no Windows: modelos, catálogo de ajustes, motor de aplicar/desfazer, armazém `estado.json`, verificações e ViewModels. Todo acesso ao sistema passa por interfaces. `Sistema` implementa essas interfaces (registro, processos, serviços, WMI/CIM, NVAPI). `App` é a janela WPF, que monta tudo. Os testes usam fakes das interfaces, e nenhum teste altera o PC de desenvolvimento.

**Tech Stack:** .NET 10 (`net10.0-windows`), WPF, xUnit, `System.Management` (WMI), `Microsoft.Management.Infrastructure` (CIM), NVAPI (NvAPIWrapper.Net ou P/Invoke em `nvapi64.dll`).

**Spec:** `docs/superpowers/specs/2026-12-02-otimizador-jogos-design.md`

## Global Constraints

- Target `net10.0-windows`; o App usa `UseWPF=true`, o manifesto `requireAdministrator` e é publicado como single-file self-contained `win-x64`.
- Todo texto visível em português do Brasil.
- Pasta de dados: `%ProgramData%\OtimizadorJogos\` (arquivos `estado.json` e `log.txt`).
- Descrição do ponto de restauração: `Otimizador de Jogos — antes de <dd/MM/yyyy HH:mm>`, com tipo MODIFY_SETTINGS (12).
- Nome do plano de energia criado pelo app: `Otimizador de Jogos`.
- DNS opcional: `1.1.1.1`, `1.0.0.1`.
- **Nenhum teste nem passo de verificação aplica um ajuste real no PC de desenvolvimento.** Os testes de integração do `Sistema` só leem (trait `Categoria=Integracao`).
- Os valores de registro do catálogo vieram de pesquisa. Cada tarefa de catálogo tem um passo de leitura no PC de desenvolvimento que confirma que o caminho existe e mostra o valor atual. Se algo divergir, anote em `docs/valores-conferidos.md`.
- A saída de `powercfg` e `bcdedit` vem traduzida (PT-BR). Ela só pode ser interpretada por regex de GUID, hexadecimal ou nome de elemento, nunca por texto.

## Review Focus

1. **`estado.json` corrompido, ausente ou gravado pela metade** (queda de energia). O app abre do mesmo jeito: renomeia o arquivo para `estado.json.corrompido`, começa vazio, mostra um aviso e não perde backups válidos. A gravação é atômica, com arquivo temporário e troca. Testado na Tarefa 2.
2. **Um ajuste falha no meio de um lote** (acesso negado, comando com código de saída diferente de 0). Os outros ajustes continuam. O que falhou entra em `Falhas`, e o backup `Original` dele já estava gravado antes da escrita, então ainda dá para desfazer. Testado na Tarefa 3.
3. **O Windows ignora a criação do ponto de restauração em silêncio.** O app não marca o ponto como criado, e os Agressivos continuam bloqueados. O valor de `SystemRestorePointCreationFrequency` volta ao que era mesmo se houver exceção. Testado na Tarefa 4.
4. **PC com mais de uma GPU (Intel integrada + NVIDIA), sem adaptador de rede ativo ou com WMI falhando.** As opções NVIDIA aparecem se *qualquer* GPU for NVIDIA. Sem adaptador, as opções de NIC e DNS ficam ocultas. Se a detecção falhar, o valor é "desconhecido" e o app não trava. Testado nas Tarefas 7 e 10.
5. **Adaptador de rede trocado ou removido entre aplicar e desfazer.** O backup vira órfão: é ignorado com aviso e mantido no arquivo, e o resto do "Reverter tudo" continua. Testado nas Tarefas 3 e 7.

---

## Estrutura de arquivos

```
OtimizadorJogos.sln
src/OtimizadorJogos.Core/
  Modelos.cs                 Nivel, Hardware, AdaptadorRede, Valores (helpers)
  IAjuste.cs                 IAjuste, AjusteBase, AdaptadorAusenteException
  Sistema/Interfaces.cs      IRegistro, IComando, IServicos, IRede, INvidia, IPontoRestauracao, IRelogio, ILog
  ValorRegistro.cs           codec string <-> valor de registro
  ArmazemEstado.cs           estado.json
  MotorDeAjustes.cs          aplicar/desfazer/reverter tudo
  ServicoPontoRestauracao.cs
  Ajustes/AjusteRegistro.cs + CatalogoRegistro.cs
  Ajustes/AjustesEnergia.cs
  Ajustes/AjustesServicos.cs + AjustesBcd.cs
  Ajustes/AjustesRede.cs
  Ajustes/AjustesNvidia.cs
  Ajustes/Inicializacao.cs + LimpadorTemporarios.cs
  Ajustes/Catalogo.cs        monta a lista completa
  Verificacoes.cs
  ViewModels/*.cs
src/OtimizadorJogos.Sistema/   implementações reais
src/OtimizadorJogos.App/       WPF
tests/OtimizadorJogos.Tests/   xUnit + Fakes/
docs/roteiro-teste-pc-jogo.md
```

---

### Tarefa 1: Solução, git e modelos base

**Files:**
- Create: `.gitignore`, `OtimizadorJogos.sln`, os 4 `.csproj`, `src/OtimizadorJogos.Core/Modelos.cs`, `IAjuste.cs`, `Sistema/Interfaces.cs`, `ValorRegistro.cs`
- Test: `tests/OtimizadorJogos.Tests/ValorRegistroTests.cs`, `ValoresTests.cs`

**Interfaces:**
- Produces:
  - `enum Nivel { Seguro, Agressivo }`
  - `record AdaptadorRede(string Nome, string InterfaceGuid, string Descricao)`
  - `record Hardware(bool CpuAmd, bool TemNvidia, bool DiscoSistemaSsd, AdaptadorRede? Adaptador, bool VanguardInstalado, string Resumo)`
  - `static class Valores`:
    - `IReadOnlyDictionary<string,string?> De(params (string, string?)[] pares)`
    - `bool Iguais(IReadOnlyDictionary<string,string?> a, IReadOnlyDictionary<string,string?> b)`
  - `interface IAjuste`:
    - `string Id`, `string Nome`, `string Descricao`, `Nivel Nivel`, `bool ExigeReinicio`
    - `bool SeAplica(Hardware hw)`, `string? Aviso(Hardware hw)`
    - `IReadOnlyDictionary<string,string?> LerValores()`
    - `IReadOnlyDictionary<string,string?> ValoresOtimizados`, `IReadOnlyDictionary<string,string?> ValoresPadraoWindows`
    - `bool EstaAplicado(IReadOnlyDictionary<string,string?> atuais)`
    - `void Gravar(IReadOnlyDictionary<string,string?> valores)`
  - `abstract class AjusteBase : IAjuste`. O `EstaAplicado` padrão é `Valores.Iguais(atuais, ValoresOtimizados)`, e o `Aviso` padrão é `null`.
  - `class AdaptadorAusenteException : Exception`
  - Interfaces de sistema:
    - `IRegistro`: `string? Ler(string chave, string nome)`, `void Gravar(string chave, string nome, string valorCodificado)`, `void Apagar(string chave, string nome)`, `IReadOnlyList<string> NomesDeValores(string chave)`
    - `IComando`: `ResultadoComando Executar(string exe, string args)`, com `record ResultadoComando(int Codigo, string Saida)`
    - `IServicos`: `string? LerInicio(string nome)`, `void DefinirInicio(string nome, string inicio)`, `bool Existe(string nome)`
    - `IRede` (definida na Tarefa 7), `INvidia` (Tarefa 8), `IPontoRestauracao` (Tarefa 4)
    - `IRelogio`: `DateTimeOffset Agora`
    - `ILog`: `void Registrar(string linha)`
  - O valor de `IServicos.LerInicio` é um destes: `"Automatic"`, `"AutomaticDelayed"`, `"Manual"`, `"Disabled"` ou `null` se o serviço não existir.
  - Chave de registro: texto com o hive por extenso, como `HKEY_CURRENT_USER\Software\...`.
  - `static class ValorRegistro` define o codec dos valores de registro como texto:
    - `"dword:<decimal>"`, `"sz:<texto>"` e `"bin:<hex minúsculo>"`;
    - `null` quer dizer valor ausente.
    - Métodos: `string? Codificar(object? valor, RegistryValueKind tipo)` e `(object Valor, RegistryValueKind Tipo) Decodificar(string codificado)`.

- [ ] **Step 1:** Rodar `git init` e criar o `.gitignore` (bin/, obj/, *.user, .vs/). Criar a solução com `dotnet new sln -n OtimizadorJogos`, os projetos `classlib` Core e Sistema, `wpf` App e `xunit` Tests, todos com `net10.0-windows`, e as referências: Sistema→Core, App→Core+Sistema, Tests→Core+Sistema.
- [ ] **Step 2: Escrever os testes que devem falhar**
  - `ValorRegistroTests`:
    - `Codificar(1, DWord) == "dword:1"`;
    - `Codificar("0", String) == "sz:0"`;
    - `Codificar(new byte[]{3,0}, Binary) == "bin:0300"`;
    - `Codificar(null, DWord) == null`;
    - o par `Decodificar(Codificar(x))` devolve o valor original para cada um dos três tipos;
    - `Codificar(0xFFFFFFFF unchecked como int, DWord) == "dword:4294967295"`.
  - `ValoresTests`:
    - `Iguais` é verdadeiro com chaves e valores iguais em qualquer ordem;
    - é falso quando falta uma chave;
    - trata `null` como valor (`{a:null}` é igual a `{a:null}` e diferente de `{a:"x"}`).
- [ ] **Step 3:** `dotnet test` → FAIL (os tipos ainda não existem).
- [ ] **Step 4:** Implementar os tipos acima. O DWORD é sempre guardado como `uint` em decimal.
- [ ] **Step 5:** `dotnet test` → PASS.
- [ ] **Step 6:** Commit `chore: solução, modelos e codec de registro`. Inclua `docs/` no commit, porque spec e plano ainda não foram versionados.

---

### Tarefa 2: ArmazemEstado (estado.json)

**Files:**
- Create: `src/OtimizadorJogos.Core/ArmazemEstado.cs`
- Test: `tests/OtimizadorJogos.Tests/ArmazemEstadoTests.cs`

**Interfaces:**
- Produces:
  - `record Backup(Dictionary<string,string?> Original, Dictionary<string,string?> Aplicado, DateTimeOffset Data, bool Orfao = false)`
  - `class ArmazemEstado`:
    - `static ArmazemEstado Carregar(string caminho, out string? aviso)`
    - `DateTimeOffset? UltimoPonto { get; set; }`
    - `Backup? Obter(string id)`, `void Definir(string id, Backup b)`, `void Remover(string id)`
    - `IReadOnlyCollection<string> Ids`
    - `void Salvar()`

- [ ] **Step 1: Testes** (com uma pasta temporária por teste)
  - `Carregar_ArquivoAusente_ComecaVazio`: `aviso == null` e `Ids` vazio.
  - `SalvarECarregar_PreservaTudo`: guarda `Original` com um valor `null`, `Aplicado`, `Data`, `Orfao=true` e `UltimoPonto`, e confere tudo depois de recarregar.
  - `Carregar_JsonCorrompido_RenomeiaEAvisa`: o conteúdo `"{lixo"` gera `aviso != null`. Depois disso, `estado.json.corrompido` existe com o conteúdo original e `Ids` está vazio.
  - `Salvar_NaoDeixaArquivoTemporario`: depois de `Salvar`, a pasta só tem `estado.json`.
  - `Carregar_CriaPastaSeNaoExistir`.
- [ ] **Step 2:** Rodar `dotnet test --filter ArmazemEstadoTests` → FAIL.
- [ ] **Step 3:** Implementar com `System.Text.Json`. A gravação escreve em `estado.json.tmp` e depois chama `File.Move(tmp, final, overwrite: true)`.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: armazém de estado com gravação atômica`.

---

### Tarefa 3: MotorDeAjustes

**Files:**
- Create: `src/OtimizadorJogos.Core/MotorDeAjustes.cs`
- Test: `tests/OtimizadorJogos.Tests/MotorDeAjustesTests.cs` e `tests/OtimizadorJogos.Tests/Fakes/AjusteFake.cs`

**Interfaces:**
- Consumes: `IAjuste`, `Hardware`, `ArmazemEstado`, `IRelogio`, `ILog` e `AdaptadorAusenteException`.
- Produces:
  - `record EstadoAjuste(IAjuste Ajuste, bool Aplicado)`
  - `record ResultadoAplicacao(IReadOnlyList<string> Sucesso, IReadOnlyList<(string Id, string Erro)> Falhas, IReadOnlyList<string> Ignorados, bool PrecisaReiniciar)`
  - `class MotorDeAjustes(IReadOnlyList<IAjuste> catalogo, Hardware hw, ArmazemEstado armazem, IRelogio relogio, ILog log)`, com os membros:
    - `IReadOnlyList<EstadoAjuste> Ler()`: só lista os ajustes em que `SeAplica(hw)` é verdadeiro.
    - `bool TemPontoHoje`: verdadeiro quando `armazem.UltimoPonto?.LocalDateTime.Date == relogio.Agora.LocalDateTime.Date`.
    - `ResultadoAplicacao Aplicar(IReadOnlyCollection<string> ligar, IReadOnlyCollection<string> desligar, Func<IAjuste,bool> confirmarConflito)`
    - `ResultadoAplicacao ReverterTudo(Func<IAjuste,bool> confirmarConflito)`
- `AjusteFake`: guarda os valores em memória. Pode ser configurado para lançar uma exceção no `Gravar` e para responder qualquer coisa em `SeAplica`.

**Regras (do spec):**
- **Ligar:**
  1. Ler os valores atuais.
  2. Se ainda não houver backup, gravar `Backup(Original=atuais, Aplicado=ValoresOtimizados)` e chamar `armazem.Salvar()` **antes** de `Gravar`.
  3. Chamar `Gravar(ValoresOtimizados)` e registrar no log antes/depois.
- **Desligar:**
  - Sem backup: gravar `ValoresPadraoWindows`.
  - Com backup e atual igual a `Aplicado`: gravar `Original`. Se `Original` for igual a `ValoresOtimizados` (o ajuste já estava assim antes do app), gravar `ValoresPadraoWindows`.
  - Com backup e atual diferente de `Aplicado`: perguntar com `confirmarConflito`. Se a resposta for não, o ajuste vai para `Ignorados` e o backup é mantido.
  - Depois de gravar com sucesso, remover o backup.
- **Agressivo em `ligar` com `!TemPontoHoje`:** o ajuste vai para `Falhas` com o erro `"ponto-necessario"` e não é gravado.
- **Exceção em `Gravar`:** o ajuste vai para `Falhas` com a mensagem, e o lote continua.
- **`AdaptadorAusenteException`:** o backup é marcado com `Orfao=true`, o ajuste vai para `Ignorados` e o lote continua.
- **`ReverterTudo`:** equivale a desligar todos os ids do armazém que não são órfãos. Se um id não existir no catálogo, ele vai para `Ignorados`.
- **`PrecisaReiniciar`:** é verdadeiro quando algum ajuste com `ExigeReinicio` termina em `Sucesso`.

- [ ] **Step 1: Testes** (um para cada regra; nomes de referência)
  - `Ligar_SalvaOriginalAntesDeGravar`
  - `Ligar_SegundaVez_NaoSobrescreveOriginal`
  - `Desligar_VoltaAoOriginal`
  - `Desligar_SemBackup_GravaPadraoWindows`
  - `Desligar_OriginalJaOtimizado_GravaPadraoWindows`
  - `Desligar_ValorMudouDepois_PerguntaENaoGravaSeRecusar`
  - `Desligar_ValorMudouDepois_GravaOriginalSeConfirmar`
  - `Ligar_Agressivo_SemPontoHoje_FalhaPontoNecessario`
  - `Ligar_Agressivo_ComPontoHoje_Grava`
  - `Lote_FalhaEmUm_OutrosContinuamEOriginalFicaSalvo`
  - `Desligar_AdaptadorAusente_MarcaOrfaoEIgnora`
  - `ReverterTudo_PulaOrfaosEIdsDesconhecidos`
  - `Ler_OcultaQuemNaoSeAplica`
  - `PrecisaReiniciar_SoQuandoAjusteComReinicioTeveSucesso`
- [ ] **Step 2:** `dotnet test --filter MotorDeAjustesTests` → FAIL.
- [ ] **Step 3:** Implementar `MotorDeAjustes`.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: motor de aplicar e desfazer ajustes`.

---

### Tarefa 4: Ponto de restauração

**Files:**
- Create: `src/OtimizadorJogos.Core/ServicoPontoRestauracao.cs`
- Modify: `Sistema/Interfaces.cs`, para incluir `IPontoRestauracao`
- Test: `tests/OtimizadorJogos.Tests/ServicoPontoRestauracaoTests.cs`

**Interfaces:**
- Produces:
  - `interface IPontoRestauracao`:
    - `bool ProtecaoLigada()`
    - `void LigarProtecao()`
    - `bool Criar(string descricao)`: devolve verdadeiro só se o número de pontos aumentou.
  - `enum ResultadoPonto { Criado, ProtecaoDesligada, NaoCriado }`
  - `class ServicoPontoRestauracao(IPontoRestauracao sistema, IRegistro reg, ArmazemEstado armazem, IRelogio relogio)`:
    - `ResultadoPonto Criar(bool ligarProtecaoSeNecessario)`
- Chave de frequência: `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore`, valor `SystemRestorePointCreationFrequency`.
  1. Ler e guardar o valor atual.
  2. Gravar `dword:0`.
  3. Chamar `Criar`.
  4. Num `finally`, gravar de volta o valor guardado, ou apagar o valor se ele estava ausente.

- [ ] **Step 1: Testes**
  - `ProtecaoDesligada_SemPermissao_RetornaProtecaoDesligadaENaoCria`
  - `ProtecaoDesligada_ComPermissao_LigaECria`
  - `Criado_AtualizaUltimoPontoESalva`
  - `SistemaIgnorou_RetornaNaoCriadoENaoAtualizaUltimoPonto`
  - `Frequencia_ValorAusente_EApagadaDepois`
  - `Frequencia_ValorExistente_EhRestaurado`
  - `Frequencia_RestauradaMesmoComExcecao`
  - `Descricao_TemFormatoDoSpec`: confere `"Otimizador de Jogos — antes de 02/12/2026 14:02"` com o relógio fixo.
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: criação de ponto de restauração com contorno de 24h`.

---

### Tarefa 5: Ajustes de registro (catálogo principal)

**Files:**
- Create: `src/OtimizadorJogos.Core/Ajustes/AjusteRegistro.cs` e `CatalogoRegistro.cs`
- Test: `tests/OtimizadorJogos.Tests/AjustesRegistroTests.cs` e `Fakes/RegistroFake.cs`

**Interfaces:**
- Produces:
  - `class AjusteRegistro : AjusteBase`. Recebe id, nome, descrição, nível, reinício, uma lista de `(string Chave, string Nome, string? Otimizado, string? Padrao)`, um `Func<Hardware,string?>? aviso` opcional e um `Func<IReadOnlyDictionary<string,string?>,bool>? aplicado` opcional.
    - A chave do dicionário de valores é `"<Chave>|<Nome>"`.
    - `Gravar` com `null` chama `Apagar`.
  - `static IReadOnlyList<IAjuste> CatalogoRegistro.Criar(IRegistro reg)`

**Catálogo (valores exatos):**

| id | nível | reinício | chave \| nome → otimizado / padrão |
|---|---|---|---|
| `modo-jogo` | Seguro | não | `HKCU\Software\Microsoft\GameBar` \| `AutoGameModeEnabled` → `dword:1` / `null`. Também conta como aplicado quando o valor é `null`. |
| `game-dvr` | Seguro | não | `HKCU\System\GameConfigStore` \| `GameDVR_Enabled` → `dword:0` / `dword:1`; `HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR` \| `AppCaptureEnabled` → `dword:0` / `null` |
| `mouse-sem-aceleracao` | Seguro | sim (logoff) | `HKCU\Control Panel\Mouse` \| `MouseSpeed` → `sz:0` / `sz:1`; `MouseThreshold1` → `sz:0` / `sz:6`; `MouseThreshold2` → `sz:0` / `sz:10` |
| `apps-segundo-plano` | Seguro | não | `HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications` \| `GlobalUserDisabled` → `dword:1` / `null` |
| `entrega-sem-p2p` | Seguro | não | `HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization` \| `DODownloadMode` → `dword:0` / `null` |
| `efeitos-visuais` | Seguro | sim (logoff) | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects` \| `VisualFXSetting` → `dword:2` / `null`; `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` \| `EnableTransparency` → `dword:0` / `dword:1` |
| `hvci-desligado` | Agressivo | sim | `HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity` \| `Enabled` → `dword:0` / `dword:1` |
| `hags` | Agressivo | sim | `HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers` \| `HwSchMode` → `dword:2` / `dword:1` |

(`HKCU` e `HKLM` vão por extenso no código.)

**Textos:**
- Os textos de `Descricao` (o ⓘ) ficam a critério do construtor. Cada um tem uma ou duas linhas e diz o que o ajuste faz, o ganho esperado e o risco, conforme o spec.
- `hvci-desligado`, quando `hw.VanguardInstalado` é verdadeiro, mostra o aviso exato: `"Valorant: se aparecer VAN: Restriction, religue este ajuste e reinicie."`

- [ ] **Step 1: Testes**
  - `Ler_MontaChavesComBarraVertical`
  - `Gravar_Null_ApagaValor`
  - `ModoJogo_ValorAusente_ContaComoAplicado`
  - `Catalogo_TemOsOitoIdsComNiveisDoSpec`
  - `Hvci_ComVanguard_TemAvisoValorant`
  - `Hvci_SemVanguard_SemAviso`
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5: Conferir no PC de desenvolvimento, só lendo.** Rodar `reg query` em cada chave da tabela e registrar em `docs/valores-conferidos.md` o que existe e o valor atual. Ajustar a tabela e os padrões se algo divergir.
- [ ] **Step 6:** Commit `feat: ajustes de registro`.

---

### Tarefa 6: Energia, serviços e BCD

**Files:**
- Create: `src/OtimizadorJogos.Core/Ajustes/AjustesEnergia.cs`, `AjustesServicos.cs` e `AjustesBcd.cs`
- Test: `tests/OtimizadorJogos.Tests/AjustesEnergiaTests.cs`, `AjustesServicosBcdTests.cs` e `Fakes/ComandoFake.cs` (devolve uma saída gravada por argumento e registra as chamadas)

**Interfaces:**
- Consumes: `IComando`, `IServicos`
- Produces: `static IReadOnlyList<IAjuste> AjustesEnergia.Criar(IComando cmd)`, `AjustesServicos.Criar(IServicos s)` e `AjustesBcd.Criar(IComando cmd)`.

**`plano-alto-desempenho`** (Seguro, sem reinício)
- Valores:
  - `ativo` = GUID do plano ativo, lido de `powercfg /getactivescheme` com regex de GUID;
  - `criado` = GUID do plano criado pelo app, ou `null`.
- Otimizado: o plano `8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c` ou a cópia criada.
- Aplicado quando `ativo` é 8c5e… ou quando `ativo` é o GUID cujo nome em `powercfg /list` é `Otimizador de Jogos`.
- Ao gravar o otimizado:
  1. Se 8c5e… não aparecer em `/list`, executar `powercfg -duplicatescheme 8c5e7fda-…`. Se falhar, usar `e9a42b02-d5df-448d-aa00-03f14749eb61`.
  2. Executar `powercfg /changename <novo> "Otimizador de Jogos"`.
  3. Executar `setactive`.
- Ao gravar o original: `setactive <ativo>` e, se `criado` não for nulo, `powercfg /delete <criado>`.
- Padrão do Windows: `381b4222-f694-41f0-9685-ff5bb260df2e`.

**`processador-maximo`** (Agressivo, sem reinício)
- Valores `procmin` e `cpmin`, lidos de `powercfg /qh SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN` e `CPMINCORES`. O valor AC é o **primeiro** `0x[0-9a-fA-F]{8}` depois da linha do índice. O teste usa uma saída em PT-BR gravada como fixture.
- Otimizado: 100 / 100. Padrão: 5 / 0.
- Grava com `/setacvalueindex SCHEME_CURRENT SUB_PROCESSOR <alias> <n>` e depois `/setactive SCHEME_CURRENT`.

**Serviços** (Agressivos, sem reinício)
- `sysmain-desligado`:
  - aparece só quando `hw.DiscoSistemaSsd` é verdadeiro;
  - valor `inicio`: otimizado `"Disabled"`, padrão `"Automatic"`.
- `pesquisa-desligada` (serviço `WSearch`):
  - otimizado `"Disabled"`, padrão `"AutomaticDelayed"`.
- Ambos aparecem só se o serviço existir.
- Parar e iniciar o serviço fica dentro de `IServicos.DefinirInicio` na implementação real.

**BCD**
- `hypervisor-desligado` (Agressivo, com reinício):
  - valor `hypervisorlaunchtype`, lido de `bcdedit /enum {current}` com a regex `hypervisorlaunchtype\s+(\w+)`; vale `null` quando ausente;
  - otimizado `"Off"`, padrão `null`;
  - grava `null` com `/deletevalue {current} hypervisorlaunchtype`;
  - aviso: `"Quebra WSL2, Docker, Sandbox e emuladores Android."`, mais a frase do Valorant quando houver Vanguard.
- `relogio-padrao` (Seguro, com reinício):
  - valor `useplatformclock`, lido com a mesma regex;
  - otimizado `null`, padrão `null`.

- [ ] **Step 1: Testes**
  - `Plano_Existe_SoAtiva`
  - `Plano_Ausente_DuplicaRenomeiaEAtiva`
  - `Plano_DuplicarFalha_UsaUltimate`
  - `Plano_Desfazer_AtivaOriginalEApagaCriado`
  - `Plano_SaidaEmPortugues_LeGuid`
  - `ProcMax_LePrimeiroHexComoAC`
  - `ProcMax_GravaEReativaPlano`
  - `SysMain_SoComSsd`
  - `Servico_Inexistente_NaoSeAplica`
  - `Hypervisor_Ausente_LeNull`
  - `Hypervisor_GravarNull_UsaDeleteValue`
  - `Hypervisor_AvisoComVanguard`
  - `ComandoCodigoDiferenteDeZero_LancaExcecao`
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5: Conferir no PC de desenvolvimento, só lendo.** Rodar `powercfg /list`, `powercfg /qh SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN` e `bcdedit /enum {current}` (como administrador). Salvar as saídas reais como fixtures dos testes.
- [ ] **Step 6:** Commit `feat: ajustes de energia, serviços e bcd`.

---

### Tarefa 7: Rede (NIC e DNS)

**Files:**
- Create: `src/OtimizadorJogos.Core/Ajustes/AjustesRede.cs`
- Modify: `Sistema/Interfaces.cs`, para incluir `IRede`
- Test: `tests/OtimizadorJogos.Tests/AjustesRedeTests.cs` e `Fakes/RedeFake.cs`

**Interfaces:**
- Produces:
  - `record PropriedadeNic(string Palavra, string Valor)`. Usa o `RegistryKeyword`, que não é traduzido, em vez do nome exibido.
  - `interface IRede`:
    - `bool Existe(string guid)`
    - `IReadOnlyList<PropriedadeNic> LerPropriedades(string guid)`
    - `void DefinirPropriedade(string guid, string palavra, string valor)`
    - `IReadOnlyList<string> LerDns(string guid)`: lista vazia quando o DNS é automático.
    - `void DefinirDns(string guid, IReadOnlyList<string> servidores)`: lista vazia volta para automático.
  - `static IReadOnlyList<IAjuste> AjustesRede.Criar(IRede rede, AdaptadorRede? adaptador)`. Se `adaptador` for null, devolve uma lista vazia.

**Ajustes**
- A chave dos valores é `"<guid>|<palavra>"` e `"<guid>|dns"`.
- `nic-economia-energia` (Seguro):
  - palavras `*EEE`, `EEE`, `EnableGreenEthernet`, `AdvancedEEE`, `EnableEEE`;
  - entram só as que existem no adaptador, todas com otimizado `"0"`;
  - padrão `"1"`;
  - `SeAplica` só quando pelo menos uma das palavras existe.
- `nic-interrupt-moderation` (Agressivo):
  - palavra `*InterruptModeration`, otimizado `"0"`, padrão `"1"`.
- `dns-cloudflare` (Seguro):
  - o valor é a lista separada por vírgula; otimizado `"1.1.1.1,1.0.0.1"`; padrão `""`.
- Em `Gravar` e `LerValores`: se `!rede.Existe(guid)`, lançar `AdaptadorAusenteException`.

- [ ] **Step 1: Testes**
  - `SemAdaptador_ListaVazia`
  - `Eee_SoIncluiPalavrasExistentes`
  - `Eee_NenhumaPalavra_NaoSeAplica`
  - `Dns_VazioEhAutomatico`
  - `Dns_GravaEVolta`
  - `AdaptadorSumiu_GravarLancaAdaptadorAusente`
  - `Chaves_IncluemGuid`
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: ajustes de rede`.

---

### Tarefa 8: NVIDIA

**Files:**
- Create: `src/OtimizadorJogos.Core/Ajustes/AjustesNvidia.cs`
- Modify: `Sistema/Interfaces.cs`, para incluir `INvidia`
- Test: `tests/OtimizadorJogos.Tests/AjustesNvidiaTests.cs` e `Fakes/NvidiaFake.cs`

**Interfaces:**
- Produces:
  - `interface INvidia`:
    - `bool Disponivel`
    - `uint? LerGlobal(uint settingId)`: devolve `null` quando o valor não está definido no perfil global.
    - `void GravarGlobal(uint settingId, uint valor)`
    - `void RestaurarPadraoGlobal(uint settingId)`
  - `static IReadOnlyList<IAjuste> AjustesNvidia.Criar(INvidia nv)`

**Ajustes** (todos Seguros, sem reinício, com `SeAplica` igual a `hw.TemNvidia && nv.Disponivel`)
- A chave do valor é o setting ID em hexadecimal, e o valor é o decimal ou `null`.
- Padrão do Windows: tudo `null`. `Gravar(null)` chama `RestaurarPadraoGlobal`.
- `nvidia-desempenho-maximo`: `PREFERRED_PSTATE` `0x1057EB71`, com otimizado `1` (prefer maximum performance).
- `nvidia-cache-shader`: `0x00AC8497`, com otimizado igual a 10 GB na unidade que o header definir.
- `nvidia-baixa-latencia`: `PRERENDERLIMIT` `0x007BA09E`, com otimizado `1` (On).
  - Descrição: `"Jogos com Reflex (como Valorant) usam o Reflex no lugar deste ajuste."`

- [ ] **Step 1:** Baixar o `NvApiDriverSettings.h` do repositório oficial NVIDIA/nvapi e conferir os três IDs, os valores e a unidade do cache de shader. Corrigir as constantes e anotar em `docs/valores-conferidos.md`.
- [ ] **Step 2: Testes**
  - `SemNvidia_NaoSeAplica`
  - `NvidiaIndisponivel_NaoSeAplica`
  - `Gravar_Null_RestauraPadrao`
  - `ValorIndefinido_LeNull`
  - `IdsConferemComHeader` (constantes)
- [ ] **Step 3:** Rodar o filtro → FAIL.
- [ ] **Step 4:** Implementar.
- [ ] **Step 5:** Rodar o filtro → PASS.
- [ ] **Step 6:** Commit `feat: ajustes nvidia`.

---

### Tarefa 9: Inicialização, temporários e catálogo completo

**Files:**
- Create: `src/OtimizadorJogos.Core/Ajustes/Inicializacao.cs`, `LimpadorTemporarios.cs` e `Catalogo.cs`
- Test: `tests/OtimizadorJogos.Tests/InicializacaoTests.cs`, `LimpadorTemporariosTests.cs` e `CatalogoTests.cs`

**Interfaces:**
- Produces:
  - `static IReadOnlyList<IAjuste> Inicializacao.Listar(IRegistro reg, IRelogio relogio)`
  - `long LimpadorTemporarios.Limpar(IEnumerable<string> pastas)`: devolve os bytes liberados e ignora arquivos em uso.
  - `static IReadOnlyList<IAjuste> Catalogo.Criar(IRegistro reg, IComando cmd, IServicos s, IRede rede, INvidia nv, Hardware hw, IRelogio relogio)`: junta tudo na ordem Seguros e depois Agressivos.

**Inicialização**
- Fontes das entradas:
  - nomes de `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` e `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`;
  - pasta Inicializar do usuário.
- Cada entrada vira um `IAjuste`:
  - id `inic:<Run|RunMachine|Pasta>:<nome>`, nível Seguro;
  - o valor fica em `...\Explorer\StartupApproved\<Run|Run|StartupFolder>`, no hive correspondente.
- Estados:
  - "aplicado" = desativado = primeiro byte ímpar;
  - valor ausente = ativado;
  - otimizado: `bin:03000000` seguido do FILETIME de `relogio.Agora` (12 bytes);
  - padrão: `bin:020000000000000000000000`.
- Para a interface: essa aba mostra o interruptor invertido ("Inicia com o Windows").

**Temporários**
- Pastas: `%TEMP%` e `%WINDIR%\Temp`.
- Não é um `IAjuste`: o botão chama `Limpar` diretamente.

- [ ] **Step 1: Testes**
  - `Inic_ValorAusente_EhAtivado`
  - `Inic_PrimeiroByteImpar_EhDesativado`
  - `Inic_Desativar_GravaFiletime`
  - `Inic_IdsUnicosPorLocal`
  - `Limpar_ApagaEContaBytes`
  - `Limpar_ArquivoEmUso_Ignora` (o teste mantém um `FileStream` aberto)
  - `Catalogo_SemNvidiaSemAdaptador_NaoTemNvidiaNemRede`
  - `Catalogo_SegurosAntesDeAgressivos`
  - `Catalogo_IdsUnicos`
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: inicialização, limpeza e catálogo`.

---

### Tarefa 10: Verificações e dicas

**Files:**
- Create: `src/OtimizadorJogos.Core/Verificacoes.cs`
- Test: `tests/OtimizadorJogos.Tests/VerificacoesTests.cs`

**Interfaces:**
- Produces:
  - `enum Situacao { Ok, Atencao, Desconhecido }`
  - `record Verificacao(string Titulo, string Detalhe, Situacao Situacao)`
  - `record Monitor(string Nome, int HzAtual, int HzMaximo)`
  - `record DadosSistema(IReadOnlyList<Monitor>? Monitores, int? MemoriaMhzConfigurada, int? MemoriaMhzNominal, bool CpuAmd, bool? ChipsetAmdInstalado)`
    - `null` em qualquer campo significa que a detecção falhou, e o resultado é `Desconhecido`.
  - `static IReadOnlyList<Verificacao> Verificador.Avaliar(DadosSistema d)`
  - `static IReadOnlyList<string> Verificador.Dicas(bool temNvidia)`

**Verificações**
- **Monitor:** uma verificação por monitor. `Atencao` se `HzAtual < HzMaximo`, com o detalhe `"Configurado em {atual} Hz, suporta {max} Hz. Configurações > Vídeo > Vídeo avançado."`
- **Memória:** `Atencao` se a velocidade configurada for menor que a nominal × 0,95, com o detalhe orientando ligar EXPO/XMP na BIOS.
- **Chipset AMD:** só aparece quando `CpuAmd` é verdadeiro.

**Dicas** (texto fixo)
- Reflex "On + Boost" no Valorant.
- G-SYNC ligado, V-Sync ligado no painel NVIDIA e FPS limitado ~3 abaixo da taxa do monitor. Essa dica só aparece quando `temNvidia` é verdadeiro.

- [ ] **Step 1: Testes**
  - `Monitor_AbaixoDoMaximo_Atencao`
  - `Monitor_NoMaximo_Ok`
  - `DoisMonitores_UmaVerificacaoCada`
  - `Monitores_Null_Desconhecido`
  - `Memoria_SemExpo_Atencao`
  - `Memoria_Null_Desconhecido`
  - `Chipset_SoComAmd`
  - `Dicas_GsyncSoComNvidia`
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: verificações e dicas`.

---

### Tarefa 11: Implementações reais — registro, comandos, serviços, ponto de restauração, log

**Files:**
- Create: `src/OtimizadorJogos.Sistema/RegistroWindows.cs`, `ComandoWindows.cs`, `ServicosWindows.cs`, `PontoRestauracaoWindows.cs`, `LogArquivo.cs` e `RelogioSistema.cs`
- Test: `tests/OtimizadorJogos.Tests/Integracao/SistemaLeituraTests.cs` (trait `Categoria=Integracao`, só leitura)

**Interfaces:**
- Consumes: as interfaces da Tarefa 1 e `IPontoRestauracao` da Tarefa 4.

**Implementações**
- `RegistroWindows`:
  - usa `Microsoft.Win32.Registry` com `RegistryView.Registry64`;
  - converte com `ValorRegistro`;
  - cria a chave se ela não existir ao gravar.
- `ComandoWindows`:
  - usa `Process` com `CreateNoWindow` e redireciona a saída padrão e a de erro;
  - tem timeout de 60 s;
  - executáveis só de `%WINDIR%\System32` (caminho absoluto).
- `ServicosWindows`:
  - lê e grava `Start` e `DelayedAutostart` em `HKLM\SYSTEM\CurrentControlSet\Services\<nome>`;
  - ao gravar `"Disabled"`, também para o serviço com `ServiceController`, ignorando o caso de ele já estar parado.
- `PontoRestauracaoWindows`:
  - `ProtecaoLigada` verifica se existe a configuração SR de C: (WMI `root\default:SystemRestoreConfig` ou `vssadmin list shadowstorage`; o construtor escolhe);
  - `LigarProtecao` chama o método `Enable("C:\\")` da classe WMI `root\default:SystemRestore`;
  - `Criar` conta as instâncias de `SystemRestore` antes e depois de `CreateRestorePoint(desc, 12, 100)`.
- `LogArquivo`: grava `yyyy-MM-dd HH:mm:ss  <linha>` em `%ProgramData%\OtimizadorJogos\log.txt`.

- [ ] **Step 1: Testes de leitura**
  - `Registro_LeValorConhecido`: lê `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion` | `CurrentBuild` e verifica que começa com `"sz:"`.
  - `Comando_PowercfgList_TemGuid`
  - `Servicos_LeInicioDeWSearch`
  - `Ponto_ProtecaoLigada_NaoLanca`
- [ ] **Step 2:** `dotnet test --filter "Categoria=Integracao"` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS. Os testes do PowerShell precisam rodar elevados. Se não for possível elevar, anote isso e rode apenas os que funcionam sem privilégio.
- [ ] **Step 5:** Commit `feat: implementações reais do sistema (parte 1)`.

---

### Tarefa 12: Implementações reais — detecção de hardware, rede, NVIDIA, dados de verificação

**Files:**
- Create: `src/OtimizadorJogos.Sistema/DetectorHardware.cs`, `RedeWindows.cs`, `NvidiaWindows.cs` e `ColetorDadosSistema.cs`
- Test: `tests/OtimizadorJogos.Tests/Integracao/DeteccaoTests.cs` (só leitura)

**Interfaces:**
- Produces:
  - `Hardware DetectorHardware.Detectar()`
  - `DadosSistema ColetorDadosSistema.Coletar(bool cpuAmd)`
- Regra: nenhum método lança exceção para fora. Se algo falhar, devolve "desconhecido" (`false` ou `null`) e registra no log.

**Detecção (`DetectorHardware`)**
- CPU AMD: `Win32_Processor.Manufacturer == "AuthenticAMD"`.
- NVIDIA: alguma `Win32_VideoController` com `"NVIDIA"` no nome.
- SSD: `MSFT_Partition` com `DriveLetter` igual ao do `%SystemDrive%`, depois `DiskNumber`, depois `MSFT_PhysicalDisk.MediaType == 4`. Qualquer outro resultado conta como `false`.
- Adaptador: `MSFT_NetAdapter` com `Status Up` e `HardwareInterface=true`, preferindo `NdisPhysicalMedium == 14` (cabo). Nenhum encontrado → `null`.
- Vanguard: o serviço `vgc` existe.

**`RedeWindows`**
- Propriedades: CIM `root\StandardCimv2`, `MSFT_NetAdapterAdvancedPropertySettingData`, por `InterfaceGuid`.
  - Leitura: `RegistryKeyword` e `RegistryValue[0]`.
  - Gravação: `Set-NetAdapterAdvancedProperty -RegistryKeyword -RegistryValue` via `powershell.exe -NoProfile`.
- DNS:
  - leitura em `HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\<guid>` | `NameServer` (vazio = automático);
  - gravação com `Set-DnsClientServerAddress` (ou `-ResetServerAddresses`).

**`NvidiaWindows`**
- Usa NvAPIWrapper.Net, conferindo que funciona com .NET 10 single-file. Se não funcionar, faz P/Invoke direto em `nvapi64.dll` (`NvAPI_DRS_*`).
- `Disponivel` é `false` sem `nvapi64.dll`.

**`ColetorDadosSistema`**
- Monitores: `EnumDisplayDevices` + `EnumDisplaySettings`, com o máximo de Hz na resolução atual.
- Memória: o menor `Win32_PhysicalMemory.ConfiguredClockSpeed` e o menor `Speed`.
- Chipset AMD: algum `Win32_PnPSignedDriver` com `DriverProviderName == "Advanced Micro Devices"` e `DeviceClass == "SYSTEM"`. Se a consulta falhar, `null`.

- [ ] **Step 1: Testes no PC de desenvolvimento**
  - `Detectar_NaoLanca_EPcDevNaoTemNvidia`
  - `Detectar_AchaAdaptadorRealtek`
  - `Rede_LePropriedadesDoAdaptador`
  - `Nvidia_SemDll_Indisponivel`
  - `Coletar_AchaPeloMenosUmMonitor`
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: detecção e implementações reais (parte 2)`.

---

### Tarefa 13: ViewModel principal

**Files:**
- Create: `src/OtimizadorJogos.Core/ViewModels/PrincipalViewModel.cs`, `ItemAjusteViewModel.cs`, `IDialogos.cs` e `Comando.cs` (ICommand simples)
- Test: `tests/OtimizadorJogos.Tests/PrincipalViewModelTests.cs`

**Interfaces:**
- Consumes: `MotorDeAjustes`, `ServicoPontoRestauracao`, `Verificador`, `LimpadorTemporarios`.
- Produces:
  - `interface IDialogos`:
    - `bool Confirmar(string titulo, string texto)`
    - `void Informar(string texto)`
  - `class ItemAjusteViewModel`: `IAjuste Ajuste`, `bool Ligado` (desejado), `bool NoSistema`, `bool Pendente`, `string? Aviso`.
  - `class PrincipalViewModel(MotorDeAjustes motor, ServicoPontoRestauracao ponto, IDialogos dlg, Hardware hw, DadosSistema dados, Func<long> limpar, bool soLer)`, com os membros:
    - `Seguros`, `Agressivos`, `Inicializacao`: `ObservableCollection<ItemAjusteViewModel>`
    - `Verificacoes`: `IReadOnlyList<Verificacao>`
    - `Dicas`: `IReadOnlyList<string>`
    - `ResumoHardware`, `TextoUltimoPonto`, `TextoPendentes`: strings
    - `ICommand AplicarCmd, ReverterTudoCmd, CriarPontoCmd, LimparTempCmd`
    - `bool SoLer`

**Fluxo de "Aplicar"**
1. Para cada Agressivo pendente que vai ser ligado, pedir `Confirmar` com a descrição e o aviso. Uma recusa cancela tudo.
2. Se houver Agressivo sendo ligado e `!motor.TemPontoHoje`, pedir `Confirmar("Ponto de restauração necessário", …)`.
   - Se a resposta for sim, criar o ponto. Se a proteção estiver desligada, pedir outra confirmação e chamar `Criar(true)`.
   - Se a resposta for não, ou se o resultado não for `Criado`, cancelar e `Informar` o motivo.
3. Se só houver Seguros e `!TemPontoHoje`, pedir `Confirmar("Criar ponto antes? (recomendado)")`. Uma recusa segue sem criar o ponto.
4. Chamar `motor.Aplicar(...)`, usando `confirmarConflito` com `dlg.Confirmar`. Depois, recarregar o estado e `Informar` as falhas, os ignorados e se é preciso reiniciar.

**Outros comportamentos**
- `TextoPendentes` mostra `"{n} mudanças pendentes · {m} pede(m) reinício"`.
- `SoLer` desabilita Aplicar, Reverter tudo e Limpar temporários.

- [ ] **Step 1: Testes** (com motor e serviço reais sobre fakes da Tarefa 3–5, e um `DialogosFake` com respostas em fila)
  - `Abrir_InterruptoresRefletemSistema`
  - `MudarInterruptor_ContaPendente`
  - `Aplicar_AgressivoSemPonto_PedeECriaPonto`
  - `Aplicar_AgressivoRecusaPonto_NaoAplicaNada`
  - `Aplicar_PontoNaoCriado_CancelaEInforma`
  - `Aplicar_SoSeguros_RecusaPonto_AplicaMesmoAssim`
  - `Aplicar_RecusaAvisoAgressivo_CancelaTudo`
  - `SoLer_DesabilitaComandos`
  - `TextoPendentes_ContaReinicio`
- [ ] **Step 2:** Rodar o filtro → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Rodar o filtro → PASS.
- [ ] **Step 5:** Commit `feat: viewmodel principal`.

---

### Tarefa 14: Janela WPF, montagem e publicação

**Files:**
- Create: `src/OtimizadorJogos.App/App.xaml(.cs)`, `MainWindow.xaml(.cs)`, `DialogosWpf.cs`, `app.manifest`
- Create: `docs/roteiro-teste-pc-jogo.md`

**Montagem (`App.OnStartup`)**
1. Criar as implementações reais.
2. Chamar `ArmazemEstado.Carregar`. Se houver aviso, mostrar com `MessageBox`.
3. Executar `DetectorHardware.Detectar`, `Catalogo.Criar`, `ColetorDadosSistema.Coletar` e criar o `PrincipalViewModel`.
4. O argumento `--so-ler` liga `SoLer`.
5. Se a conta elevada for diferente da conta da sessão interativa (comparar `WindowsIdentity.GetCurrent().Name` com o dono do processo `explorer.exe`), avisar: `"O app está rodando com outra conta; ajustes de usuário (mouse, Game DVR...) vão para essa conta."`

**Layout (do spec)**
- Cabeçalho com o resumo do hardware, o último ponto de restauração e o botão [Criar agora].
- Abas Seguros, Agressivos, Inicialização e Verificações. Na aba Inicialização, o interruptor é invertido e tem o rótulo "Inicia com o Windows".
- Cada item tem interruptor, nome e ⓘ (tooltip com descrição e aviso).
- Rodapé com `TextoPendentes`, [Reverter tudo] e [Aplicar]. Em modo só leitura, aparece o selo "Modo só leitura".
- O visual fica a critério do construtor.

**Publicação**
- `dotnet publish src/OtimizadorJogos.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`

**Roteiro de teste para o PC de jogo** (`docs/roteiro-teste-pc-jogo.md`). O texto é para o dono seguir e lista:
1. Copiar o `.exe` e abrir primeiro com `--so-ler`. Anotar o estado mostrado e comparar com o Windows (Configurações, painel NVIDIA, `powercfg /list`).
2. Criar um ponto de restauração pelo app e conferir em `rstrui.exe`.
3. Para cada Seguro: ligar, aplicar, conferir, desligar, aplicar e conferir que voltou.
4. "Reverter tudo" com três Seguros ligados.
5. Agressivos um por vez, reiniciando quando o app pedir. O HVCI e o hypervisor ficam por último, abrindo o Valorant depois de cada um.
6. NVIDIA: conferir no Painel de Controle NVIDIA, antes e depois.
7. Onde enviar problemas: `%ProgramData%\OtimizadorJogos\log.txt`.

- [ ] **Step 1:** Implementar a janela, a montagem e o manifesto `requireAdministrator`.
- [ ] **Step 2:** `dotnet build` → sem erros nem avisos novos. Rodar `dotnet test` (sem integração) → tudo PASS.
- [ ] **Step 3:** Abrir o app no PC de desenvolvimento **somente com `--so-ler`**. Conferir que a janela abre, que o hardware aparece como Intel/UHD 630/Realtek, que não há nada de NVIDIA e que as verificações estão preenchidas. Tirar um screenshot.
- [ ] **Step 4:** Publicar o single-file e anotar o caminho e o tamanho do `.exe`.
- [ ] **Step 5:** Escrever `docs/roteiro-teste-pc-jogo.md`.
- [ ] **Step 6:** Commit `feat: janela, publicação e roteiro de teste`.
