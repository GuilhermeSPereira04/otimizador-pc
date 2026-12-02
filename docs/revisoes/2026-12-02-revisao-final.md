# Final whole-branch review — Otimizador de Jogos (9d3cc66..0505cb3)

Reviewer: Opus, read-only. Read all of `src/` (Core, Sistema, App), the spec, the plan's Global Constraints and Review Focus, and the ledger. Ran `dotnet test --filter "Categoria!=Integracao"` once: 119/119 pass. I reviewed in passes (Core engine, then the tweak families against their real Sistema implementations, then VM/App), not hunk by hunk through the diff.

## Strengths

- The engine is small and clear. `MotorDeAjustes.Ligar` writes and saves the `Original` backup before `Gravar` (Review Focus 2). Each item runs inside its own try/catch, so one failure doesn't stop the batch. A conflict the user declines keeps the backup.
- Gravação atômica do `estado.json` (tmp + `File.Move` overwrite). A corrupted file is renamed to `.corrompido`, and `Backups ??= new()` handles `"Backups": null` (Review Focus 1).
- I checked that values round-trip (a read after `Gravar(ValoresOtimizados)` returns the same values) for most families:
  - Registry codec: `dword:` decimal uint, `sz:`, `bin:` lowercase. `RegistroWindows` uses `Registry64` and `DoNotExpandEnvironmentNames`.
  - Services: `ServicosWindows` maps Start + DelayedAutostart exactly onto the strings that `AjusteServico` uses.
  - Processor: decimal `"100"` in, hex parsed back to decimal.
  - BCD: `Off` reads back as `Off`.
  - NIC: `RegistryValue[0]` returns `"0"`/`"1"`.
  - DNS: reads only the static `NameServer` from the Tcpip registry key, so automatic/DHCP DNS reads as `""` and the revert to automatic is correct.
  - NVIDIA: decimal uint strings. The power plan normalises the app's copy to `8c5e…` (ruling [6]).
- NVAPI layout checked: `NVDRS_SETTING_V1` is 12320 bytes, version `0x13020`, `settingId` at offset 4100 and `u32CurrentValue` at 8220. The QueryInterface IDs match the public SDK. Restore treats `SETTING_NOT_FOUND` as success.
- Restore-point gate is enforced twice: in the VM, which offers to create a point and aborts the whole batch if none is created, and again in the Motor (`ErroPontoNecessario`). The `SystemRestorePointCreationFrequency` restore is in a `finally`. Success is judged by the point count, not by the WMI return value (Review Focus 3).
- `ComandoWindows` accepts only absolute System32 paths and has a timeout. `RedeWindows` validates the GUID, keyword, value and IPs before building the PowerShell command (no injection).
- Só-ler mode is honoured in the VM (commands disabled, `Ligado` does nothing) and in the View.

## Issues

### Critical (Must Fix)

None.

### Important (Should Fix)

**I1. Startup entries (Inicialização) raise a false "valor foi alterado" conflict on every revert.**
- File: `src/OtimizadorJogos.Core/Ajustes/Inicializacao.cs:40-41`, together with `MotorDeAjustes.cs:103-109`.
- `ValoresOtimizados` is computed from `relogio.Agora.ToFileTime()` on every access. `Ligar` reads it twice: once for `backup.Aplicado` (line 105) and again for `Gravar` (line 109), with an `armazem.Salvar()` between the two calls. With the real `RelogioSistema` (`DateTimeOffset.Now`), the timestamp written to `StartupApproved` differs from the one stored in `Aplicado`.
- On every later `Desligar` or "Reverter tudo", `LerValores()` ≠ `backup.Aplicado`, so the user gets the conflict prompt for every startup entry. If the user answers "Não", the entry is never re-enabled.
- The tests miss it because `RelogioFake.Agora` is fixed.
- Fix: compute the optimised value once per instance (a `Lazy`/field). Or make the Motor read `ValoresOtimizados` once into a local and use it for both the backup and `Gravar`; doing both is better. Add a Motor test with a clock that advances on every read.

**I2. "Processador sempre no máximo" writes to `SCHEME_CURRENT` and never records which plan it changed, so it interacts badly with the power-plan tweak.**
- File: `src/OtimizadorJogos.Core/Ajustes/AjustesEnergia.cs:121-135`.
- Scenario A, processor tweak applied on Equilibrado, then the plan tweak later: Reverter tudo goes in insertion order. The processor revert reads Alto Desempenho (100/100), which equals `Aplicado`, so there is no conflict and Equilibrado's original values are written into Alto Desempenho. The plan revert then goes back to Equilibrado, which is still at 100/100. Equilibrado stays modified while the app reports everything reverted.
- Scenario B, both in the same batch (Seguros are applied first): the processor tweak backs up the values of Alto Desempenho (or of the app's copy). Reverting the plan first then causes a false conflict on the processor tweak. If confirmed, Windows defaults (5/0) are written into Equilibrado.
- The spec says this tweak "escreve no plano ativo e guarda os valores anteriores desse plano", so the plan's identity is part of the backup.
- Fix: add a `"plano"` key holding the active scheme GUID to `LerValores`/`Aplicado`, and use that GUID explicitly in `/setacvalueindex` and `/qh` when reverting. If that plan no longer exists (e.g. the app's deleted copy), log it and skip.

**I3. Swapping the network adapter between apply and revert silently loses the backup and leaves the old adapter changed (Review Focus 5 not actually met).**
- File: `src/OtimizadorJogos.Core/Ajustes/AjustesRede.cs:9-28`, `MotorDeAjustes.cs:114-143`.
- The NIC/DNS tweaks are always built for the *currently active* adapter (`hw.Adaptador`), under fixed ids (`dns-cloudflare`, …). The backup's keys include the GUID of the adapter that was active at apply time.
- Example: Ethernet on at apply time, Wi-Fi active at revert time (cable unplugged, a dock, the friend's notebook).
  - `LerValores` returns `{wifiGuid|dns: ""}` while `Aplicado` holds `{ethGuid|dns: …}`, so the user gets a false conflict prompt.
  - If they confirm, `Gravar(Original)` finds no key for the Wi-Fi GUID and does nothing. It is reported as success and **the backup is deleted**.
  - Ethernet keeps the static 1.1.1.1 DNS (or EEE off) for good, and the app can no longer undo it.
- `AdaptadorAusenteException` (the orphan path) is effectively unreachable, because the GUID comes from an adapter that exists right now.
- Fix: when a backup exists, build the tweak for the GUID taken from the backup keys. Mark it orphaned only if that adapter is really gone. Alternatively, have the Motor treat "backup keys ≠ tweak keys" as an orphan, never as success. Add a test with a different active adapter.

**I4. "Proteção do Sistema desligada" is probably never detected, so on a PC with protection off no point can be created and Agressivos stay blocked.**
- File: `src/OtimizadorJogos.Sistema/PontoRestauracaoWindows.cs:18-27`.
- `SystemRestoreConfig` is a singleton (`MyKey = "SR"`) backed by the registry. On this PC it returns an instance with `RPSessionInterval = 1`. As far as I know, the instance also exists when protection is off, so `ProtecaoLigada()` returns `true` regardless. I could not confirm the "off" case read-only here; this is high but not certain confidence.
- The result: `LigarProtecao()` is never called and `CreateRestorePoint` fails. The user sees "não foi possível criar o ponto" with no offer to turn protection on.
- Clean Windows 11 installs often ship with protection off, so the friend's PC is a likely hit. This fails safe (nothing is applied), but it is a spec goal ("inclusive quando a Proteção do Sistema está desligada").
- Fix: use `RPSessionInterval == 1` (`HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore`) as the signal. As a fallback, in `ServicoPontoRestauracao.Criar(true)`, when `Criar` returns false, call `LigarProtecao()` and retry once. Also check the `ReturnValue` of `Enable`.

**I5. A single tweak failing to read makes the whole app unusable, including "Reverter tudo".**
- Files: `MotorDeAjustes.cs:18-21` (`Ler` has no try/catch), `PrincipalViewModel.cs:125-140`, `App.xaml.cs:300-320`, `AjustesRede.cs:13-15`.
- Any exception in a single `LerValores` aborts startup with "Falha ao iniciar". Examples: unexpected `powercfg`/`bcdedit` output, a WMI error in `RedeWindows`, `NotSupportedException` from the codec for an unexpected value type, or `AdaptadorAusenteException`. The same applies to the WMI calls inside `AjustesRede.Criar`, and to a `RedeWindows.Normalizar` `ArgumentException` when the detected adapter GUID is empty.
- If it happens after an apply (`Recarregar`), there is no `DispatcherUnhandledException`, so the app crashes.
- That is exactly the moment the user needs "Reverter tudo", which is per-item tolerant inside the Motor but unreachable if the window never opens.
- This merges the deferred minors from T3 ("Ler() não captura AdaptadorAusente") and T14 (startup failure not logged, no `DispatcherUnhandledException`).
- Fix:
  - In `Ler`, catch per tweak, log it, and show the item as unknown/disabled (or skip it).
  - Wrap `AjustesRede.Criar`'s probing.
  - Add `DispatcherUnhandledException` → log + MessageBox, and write the startup exception to `log.txt`.

**I6. Clearing temp files has no guard against a dangerous `TEMP`, and the deletion is irreversible.**
- File: `src/OtimizadorJogos.Core/Ajustes/LimpadorTemporarios.cs:6-15`, `App.xaml.cs:305`.
- `Path.GetTempPath()` follows `TMP`/`TEMP`. If either points at a drive root, the user profile or a data folder (some "RAM disk"/tuning guides do this), the cleaner recursively deletes every deletable file in it.
- Unlikely, but it is the only irreversible action in the app, and it runs on someone else's PC (deferred T9 minor, promoted).
- Fix: refuse a drive root, the user profile, `%WINDIR%` itself, or any path whose last segment isn't `Temp`/`Tmp`. Also, by default, skip files modified in the last 24 h.

**I7. The NVIDIA "cache de shader ampliado" may actually *shrink* the cache.**
- File: `src/OtimizadorJogos.Core/Ajustes/AjustesNvidia.cs:15,24-26`.
- `docs/valores-conferidos.md` records the header default of `PS_SHADERDISKCACHE_MAX_SIZE` as `0x4000` (16384). If the unit is MB (the ruling's assumption behind 10240 = 10 GB), the driver default is already 16 GB, so writing 10240 reduces it. That is the "tweak que piora" anti-goal.
- If the unit isn't MB, 10240 is wrong anyway.
- It is reversible, but it should not ship as a "Seguro" win without the check.
- Fix: before the owner enables it, run the roteiro check: set 10 GB in the NVIDIA Control Panel and read the raw value. Then either use the verified value, or treat the tweak as "already applied" when the current value is ≥ the target and never write a smaller one. Dropping the tweak is also an option.

### Minor (Nice to Have)

**M1. The `modo-jogo` toggle cannot be turned off** (`CatalogoRegistro.cs:12-16`).
- When the value is absent, the custom `aplicado` treats it as on.
- With no backup, `Desligar` writes `Padrao = null`, which deletes the value, so the toggle bounces back to on.
- Per the spec ("desligar significa quero desligado"), `Padrao` should be `dword:0`.

**M2. `hypervisor-desligado` uses `Padrao = null`** (`AjustesBcd.cs:12`).
- On a PC where another tool already set `Off`, the toggle starts on.
- Turning it off runs `/deletevalue`, which leaves the hypervisor off, while the toggle now reads off. The switch then shows a state different from the real one.
- Use `Auto`.

**M3. Turning `relogio-padrao` off when there is no backup fails.**
- Its default state is on, because the value is absent.
- With no backup, turning it off runs `bcdedit /deletevalue useplatformclock` on a value that doesn't exist. That exits with a non-zero code and is reported as a failure.
- Either make it `Gravar`-tolerant or hide the "off" direction.

**M4. The Valorant warning text says "religue este ajuste e reinicie"** (`CatalogoRegistro.cs:58`, `AjustesBcd.cs:14`).
- On switches named "Desligar …", "religue este ajuste" reads as "turn this switch on", which is the opposite of the fix.
- The roteiro (line 52) correctly says "desligue o item".
- Suggested text: "desligue este ajuste (volta a proteção) e reinicie".

**M5. `ArmazemEstado.Salvar` doesn't flush to disk** (`ArmazemEstado.cs:63-68`).
- It doesn't use `FileOptions.WriteThrough`/`Flush(true)`, so after a power loss the renamed file can be empty. It then becomes `.corrompido`, and every backup is lost.
- Keep the previous file as `estado.json.bak` (`File.Replace`) and fall back to it in `Carregar`.
- `Carregar` also doesn't catch `IOException`/`UnauthorizedAccessException`.

**M6. Point creation is judged by `Contar() > antes`.**
- This can give a false negative when Windows purges the oldest point to make room during creation.
- Comparing the max `SequenceNumber` is more robust.

**M7. Long operations block the UI thread.**
- Point creation, `powercfg`/`bcdedit`/PowerShell calls and WMI all run on the UI thread, so the window shows "Não respondendo" for tens of seconds.
- A busy indicator, or running `Aplicar` on a worker thread with dialogs marshalled back, would help.

**M8. NIC writes have two weak spots.**
- `Set-NetAdapterAdvancedProperty -RegistryKeyword` accepts wildcards, so `'*EEE'` matches every keyword ending in `EEE`. The final state is still correct because of write order, but it is fragile.
- If `Where-Object` matches no adapter, the pipeline exits 0 and the write is reported as success. Add `-ErrorAction Stop` and check that the adapter was found.

**M9. A failed NVIDIA read is indistinguishable from "not set".**
- `NvidiaWindows.LerGlobal` swallows every error as `null` (deferred T12).
- A transient failure then produces a false conflict on revert, or stores `Original = null`.
- Return null only for `SETTING_NOT_FOUND` and throw otherwise. Once I5 is fixed, throwing is safe.

**M10. Power plan copy leftovers** (deferred T6).
- A failure in `changename`/`setactive` leaves an unnamed copy behind.
- Re-applying duplicates again instead of reusing `PlanoDoApp()`. Low impact on the owner's PC, where `8c5e` normally exists.

**M11. HAGS: `HwSchMode` absent reads as "off".** Recent Windows 11 and NVIDIA drivers may have HAGS on by default, in which case the switch shows a different state from the real one. Note it in the roteiro.

**M12. `efeitos-visuais`: writing `VisualFXSetting=2` alone may not change effects** (they come from `UserPreferencesMask`). Confirm in the roteiro that it has a visible effect after logoff; otherwise it is placebo.

**M13. Startup list coverage.** The list leaves out `WOW6432Node\...\Run` (32-bit HKLM entries) and the common Startup folder (`HKLM\...\StartupApproved\StartupFolder`). The spec only names "Run do usuário e da máquina, pasta Inicializar", so this is completeness only.

**M14. A tweak that stops applying is silently skipped by "Reverter tudo"** (deferred T3).
- If a tweak is temporarily `SeAplica = false` (an SSD-detection or NVAPI-load failure), "Reverter tudo" lists it under "Ignorados".
- The backup is kept, which is correct, but the message doesn't say why.

## Triage of the ledger's deferred minors (before the owner tests on his PC)

| Deferred minor | Decision |
|---|---|
| T3 `Ler()` doesn't catch AdaptadorAusente; T14 startup failure not logged / no `DispatcherUnhandledException` | **Fix now** (I5) |
| T9 `Limpar` without a root guard | **Fix now** (I6) |
| T8 unit of the 10 GB cache | **Fix or gate now** (I7) |
| T12 `LerGlobal` doesn't distinguish not-found from failure | Fix together with I5 (M9); can wait if I5 is done |
| T13 test gaps (ReverterTudo, LimparTemp…) | Add at least the tests for I1/I2/I3; the rest can wait |
| T6 `comHex[^2]` without a guard | Already guarded (`Count < 2` throws). Close it |
| T6 plan copy leftovers / re-duplication | Can wait (M10) |
| T12 point `Contar` without elevation | Covered by I5's global handler; the app always runs elevated |
| T3 ReverterTudo ignores `SeAplica=false` | Can wait (M14) |
| T2 Backups null / Salvar without creating the folder | Already resolved (`??= new()`, `Carregar` creates the folder) |
| T4/5 `finally` can mask an exception; catalog without an exact-keys test | Can wait |
| T7 NIC word list captured in `Criar` | OK (the catalog is rebuilt on every run) |
| T8 `uint.Parse` without TryParse | Can wait (values come from the app's own backup) |
| T9 malformed `bin:` in Inicializacao | Can wait (the codec always produces valid hex) |
| T10 empty monitor list | Can wait |
| T12 integration tests specific to the dev PC; restrictive NIC regex; NvidiaWindows doc comment | Can wait |
| T14 WMI GetOwner after Show(); tab style | Can wait |

## Recommendations

- Add a Motor-level round-trip test for every real tweak family: `Ligar` → `LerValores` must equal `backup.Aplicado`, then `Desligar` must not call `confirmarConflito`. Use a clock that advances on each read. This would have caught I1 and guards against regressions of this kind.
- Make the backup self-describing for tweaks whose target is context-dependent: the processor tweak should record the plan GUID (I2) and the NIC/DNS tweaks the adapter GUID (I3). The revert then acts on what was changed, not on what is current.
- Add to the roteiro:
  - the raw value of the NVIDIA cache;
  - the HAGS default;
  - whether `VisualFXSetting` has any effect;
  - "Reverter tudo" with the plan and processor tweaks applied in separate sessions.

## Declined to judge

- Whether `GetBaseProfile` (rather than the current global profile) is the right target for the NVIDIA tweaks: a ruling from the T12 fix round that I can only check on hardware.
- Whether `PRERENDERLIMIT=1` exactly matches the panel's "Low Latency: On": already flagged as unverified in `valores-conferidos.md`.
- The default `5/0` processor values written when a backup is missing: the spec allows "padrão do Windows" when no backup exists, and the exact OEM defaults vary.
- The visual style of the XAML (tab colours, etc.): left to the builder by the spec.
- The real effect (FPS gain) of each tweak: outside a code review. Only M12 is flagged, as a possible placebo.

## Assessment

**Ready to merge? With fixes.**

**Reasoning:** The architecture, the backup/atomic-write path, the restore-point gate and most value encodings are sound, and the tests pass. Fix I1–I7 before the owner runs the roteiro on his PC, and certainly before the `.exe` goes to the friend:
- three cross-component revert bugs: the startup-entry timestamp, the processor tweak's target plan, the adapter swap;
- the protection detection;
- the startup fragility that can make "Reverter tudo" unreachable;
- the temp-folder guard;
- the shader-cache value.
