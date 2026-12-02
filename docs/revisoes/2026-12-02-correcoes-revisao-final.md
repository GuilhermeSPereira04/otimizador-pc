# Fix wave — achados Importantes I1–I7 (revisão final)

Comando de teste (sempre): `dotnet test tests/OtimizadorJogos.Tests --filter "Categoria!=Integracao"`
Resultado final: `Aprovado! - Com falha: 0, Aprovado: 143, Total: 143` (antes: 119).
RED: com `src/` guardado (git stash), os 8 testes novos de `CorrecoesRevisaoTests` falharam (Inic_RelogioQueAvanca, 3x ProcMax, 3x Rede, Ler_UmAjusteFalha). GREEN depois do código.

## Commits
- eb9508f fix: reverter com alvo registrado (inicialização, plano, adaptador) e Ler tolerante (I1, I2, I3, parte do I5)
- 79fc014 fix: detectar Proteção do Sistema por RPSessionInterval e repetir criação do ponto (I4)
- 798ab60 fix: log de falha na inicialização e tratamento de exceção não tratada na UI (I5)
- 785bbe4 fix: limpador de temporários só atua em pastas Temp/TMP seguras (I6)
- dfc1946 fix: cache de shader NVIDIA ilimitado (0xFFFFFFFF) em vez de 10240 (I7)
- 5f6d4cb fix: NvidiaWindows.LerGlobal propaga falha de leitura (M9, só possível agora com I5)

## I1 Inicialização
- `AjusteInicializacao.ValoresOtimizados` calculado uma vez por instância (campo). `MotorDeAjustes.Ligar` lê `ValoresOtimizados` uma única vez e usa o mesmo dicionário no backup e no `Gravar`. Se já há backup e o "aplicado" difere (ajuste não contextual), o `Aplicado` é atualizado, mantendo `Original`.
- Teste: `Inic_RelogioQueAvanca_ReverterNaoPedeConfirmacao` (relógio que avança 1 s a cada leitura; novo motor e nova instância na reversão; confirmarConflito nunca chamado; valor volta a ausente, que era o Original).

## I2 processador-maximo
- Novo `IAjusteContextual.LerValoresPara(referencia)` em `IAjuste.cs`; o motor usa na reversão (lê o alvo registrado no backup, não o ativo).
- `AjusteProcessadorMaximo`: chave `"plano"` (GUID ativo na aplicação) em Original/Aplicado/ValoresOtimizados. Lê com `/qh <guid>`, grava com `/setacvalueindex <guid>`; só faz `/setactive SCHEME_CURRENT` se o plano gravado for o ativo (não troca de plano ao reverter num plano inativo). `EstaAplicado` ignora o plano (só 100/100). Plano inexistente: nova `AlvoAusenteException` (base de `AdaptadorAusenteException`) e o motor marca o backup como órfão. Com backup existente, reaplicar escreve no plano registrado.
- Testes (powercfg com estado, `PowercfgComEstado`): plano+processador no mesmo lote (cópia do app é apagada, processador vira órfão, Equilibrado fica 5/0, sem conflito); Alto existente (reverte no Alto mesmo inativo, Equilibrado intocado); processador no Equilibrado e plano depois (Equilibrado volta a 5/0, sem conflito).
- Testes antigos de ProcMax ajustados para `/qh <guid>` e `/getactivescheme`.

## I3 adaptador
- `AjusteNic`/`AjusteDns` implementam `IAjusteContextual`: leem e gravam no GUID que está nas chaves do backup (`guid|palavra`). `Gravar` valida que todos os adaptadores existem antes de escrever; se não, `AdaptadorAusenteException` (órfão, backup mantido). Nenhum backup é apagado sem gravação.
- Motor: reversão de ajuste contextual com backup não é mais descartada por `SeAplica` falso (ex.: Wi-Fi ativo sem a palavra EEE).
- Testes: adaptador ativo mudou (reverte no Ethernet, Wi-Fi intocado, backup removido); ativo sem a palavra; adaptador do backup sumiu (nenhuma gravação, ambos órfãos, backup preservado).

## I4 Proteção do Sistema
- `PontoRestauracaoWindows.ProtecaoLigada`: `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore\RPSessionInterval == 1` (Registry64); ausente, diferente de 1 ou erro = desligada. Nesta máquina o valor lido é 1 (protegido). `LigarProtecao` verifica o `ReturnValue` do `Enable`.
- `ServicoPontoRestauracao.Criar(true)`: se `Criar` falha e a proteção não tinha sido ligada agora, liga (idempotente) e tenta uma vez; falha ao ligar vira `NaoCriado`.
- Testes: retry ligando a proteção; sem permissão não liga nem repete; falha ao ligar.

## I5 robustez
- `MotorDeAjustes.Ler`: try/catch por ajuste, registra no log e omite (teste `Ler_UmAjusteFalha...`).
- `AjustesRede.Criar`: sondagem da placa envolvida em try/catch (sem propriedades, só o DNS fica).
- `App.xaml.cs`: `LogArquivo` criado antes; `DispatcherUnhandledException` registra `ex.ToString()` e mostra MessageBox pt-BR (Handled=true); falha na inicialização também vai para log.txt.
- M9: `NvidiaWindows.LerGlobal` agora relança em falha (só "não definido" é null). Sem teste: depende de hardware NVIDIA.

## I6 limpador
- `LimpadorTemporarios.EhPastaSegura`: recusa vazio/relativo, raiz de unidade, perfil do usuário e pasta do Windows; aceita só nome `Temp`/`TMP` (sem diferenciar maiúsculas) ou exatamente `%WINDIR%\Temp`. `Limpar` ignora pastas não seguras.
- Testes: aceita Temp/TMP/tmp/temp e Windows\Temp; recusa raiz (com e sem barra), perfil, Windows, relativos, outro nome; `Limpar` em pasta "MeusDados" não apaga nada. Testes existentes agora usam uma pasta chamada "Temp". Nenhum teste aponta para pastas reais.
- Não implementado: pular arquivos modificados nas últimas 24 h (sugestão opcional da revisão; não estava nos rulings).

## I7 cache de shader
- `CacheShaderIlimitado = 0xFFFFFFFF` ("4294967295"); nome e descrição atualizados ("sem limite de tamanho", painel "Ilimitado"). `docs/valores-conferidos.md` e `docs/roteiro-teste-pc-jogo.md` (seção 8: painel deve mostrar "Ilimitado"/"Unlimited") atualizados. Teste de IDs/valores ajustado.

## Publicação
`dotnet publish src/OtimizadorJogos.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true` ok; exe copiado para `C:\Dev\otimizador jogos\publish\OtimizadorJogos.exe` (139.788.930 bytes). Não executado (exigiria admin e tocaria o sistema).

## Preocupações
- Só leitura do estado real (RPSessionInterval). Nada gravado no sistema.
- Caso residual do I2: se o plano ativo na reversão difere do da aplicação e o Original já era 100/100, o "Original==Otimizado → padrão Windows" não casa (o plano faz parte da chave); resultado: restaura o valor original. Muito raro.
- Mudança de escopo pequena mas necessária: `AlvoAusenteException` (base) e `IAjusteContextual` em Core.
- Roteiro não ganhou os itens extras sugeridos pela revisão (HAGS, VisualFXSetting, Reverter tudo em sessões separadas); são minors M11/M12.
- Alguns arquivos têm finais de linha mistos (LF em trechos novos, CRLF no resto); git avisa mas não afeta o build.
