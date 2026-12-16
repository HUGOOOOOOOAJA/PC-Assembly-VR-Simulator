# RAM: encaixe guiado por dois polegares

## Situação e intenção

O simulador educacional ensina montagem de computadores em VR. Em 28/10/2026, o usuário confirmou que abrir as travas e posicionar a RAM funcionou no headset. Isso é relato do usuário, não um novo teste executado pelo assistente.

Hoje os quatro sockets capturam automaticamente uma RAM alinhada depois que as duas travas foram abertas e soltas. As travas permanecem abertas; a RAM pode ser retirada. A próxima etapa deve ensinar o gesto de instalação: pressionar por cima, com um polegar de cada mão, e então fechar as duas travas e impedir a retirada.

Checkpoint anterior: `99fe0f5`. Na inspeção atual já há alterações locais do usuário em `Assets/Scenes/SampleScene.unity` e `Assets/XR/Settings/OpenXRPackageSettings.asset`. Preservá-las; não restaurar esses arquivos ao checkpoint. Não fazer novo commit nem push sem pedido específico.

## Requisitos confirmados com o usuário

- Manter os quatro módulos e quatro slots atuais, com suas oito travas.
- Abertura das duas travas continua obrigatória antes de posicionar a RAM.
- Usar os dois polegares, um de cada mão, pressionando as extremidades superiores da RAM.
- Mostrar como fazer, não apenas escrever uma instrução.
- Avisar para pressionar firme, de forma reta e alinhada, sem ensinar a forçar uma peça torta.
- A RAM só fica instalada após o gesto. Suas duas travas fecham e ela não pode ser retirada durante aquela sessão.
- O usuário escolheu o encaixe guiado, em vez de empurrão livre por física.

## Abordagens consideradas

1. **Encaixe guiado (escolhido):** o socket oferece apoio provisório; sensores de contato dos polegares reconhecem um movimento bilateral de cima para baixo; uma animação curta assenta a peça e fecha as travas. Prioriza estabilidade e repetibilidade pedagógica.
2. **Física livre (não escolhida):** mãos físicas empurram um Rigidbody entre colliders e restrições mecânicas. Exige ajustar colisões delicadas e tende a produzir vibração, expulsão ou travamento com rastreio imperfeito. Não é necessário para ensinar o gesto neste MVP.

## Escopo e exclusões

Implementar apoio provisório, reconhecimento dos dois polegares, assentamento guiado, fechamento e bloqueio, avisos e demonstração visual. Não alterar o cenário, a mesa, a placa original, iluminação ou a correção de mira em `PinchPointFollow.cs`.

Não implementar nesta etapa: colisão do corpo com a mesa, bloqueio físico de toda a mão contra o cenário, áudio, simulação de quebra/dano, retirada da RAM instalada, persistência entre sessões ou atualização de pacotes. A colisão do corpo é uma etapa posterior, conforme o foco acordado na conversa.

Contato dos polegares é uma detecção localizada, não a introdução de um sistema completo de mãos rígidas. O headset fornece rastreio; o software não deve alegar medir força real nem certificar que o aluno pode exercer determinada força em hardware real.

## Estados por slot

### 1. Vazio

RAMs continuam manipuláveis normalmente. O slot só aceita uma RAM da lista existente, com as duas travas abertas e soltas, pose válida e velocidades baixas. Preservar a proteção contra captura no mesmo frame da soltura e contra arremesso, inversão e captura pelo slot vizinho.

### 2. Posicionada / aguardando pressão

Captura provisória mantém uma única RAM alinhada, alguns milímetros acima da posição final. Ela não cai enquanto o usuário libera as mãos para usar os dois polegares. Isso não conta como instalação concluída e não fecha as travas.

Antes da confirmação, o usuário ainda pode agarrar e retirar a RAM para corrigir o posicionamento. Retirada, troca de módulo ou perda da captura limpam todo o progresso do gesto. O apoio não pode mover as outras RAMs ou ocupar outro slot. As travas não são manipuláveis enquanto o módulo está apoiado, como já ocorre para um socket ocupado.

O ponto de assento final precisa ser preservado separadamente do apoio provisório. Não deslocar permanentemente os attaches originais nem afrouxar tolerâncias de orientação/posição. O builder decide a integração exata com o XRI; adicionar apenas uma condição de dedos ao filtro atual é insuficiente, pois a RAM cairia enquanto as mãos se preparam.

### 3. Assentando

Após reconhecer pressão bilateral válida, bloquear novas pegadas, mover a RAM até o assento final e fechar as duas travas com animação curta e coordenada. Uma única transição por módulo/slot; sem depender de um novo gesto de pinça.

### 4. Instalada e travada

RAM permanece na pose final e não pode ser selecionada por nenhuma mão, nem por interação próxima nem pelo raio. A seleção pelo próprio socket continua válida: não desregistrar abruptamente o grab nem ejetar a seleção ao bloquear outras mãos. Travas permanecem fechadas e bloqueadas.

Parar/iniciar Play reinicia como a cena atual: slots vazios, RAMs na mesa, travas fechadas. Não salvar em edição as poses de um ensaio.

## Reconhecimento da pressão

- Usar dados de juntas do XR Hands já instalado e o espaço de tracking correto do rig; não alterar os scripts de mira.
- Identificar a ponta do polegar esquerdo e direito separadamente. Ambos precisam ter rastreio e poses válidas, com atualização recente no mesmo ciclo lógico. Dados inválidos, subsistema parado ou rastreio perdido desarmam o gesto e limpam progresso, sem concluir o encaixe.
- Duas zonas pequenas no topo da RAM, próximas das duas extremidades. Cada zona deve conter um polegar de mão diferente; dois contatos de uma mão, um único polegar ou duas pontas na mesma extremidade não bastam. Aceitar mão esquerda/direita em qualquer extremidade, desde que sejam distintas.
- Exigir aproximação por cima e movimento curto descendente dos dois polegares, praticamente ao mesmo tempo, no eixo de inserção do slot. Encostar na lateral, atravessar por baixo, apenas repousar, agarrar a peça ou iniciar com as pontas já dentro não deve confirmar.
- Durante a pressão, a RAM precisa continuar apoiada no mesmo slot e não pode estar agarrada por mão alguma. Não compartilhar progresso entre slots ou entre módulos.
- Interpretar "reto" como pressão alinhada para baixo, sem inclinar/deslocar lateralmente a RAM. Não impor uma pose anatômica rígida ou um ângulo específico das falanges sem validar conforto e rastreio no headset.
- Contato simples sem movimento e uma única mão nunca instalam a RAM.

### Parâmetros iniciais: decisões propostas pelo assistente

São valores ajustáveis pelo builder e pelo teste VR, não medidas de força nem requisitos ditados pelo usuário: apoio aproximadamente 6–8 mm acima do assento, curso reconhecido de poucos milímetros, pequena tolerância de contato e breve janela de simultaneidade. Dimensionar zonas pelas bounds reais da RAM em unidades mundiais, independentemente da escala do modelo. Documentar os valores finais e testar também valores próximos dos limites. Evitar exigir oclusão prolongada das pontas para reconhecer o gesto.

## Instrução e demonstração visual

Usar o painel em mundo já existente e um exemplo visual junto da placa, sem cobrir o slot em uso ou receber interações. Mostrar dois polegares semitransparentes estilizados e reconhecíveis, um sobre cada extremidade, repetindo lentamente: aproximar por cima, pressionar ambos para baixo, RAM descer e travas fechar. Diferenciar claramente o exemplo da RAM real; sua animação é apenas visual e nunca gera contatos/progresso de instalação.

As formas dos polegares podem ser construídas como geometria 3D simples, sem importar bibliotecas/modelos externos. Cores, tamanho, layout e duração são decisões do builder; não substituir por dois pontos abstratos sem indicar o gesto.

Mensagens propostas:

- Sem RAM apoiada: "Abra as duas travas e alinhe os contatos dourados com o slot."
- RAM apoiada: "Coloque um polegar em cada extremidade superior. Mantenha a RAM alinhada e pressione reto para baixo, com os dois polegares juntos."
- Alerta sempre acessível na demonstração: "Pressione firme, gradual e uniformemente. Se estiver torta ou não encaixar, pare e reposicione. Não force."
- Só um contato: "Use os dois polegares, um de cada mão."
- Gesto desalinhado: "Mantenha os dois lados alinhados e pressione para baixo."
- Concluído: "RAM instalada. Travas fechadas."

Não exigir apertar com mais força para corrigir falha de rastreio. Não afirmar que a RAM real deve ser inserida em qualquer orientação, nem que o módulo suporta força ilimitada. O feedback será pedagógico, não uma instrução de força mensurável.

## Validação e evidências necessárias

1. Regressões de abertura, oito dobradiças, quatro slots, quatro RAMs, pose, velocidade, soltura e ocupação.
2. Apoio provisório estável com gravidade e ambas as mãos livres; retirada antes da confirmação ainda permitida.
3. Casos negativos: uma mão, dedos incorretos, mesma extremidade, contato parado, aproximação lateral/inferior, movimento só de um polegar, rastreio inválido/antigo/perdido, módulo agarrado, troca de slot/módulo, demonstração visual e dois slots disputando a mesma RAM.
4. Caso positivo bilateral, inclusive retomada após perder/recuperar rastreio: um assentamento, fechamento das duas travas, pose final e bloqueio de seleção próxima/distante, sem bloquear o próprio socket.
5. Mensagens coerentes com cada estado e quatro slots só considerados instalados depois do travamento final.
6. Dois ciclos de parar/iniciar Play, Console e compilação; nenhum objeto anterior deve mudar de pose ou escala em edição.
7. Headset: contato real dos polegares, oclusão, mão esquerda/direita, conforto, demonstração e legibilidade. Só o usuário pode confirmar esse teste físico se o assistente não tiver acesso ao dispositivo.

O projeto não tem suíte customizada permanente. Usar verificadores temporários no Editor, com baseline falhando antes da implementação, preservando código e resultados na pasta de trabalho do chat. Não confundir teste simulado com teste real no headset, nem declarar build Android validado sem executá-lo.

## Aprovação

Abordagem guiada e desenho escrito aprovados pelo usuário em 28/10/2026. Próximo passo: plano de implementação e testes, seguido da escolha do modo de execução. Nenhuma aprovação autoriza commit ou push automático.
