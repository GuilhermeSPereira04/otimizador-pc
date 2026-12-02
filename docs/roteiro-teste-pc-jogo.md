# Roteiro de teste no PC de jogo

Siga na ordem. Anote o que viu em cada passo. Se algo der errado, pare e veja o passo 10.

## 1. Preparar
1. Copie `OtimizadorJogos.exe` para uma pasta do PC de jogo (por exemplo `C:\Teste`).
2. Feche o Valorant e o Vanguard.

## 2. Abrir só para olhar (modo só leitura)
Nesse modo o app não muda nada.
1. Abra o menu Iniciar, digite `cmd`, clique com o botão direito em "Prompt de Comando" e escolha "Executar como administrador".
2. Digite `cd C:\Teste` e Enter. Depois `OtimizadorJogos.exe --so-ler` e Enter.
   - Alternativa: clique com o botão direito no `.exe` > Mostrar mais opções > Criar atalho. No atalho, clique com o botão direito > Propriedades e, no campo "Destino", acrescente ` --so-ler` depois do caminho (com um espaço antes).
3. Aceite o aviso do Windows (UAC). A janela deve mostrar o selo "Modo só leitura" no rodapé e os interruptores bloqueados.
4. Confira no cabeçalho: processador, placa de vídeo e disco batem com o seu PC?
5. Veja a aba "Verificações". Anote o que aparece em atenção (!) ou desconhecido (?).
6. Compare o estado mostrado com o Windows:
   - Configurações do Windows > Jogos > Modo de Jogo e Captura (Game DVR).
   - Configurações > Sistema > Energia: plano de energia atual.
   - No terminal: `powercfg /list` (o plano ativo tem um `*`).
   - Painel de Controle NVIDIA > Gerenciar configurações 3D > Global: anote Gerenciamento de energia, Modo de baixa latência e Tamanho do cache de shader.
   - Terminal como administrador: `bcdedit /enum {current}`. Anote se aparece `hypervisorlaunchtype` e qual valor.
7. Feche o app.

## 3. Ponto de restauração
1. Abra o app normalmente (sem `--so-ler`).
2. Clique em [Criar agora]. Se pedir para ligar a Proteção do Sistema, aceite.
3. Aperte Win+R, digite `rstrui.exe` e Enter. Em "Escolher um ponto de restauração diferente", confira que existe um ponto "Otimizador de Jogos". Feche sem restaurar.

## 4. Ajustes Seguros, um por vez
Para cada item da aba "Seguros":
1. Ligue o interruptor e clique em [Aplicar].
2. Confira no Windows que mudou (use o mesmo lugar do passo 2.6 que se aplica).
3. Desligue o interruptor e clique em [Aplicar].
4. Confira que voltou ao que era antes.
5. Anote qualquer item que não mudou ou deu erro.

## 5. Reverter tudo
1. Ligue três ajustes Seguros e clique em [Aplicar].
2. Clique em [Reverter tudo] e confirme.
3. Confira que os três voltaram ao estado original e que o rodapé mostra 0 mudanças pendentes.

## 6. Inicialização e limpeza
1. Na aba "Inicialização", o interruptor ligado significa "Inicia com o Windows". Desligue um programa que você não precisa, aplique e confira no Gerenciador de Tarefas > Inicializar.
2. Religue-o, aplique e confira que voltou.
3. Clique em [Limpar temporários]. Deve aparecer quantos MB foram liberados.

## 7. Ajustes Agressivos (um por vez)
1. Na aba "Agressivos", ligue só um item, clique em [Aplicar] e leia o aviso.
2. Se o app pedir reinício, reinicie o PC e abra o app de novo.
3. Abra o Valorant e jogue uma partida curta (ou o treino). Veja se abre, se não dá erro do Vanguard e se o desempenho está normal.
4. Se estiver tudo bem, siga para o próximo. Se não, desligue o item, aplique e reinicie.
5. Deixe por último o HVCI (Integridade de memória) e o hypervisor. Depois de cada um, reinicie e abra o Valorant.
6. Hypervisor: antes de aplicar, rode no terminal como administrador `bcdedit /enum {current}` e anote. Depois de aplicar e reiniciar, rode de novo e compare a linha `hypervisorlaunchtype` (deve ter mudado). Ao desligar o ajuste e reiniciar, deve voltar ao valor anterior.

## 8. Ajustes NVIDIA
1. Antes de aplicar, abra o Painel de Controle NVIDIA > Gerenciar configurações 3D > Global e anote os valores.
2. Ligue os ajustes NVIDIA, clique em [Aplicar] e feche e reabra o Painel de Controle NVIDIA.
3. Confira que ficou assim:
   - Gerenciamento de energia = "Preferir desempenho máximo" (Prefer maximum performance).
   - Modo de baixa latência = "Ativado" (On).
   - Tamanho do cache de shader = "10 GB".
   - Se o tamanho do cache aparecer diferente de 10 GB, anote o valor exato e avise: a unidade ainda não foi confirmada.
4. Desligue os ajustes, aplique e confira que os valores voltaram aos anotados no item 1.

## 9. Ao final
1. Deixe o PC no estado que preferir (ligado ou revertido com [Reverter tudo]).
2. Feche o app e abra de novo com `--so-ler` para conferir que o estado mostrado bate com o que você fez.

## 10. Problemas
Envie o arquivo `%ProgramData%\OtimizadorJogos\log.txt` (cole esse caminho na barra do Explorador de Arquivos), junto com:
- o passo em que parou;
- o que apareceu na tela (print, se possível);
- o resultado de `bcdedit /enum {current}` se o problema for no hypervisor.

Para desfazer tudo na pior hipótese: [Reverter tudo] no app, ou restaurar o ponto de restauração criado no passo 3.
