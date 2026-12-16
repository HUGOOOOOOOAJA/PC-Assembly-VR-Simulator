# RAM por pressão bilateral — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Apoiar a RAM no slot, exigir pressão alinhada dos dois polegares, assentar e fechar travas, bloquear retirada e demonstrar o gesto no mundo VR.

**Architecture:** Manter seleção XRI durante apoio e assentamento, movendo um attach temporário em runtime; preservar o assento original. Separar aquisição XR Hands, reconhecimento do gesto e estados do slot. Filtro no módulo permite todas as seleções antes da confirmação e apenas o próprio socket após ela; demonstração é visual, sem física/interações.

**Tech Stack:** Unity 6000.5.1f1, URP 17.5.0, XRI 3.5.1, XR Hands 1.8.1, TextMeshPro existente, C#.

**Spec:** `Docs/superpowers/specs/2026-10-28-ram-pressao-bilateral-design.md` — aprovado em 28/10/2026.

## Global Constraints

- Preservar cenário, mesa, placa original, iluminação, .meta/GUIDs e `PinchPointFollow.cs`.
- Preservar alterações prévias em `Assets/Scenes/SampleScene.unity` e `Assets/XR/Settings/OpenXRPackageSettings.asset`; baseline Git `99fe0f5` não contém essas alterações.
- Quatro RAMs, quatro slots, oito travas; mesma lista de módulos e filtros de pose/velocidade/soltura existentes.
- Não implementar colisão do corpo/mãos inteiras, som, dano, retirada após instalar, persistência ou atualizar pacotes.
- Não alegar medir força real; demonstração nunca conta como contato; dois polegares de mãos distintas são obrigatórios.
- Não criar branch, commit ou push sem pedido específico. Verificadores temporários, sem introduzir suíte permanente onde não existe.
- Modificar arquivos com apply_patch. Validar a cena no Editor com backup; nunca salvar poses de Play.

## Review Focus

- Escala não uniforme/rotação da placa: curso em metros mundiais, eixo `seat.forward`, sem offset multiplicado por escala — testar na tarefa 2.
- Rastreio antigo, reativação e reconexão: histórico limpo e nova aproximação obrigatória — tarefa 1.
- Retirada provisória no mesmo frame do gesto: não travar uma RAM já pega pela mão — tarefa 2.
- Fechamento das travas: próprio socket continua aceitando a RAM, sem ejeção por filtro — tarefa 2.
- Slots adjacentes e demonstração: um par de polegares não instala duas RAMs; ghost não gera pressão e apoio não conta como instalação — tarefas 2/3.

## Arquivos e contratos

| Arquivo | Responsabilidade |
| --- | --- |
| Novo `Assets/Scripts/RamThumbTracking.cs` | Snapshot bilateral válido, posições mundiais, tempo e eventos XR; sem física do slot |
| Novo `Assets/Scripts/RamPressGesture.cs` | Histórico e reconhecimento geométrico/temporal, sem dependência de dispositivo |
| Novo `Assets/Scripts/RamPressSlot.cs` | Apoio/assentamento/instalada por socket e integração com XRI |
| Novo `Assets/Scripts/RamPressCoordinator.cs` | Encaminhar cada snapshot a no máximo um slot, sem pressão compartilhada entre vizinhos |
| Novo `Assets/Scripts/RamInstallationLock.cs` | IXRSelectFilter do módulo, mantém seleção pelo socket proprietário |
| Alterar `RamLatch.cs`, `RamSlotLatches.cs` | API limitada para fechamento guiado |
| Alterar `RamAssemblyHint.cs` | Mensagens por estado, não apenas `hasSelection` |
| Novo `Assets/Scripts/RamPressDemonstration.cs` | Ciclo visual de polegares/RAM/travas, sem interações |
| Novo `Assets/Editor/RamPressSceneBuilder.cs` | Configuração não duplicável dos componentes e exemplo visual |
| Alterar `Assets/Scenes/SampleScene.unity` | Referências e geometria do exemplo, preservando mudanças anteriores |
| Alterar `Docs/AI/UnityProjectContext.md` | Evidências, valores finais e limitações |
| Temporário `Assets/Editor/RamPressValidation.cs` | Menu Tools/PC Assembly/Validate RAM Press; baseline e Play simulado; removido no fim |

Criar/preservar .meta de todo asset novo. Não editar fontes do pacote. `RamSocketFilter.cs` pode permanecer intacto: usa `socket.GetAttachTransform` e já libera seleção do próprio socket antes de consultar abertura das travas.

### Task 1: Aquisição dos polegares e reconhecimento do gesto

**Interfaces:**
- `public readonly struct RamThumbFrame`: `Vector3 LeftPosition, RightPosition`; `bool LeftValid, RightValid`; `float Time`; construtor com esses cinco argumentos nessa ordem.
- `RamThumbTracking : MonoBehaviour`: `event System.Action<RamThumbFrame> Updated`; `[SerializeField] Transform m_TrackingSpace`; `OnEnable/OnDisable` e descoberta/reconexão do subsistema; sem métodos de injeção de testes.
- `public enum RamPressFeedback { WaitingForThumbs, OneThumb, Misaligned, Pressing, Complete }`.
- `public sealed class RamPressGesture`: construtor `(float contactRadius, float approachHeight, float pressDistance, float maxSkew, float maxSampleGap)`; `RamPressFeedback Update(RamThumbFrame frame, Vector3 firstZone, Vector3 secondZone, Vector3 up)`; `void Reset()`.

- [x] **1. Baseline:** criar verificador temporário que resolve tipos por reflection, registrando FAIL se ainda não existe detecção bilateral. Executar pelo menu do Editor e arquivar resultado em `work/ram-press-baseline.txt` do chat. Não introduzir referência a tipo inexistente que impeça compilar o projeto inteiro.
- [x] **2. Escrever testes do gesto:** fixtures em metros, zona A=(-0.08,0,0), B=(0.08,0,0), up=(0,1,0), raio=0.018, aproximação=0.012, curso=0.006, simultaneidade=0.25 s, intervalo máximo=0.12 s. Série válida começa 30 mm acima, aproxima e termina 6 mm abaixo do início de contato em passos de 0.02 s. Deve concluir exatamente depois de ambos cumprirem o curso; sequência estática não conclui.
- [x] **3. Confirmar falhas antes de implementar:** só uma mão, mesma extremidade, contato inicial já dentro, entrada lateral/inferior, só um lado descendo, movimento lateral predominante, extremos trocados no meio, tempo repetido/retrocedendo, lacuna >0.12 s, pose inválida e retomada sem nova aproximação. Mãos trocadas entre extremidades são válidas se mantidas distintas durante o gesto. `Reset()` elimina todo progresso.
- [x] **4. Implementar reconhecimento:** usar projeção no eixo de inserção e distância transversal; armar cada mão acima da zona, guardar atribuição/extremidade, exigir contato e curso bilateral dentro da janela. Reiniciar em inválido/desalinhado/intervalo inválido; após concluir não reutilizar histórico sem Reset. Valores são ajustáveis, não força.
- [x] **5. Implementar tracker:** consumir XRHandSubsystem.updatedHands somente Dynamic; exigir flags LeftHandJoints/RightHandJoints, isTracked e ThumbTip.TryGetPose válidos. Converter pela Camera Offset do rig. trackingLost, subsistema parado/trocado, componente desabilitado e snapshot sem atualização recente devem invalidar amostras. Não usar apenas isTracked nem coordenadas antigas.
- [x] **6. Validar fronteira XR:** no verificador, gerar mão sem ThumbTip válido mas IndexTip válido e confirmar que não emite polegar válido; conferir transformação de tracking com translação/rotação e invalidade na troca do subsistema. Usar reflection/fixtures somente no verificador, não adicionar API exclusiva para testes ao produto. Executar menu com todos os casos, guardar relatório de zero FAIL/ERROR.

### Task 2: Apoio, assentamento e bloqueio definitivo

**Interfaces consumidas:** `RamThumbTracking.Updated`, `RamPressGesture.Update/Reset`, contratos da tarefa 1.

**Interfaces produzidas:**
- `public enum RamPressState { Empty, Positioned, Seating, Installed }`.
- `RamPressSlot : MonoBehaviour`: propriedades `RamPressState State`, `XRGrabInteractable Module`, `RamPressFeedback Feedback`; `bool TryGetPressZones(out Vector3 firstZone, out Vector3 secondZone)`; `void ProcessThumbFrame(RamThumbFrame frame)` recebe entrada da coordenação central. Referências serializadas para socket, par de travas e assento original; transições privadas.
- `RamPressCoordinator : MonoBehaviour`: referências serializadas para tracker e os quatro RamPressSlot; assina Updated e encaminha uma amostra válida a no máximo um slot. Pontas de cada mão devem apontar para o mesmo slot mais próximo; empate/ambiguidade ou mãos indicando slots diferentes não confirma. Ao mudar o destino, enviar amostra inválida aos demais para limpar históricos. Não gerar entrada sintética a partir da demonstração.
- `RamInstallationLock : MonoBehaviour, IXRSelectFilter`: `bool IsLocked`, `XRSocketInteractor OwnerSocket`; `bool TryLockTo(XRSocketInteractor socket)` verifica captura exclusiva atual antes de bloquear; `Process` permite tudo antes de bloquear e só OwnerSocket depois. Registrar em OnEnable/remover em OnDisable, conservando estado durante desativação/reativação na mesma sessão.
- `RamLatch.CloseForInstallation(float progress)` e `RamSlotLatches.CloseForInstallation(float progress)`: fechamento de 55° a 0° com clamp 0..1, somente em slot ocupado e sem mão selecionando a trava.

- [x] **1. Escrever reprodução falha:** importar cópia do verificador anterior a partir da pasta work do chat como referência, não para substituir cena. Abrir ambas as travas com interactor simulado, soltar RAM correta no socket. Assertar `Positioned`, não Installed; módulo não cai com gravidade, pode ser retirado antes de confirmar, duas travas abertas. Antes da implementação, registrar falha da ausência do estado intermediário.
- [x] **2. Implementar attach provisório:** em runtime guardar assento original e substituir socket.attachTransform por filho temporário com posição mundial `seat.position + seat.forward * 0.008f`, mesma rotação. O attach original e seus valores em edição ficam intactos. selectEntered inicia Positioned; selectExited limpa histórico/estado e restaura offset provisório, sem mover a RAM retirada.
- [x] **3. Integrar polegares e coordenação:** derivar topo/extremidades das bounds do BoxCollider do módulo, transformadas ao espaço do attach e depois ao mundo. Zonas ficam um pouco para dentro dos extremos longos. Só avaliar após RAM estabilizar no apoio e possuir apenas o socket como seletor; conferir essa exclusividade novamente imediatamente antes de TryLockTo. Coordenador escolhe um único destino antes de encaminhar o snapshot; módulo errado, mão pegando, troca de destino/módulo ou saída do socket reiniciam histórico.
- [x] **4. Implementar confirmação:** TryLockTo bem-sucedido muda para Seating, bloqueia mãos, anima o MESMO attach provisório até o assento original durante 0.25 s e fecha as duas travas com o mesmo progresso. O XRSocketGrabTransformer consulta o attach a cada atualização: não remover/recriar seleção nem teleportar Rigidbody manualmente. Finalizar Installed uma vez; nenhum movimento de outras RAMs. Desativação interrompe callbacks/corrotinas sem deixar inscrição duplicada; reiniciar Play limpa runtime.
- [x] **5. Exercitar falhas e regressões:** testar 16 pares RAM/slot, orientação invertida, lateralidade do slot vizinho, arremesso, bloqueio do frame de soltura, pivôs, fechamento e ocupação. Testar retirada no frame da confirmação, troca de slot/módulo, tentativa de segunda RAM e de instalar em dois slots. Com duas RAMs apoiadas em slots adjacentes, só a mais próxima dos dois polegares pode instalar; mãos indicando slots diferentes e posição no meio dos dois não instalam nenhuma. Fixtures com placa rotacionada/escalada devem produzir exatamente 8 mm mundiais de apoio e assento final original.
- [x] **6. Verificar bloqueio pelas interfaces reais:** após Installed, `IXRSelectInteractor.CanSelect` de mão próxima e raio deve ser false; do próprio socket deve ser true mesmo com travas fechadas; outro socket false. A RAM continua selecionada e sem queda/ejeção por vários frames. Antes de Installed, mão ainda consegue retirar e recolocar. Substituição indevida de proprietário deve falhar.
- [x] **7. Guardar resultado:** menu Validate RAM Press produz relatório de casos positivos/negativos e zero FAIL/ERROR para tarefa 2; sem headset. Rever diff para confirmar nenhuma alteração no sample de mira ou no OBJ original.

### Task 3: Demonstração, mensagens e configuração da cena

**Interfaces consumidas:** State/Module/Feedback/TryGetPressZones do RamPressSlot e fechamento guiado da tarefa 2.

**Interfaces produzidas:** `RamPressDemonstration : MonoBehaviour` com referências serializadas aos objetos exclusivamente visuais (dois polegares, módulo e duas travas). Ciclo local em Update, sem escrever em nenhum slot real. `RamPressSceneBuilder.Build()` por menu Tools/PC Assembly/Configure RAM Press, proibido em Play e idempotente numa cena já configurada.

- [x] **1. Escrever testes falhos de feedback:** quatro sockets com RAM provisória não mostram "instaladas"; só quatro State.Installed permitem esse texto. Positioned pede dois polegares, OneThumb pede uma mão em cada extremidade, Misaligned pede alinhamento, Installed informa travas fechadas. Guardar baseline antes de alterar RamAssemblyHint.
- [x] **2. Implementar builder:** validar cena/rig únicos e as quatro configurações atuais antes de editar. Adicionar um tracker e um coordenador comuns, RamPressSlot em cada socket e RamInstallationLock em cada módulo, referências explícitas e componentes visuais. Preservar GUIDs, poses, colliders e luzes anteriores; não executar builders antigos sobre um conjunto existente. Segundo Build não cria duplicatas nem apaga ajustes do usuário.
- [x] **3. Implementar exemplo:** dois polegares estilizados com segmentos arredondados e unhas para serem reconhecíveis, material URP transparente, pequena RAM com contatos dourados e duas travas. Dispor junto da placa sem cobrir os slots; legenda "DEMONSTRAÇÃO". Loop lento de aproximação, pressão conjunta, descida e fechamento; retorno suave. Nenhum Collider, Rigidbody, XRInteractor/Interactable ou chamada ao tracker/gesto; não reutilizar referências de objetos reais.
- [x] **4. Atualizar mensagens:** consultar RamPressSlot para estados; manter instrução de abertura quando vazio e aviso de segurança sempre acessível no exemplo: "Pressione firme, gradual e uniformemente. Se estiver torta ou não encaixar, pare e reposicione. Não force." Preservar frente do TMP e rotação local identidade do filho Instrução; permitir ler no Game View e com aproximação à bancada.
- [x] **5. Executar integração:** arquivar backup da cena e configurações anteriores em work antes de Build; aplicar somente fora de Play e salvar. Verificar referências não nulas, quatro módulos/slots, oito travas, um tracker, um coordenador e um exemplo. Rodar novamente Build e garantir idempotência. Demonstração tocando visualmente uma RAM real nunca confirma instalação.
- [x] **6. Verificar no Editor:** rodar conjunto inteiro pelo menu Validate RAM Press em dois ciclos parar/iniciar Play. Conferir Console, animação e textos no Game View. Salvar relatórios separados com contagem e zero FAIL/ERROR; não alterar rig/câmera permanentemente para enquadrar o teste. Testar desativar/reativar tracker e perda/retorno de rastreio simulado sem confirmar automaticamente.
- [x] **7. Documentar e limpar:** atualizar Docs/AI/UnityProjectContext.md com aprovação, implementação, valores reais, evidência simulada, relato anterior do headset e novo teste físico ainda pendente. Copiar código/relatórios do verificador para work; remover somente verificador temporário e .meta, recompilar e conferir Console. Preservar builders e todos os assets usados. Conferir poses/escalas dos objetos anteriores contra o backup e executar git diff --check para fontes/docs.

## Verificação final e entrega

- [x] Revisão independente do diff integral contra a spec, incluindo arquivos novos; corrigir achados importantes e repetir os testes afetados.
- [x] Relatar o que foi realmente testado. Não chamar teste simulado de teste com headset nem declarar build Android sem execução.
- [x] Pedir ao usuário ensaio no headset: dois polegares, uma mão só, aproximação incorreta, perda/retorno do rastreio, retirada provisória, fechamento e impossibilidade de retirada final em todos os slots.
- [x] Sem commit/push automático; mudanças salvas localmente para teste.

## Revisão do plano

Cobertura conferida contra todos os itens da spec: rastreio (1), estados e bloqueio (2), orientação pedagógica e demonstração (3), preservação e evidências (globais/final). Interfaces usadas nas tarefas 2/3 correspondem às produzidas em 1/2. Cinco riscos de Review Focus possuem testes nas tarefas indicadas. Parâmetros iniciais explicitados como decisões do assistente, ajustáveis com teste VR.

## Execução

Execução nativa aprovada pelo usuário e realizada no projeto aberto, com backups e preservação das alterações locais. As três tarefas foram implementadas e passaram na verificação final: 24 casos de gesto/tracking, nove de reconexão e 12 de demonstração/configuração em Edit; dois ciclos finais de Play com 74 casos novos, 270 regressões e um aviso provisório por ciclo, sem FAIL/ERROR.

Revisão independente concluída. Cache antigo de módulo na reativação foi reproduzido e corrigido; reconexão de subsistema, retirada no frame de confirmação e fixture rotacionada/escalada foram acrescentadas à cobertura. Verificadores/relatórios e ledger preservados em work do chat; verificadores temporários removidos de Assets. Ensaio físico dos dois polegares e build Android não executados. Nenhum novo commit/push foi feito.
