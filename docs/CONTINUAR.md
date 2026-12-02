# Onde paramos (2026-12-02)

Este arquivo existe para que outra sessão continue o trabalho do ponto em que ele parou.

## O que é o projeto

**Otimizador de Jogos** é um app para Windows 11 (C# .NET 10, WPF, um único `.exe` que pede administrador) feito para tirar o máximo de FPS e o mínimo de input lag.

- **Para quem:** o dono e um amigo. O jogo principal é o Valorant.
- **PC de jogo:** Ryzen 7 5700X, RTX 3060 e 32 GB.
- **PC de desenvolvimento:** outro PC, com i5-10500T e vídeo Intel UHD 630, sem NVIDIA.
- **Como funciona:** cada ajuste tem um interruptor e um nível, **Seguro** ou **Agressivo**.
  - O app cria ponto de restauração. Antes de ligar um Agressivo, exige um ponto criado no mesmo dia.
  - O app guarda o valor original de cada ajuste em `%ProgramData%\OtimizadorJogos\estado.json` para conseguir desfazê-lo.
  - Tem o botão "Reverter tudo", a aba Verificações (monitor, EXPO, chipset) e o modo `--so-ler`, que não muda nada.
  - Não precisa ficar aberto, porque todos os ajustes são persistentes.

Documentos de referência:

- Design (fonte da verdade): `docs/superpowers/specs/2026-12-02-otimizador-jogos-design.md`
- Plano de implementação (14 tarefas): `docs/superpowers/plans/2026-12-02-otimizador-jogos.md`
- Valores conferidos (registro, powercfg, NVIDIA): `docs/valores-conferidos.md`
- Roteiro de teste para o PC de jogo: `docs/roteiro-teste-pc-jogo.md`
- Revisão final e correções: `docs/revisoes/`

## Estrutura do código

```
OtimizadorJogos.slnx
src/OtimizadorJogos.Core/      domínio, sem chamadas ao Windows (só via interfaces em Core/Sistema/Interfaces.cs)
  Ajustes/                     catálogo: registro, energia, serviços, BCD, rede, NVIDIA, inicialização
  MotorDeAjustes.cs            aplicar / desfazer / reverter tudo / conflitos / órfãos
  ArmazemEstado.cs             estado.json (gravação atômica)
  ServicoPontoRestauracao.cs   ponto de restauração com contorno do limite de 24 h
  Verificacoes.cs              verificações e dicas
  ViewModels/                  PrincipalViewModel (sem WPF)
src/OtimizadorJogos.Sistema/   implementações reais (registro, processos, serviços, WMI, NVAPI P/Invoke)
src/OtimizadorJogos.App/       janela WPF, montagem, manifesto requireAdministrator
tests/OtimizadorJogos.Tests/   xUnit com fakes (143 testes de unidade e testes de integração só de leitura)
```

Comandos:

- Testes: `dotnet test tests/OtimizadorJogos.Tests --filter "Categoria!=Integracao"` (143/143 passando no último commit)
- Publicar: `dotnet publish src/OtimizadorJogos.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`
  - O `.exe` fica em `src/OtimizadorJogos.App/bin/Release/net10.0-windows/win-x64/publish/OtimizadorJogos.exe`, com cerca de 133 MB. Ele não vai para o git.

## O que já foi feito

1. **Brainstorming.** Decidimos o escopo, a pesquisa de ajustes (o que funciona e o que é mito), C# e WPF, e o teste real no PC de jogo.
2. **Design e plano** escritos e aprovados pelo dono.
3. **Implementação das 14 tarefas por subagentes.** Um implementador Sonnet por grupo de tarefas, um revisor por grupo e correções quando necessário. Todas foram aprovadas.
   - Erros pegos nas revisões:
     - o texto do aviso do Valorant tinha sido inventado;
     - a estrutura `NVDRS_SETTING` tinha o tamanho errado (8320 em vez de 12320) e usava o perfil errado (agora usa `GetBaseProfile`);
     - no modo só ler ainda dava para criar ponto de restauração.
4. **Revisão final do projeto inteiro (Opus).** Encontrou 7 problemas importantes, I1 a I7, listados em `docs/revisoes/2026-12-02-revisao-final.md`.
5. **Correção de I1 a I7** em 6 commits (`eb9508f` a `5f6d4cb`). Detalhes em `docs/revisoes/2026-12-02-correcoes-revisao-final.md`.

## Onde parou exatamente

- A **conferência das correções da revisão final (I1 a I7) foi interrompida** a pedido do dono, antes de terminar. As correções estão commitadas e os testes passam, mas **ninguém revisou esse último lote ainda**.
- O app **nunca foi aberto**, porque o pedido de administrador (UAC) impede o agente de abrir. Só foi validado por build, testes e publish.

## Próximos passos

1. **Revisar o lote de correções**, commits `0505cb3..5f6d4cb`.
   - Conferir que cada problema de I1 a I7 está resolvido, que não surgiu nada quebrado e que o novo mecanismo `IAjusteContextual`/`AlvoAusenteException` não afeta o desfazer dos ajustes comuns.
   - Comando para ver o diff: `git diff 0505cb3..5f6d4cb`
2. **O dono abre o app neste PC só com `--so-ler`.**
   - Conferir que a janela abre, que o hardware aparece como Intel/UHD 630/Realtek, que não há nada de NVIDIA e que as Verificações estão preenchidas.
   - Conferir que o texto das abas está legível.
3. **No PC de jogo, seguir `docs/roteiro-teste-pc-jogo.md`.** Primeiro o modo só ler, depois o ponto de restauração, os Seguros um a um e os Agressivos.
   - Deixar o HVCI e o hypervisor por último, abrindo o Valorant depois de cada um.
   - Conferir no Painel NVIDIA que o cache de shader aparece como "Ilimitado".
   - Rodar `bcdedit /enum {current}` antes e depois do ajuste do hypervisor, porque as fixtures de BCD foram escritas à mão.
4. Corrigir o que o teste real revelar. O log fica em `%ProgramData%\OtimizadorJogos\log.txt`.
5. Opcional, se incomodar: tratar os problemas menores adiados (lista abaixo).

## Decisões tomadas durante a implementação

Cada decisão vem com o custo, caso esteja errada.

- Inicialização: `Inicializacao.Listar` e `Catalogo.Criar` recebem os nomes de arquivo da pasta Inicializar, o que mantém o Core testável. *Se estiver errado:* custa só um ajuste de assinatura.
- As tarefas foram agrupadas por despacho para economizar tokens. *Se estiver errado:* revisões maiores por despacho.
- Algumas tarefas não tiveram execução RED separada no TDD. *Se estiver errado:* algum teste pode passar sem testar nada; os revisores conferiram o conteúdo.
- O relógio real (`RelogioSistema`) devolve `DateTimeOffset.Now`, e a descrição do ponto de restauração usa a hora local.
- Plano de energia:
  - A cópia "Otimizador de Jogos" é lida como se fosse o Alto Desempenho, para evitar um aviso de conflito falso.
  - Ao desfazer, a cópia é apagada pelo nome.
  - *Se estiver errado:* apagaria um plano do usuário que tenha exatamente esse nome.
- BCD: as fixtures foram escritas à mão porque o PC de desenvolvimento não está elevado. O roteiro manda conferir.
- Cache de shader da NVIDIA: passou de 10240 para **0xFFFFFFFF (Ilimitado)**, porque a unidade não está documentada e "Ilimitado" sempre amplia. *Custo:* mais espaço em disco.
- Proteção do Sistema: quando não dá para confirmar o estado, o app trata como desligada e pede para ligar (ligar não tem efeito se já estiver ligada). *Custo:* uma confirmação a mais.
- O record `Monitor` colide com `System.Threading.Monitor` e é resolvido com alias.
- Tudo de WMI/CIM passa por `System.Management`, sem `Microsoft.Management.Infrastructure`.
- No modo só ler, "Criar ponto" fica desabilitado.
- O UAC impede o agente de abrir o app, então a verificação visual fica com o dono.

## Problemas menores adiados

A revisão final indicou o que não precisa ser corrigido agora. Lista completa em `docs/revisoes/2026-12-02-revisao-final.md`. Os principais:

- Plano de energia:
  - se `/changename` ou `/setactive` falhar depois de duplicar, a cópia fica sobrando;
  - reaplicar duplica de novo em vez de reaproveitar a cópia existente.
- Um valor `bin:` malformado em Inicialização lança `FormatException`.
- Uma lista de monitores vazia não gera a linha "Desconhecido".
- Os testes de integração dependem do PC de desenvolvimento (Realtek, sem NVIDIA).
- A expressão regular dos valores da placa de rede é restritiva.
- O comentário da classe `NvidiaWindows` ainda diz "perfil global" em vez de "perfil base".
- Lacunas de teste no ViewModel: proteção desligada, ReverterTudo, LimparTemp e mensagens de resultado.
- A consulta WMI `GetOwner` roda depois de `Show()`, o que pode atrasar a primeira pintura da janela.
- Resíduo do I2: se o plano ativo mudou e o valor original já era 100/100, desfazer restaura o original em vez do padrão do Windows.

## Como continuar numa nova sessão

Abra o Claude Code em `C:\Dev\otimizador jogos` e diga, por exemplo:

> "Leia docs/CONTINUAR.md e faça o próximo passo 1 (revisar o lote de correções 0505cb3..5f6d4cb)."
