# PROJECT_CONTEXT — Jogo 3D de labirinto procedural

**Versão:** 0.1 — Contexto inicial para agente de desenvolvimento  
**Estado:** pré-produção / construção do mundo  
**Nome do jogo:** ainda não definido

## 1. Instrução ao agente

Este documento estabelece a visão do jogo, as regras do mundo e a primeira etapa de implementação. O objetivo imediato não é criar um jogo completo, mas construir a fundação de um ambiente 3D explorável: a gruta central e um grande labirinto procedural que se reorganiza após a derrota de cada boss.

Diferencie requisitos estabelecidos pelo autor de propostas técnicas ajustáveis. Não amplie o escopo para sistemas de combate, inventário, diálogos, narrativa avançada ou criação de ferramentas complexas antes de validar o mundo. Inspecione os arquivos e as versões de software existentes antes de alterar o projeto. Caso não exista projeto, inicialize uma estrutura mínima. Não presuma que assets ou código já foram implementados.

## 2. Visão do jogo

O projeto é um jogo 3D de fantasia sombria, estilizado, voltado à exploração de um labirinto e ao enfrentamento de bosses. A estética não deve buscar fotorrealismo. A referência visual inicial é **SLUDGE LIFE**, particularmente sua identidade estilizada, geometria expressiva e liberdade em relação ao realismo. O jogo terá identidade própria, com ambientes subterrâneos escuros e modelagem mid poly, sem reproduzir personagens, mapas ou assets da referência.

### Premissa narrativa

O jogador desperta em uma gruta escura, sem saber como chegou ali. Ele ouve a voz de um goblin, que explica que foi transportado para um labirinto. Para voltar ao mundo real, precisará derrotar os bosses que existem nesse lugar.

A gruta é o centro permanente do labirinto. Após derrotar um boss, o jogador retorna à gruta e o labirinto é gerado novamente. O espaço que o jogador conhecia deixa de existir naquela configuração, exigindo nova exploração.

A natureza do goblin, a origem do labirinto, o número de bosses e o desfecho da história permanecem indefinidos. Não inventar esses elementos como requisitos definitivos.

## 3. Direção artística

- Modelagem **mid poly estilizada**, sem preocupação com fidelidade fotográfica.
- Atmosfera escura, misteriosa, subterrânea e opressiva.
- Formas geométricas expressivas, pedras irregulares, silhuetas marcantes e superfícies estilizadas.
- Iluminação localizada, sombras e contraste suficiente para permitir navegação e leitura espacial.
- Materiais sugeridos: pedra, terra, rocha úmida, metal envelhecido e musgo.
- Paleta sugerida: cinzas frios, preto azulado, verde musgo, marrom escuro e roxo profundo. Fontes de luz podem contrastar com tons âmbar ou verde espectral.
- Evitar tanto o fotorrealismo quanto a aparência de um conjunto de cubos genéricos sem acabamento. O protótipo lógico, entretanto, pode utilizar geometria simples temporária.

A gruta deve ter uma identidade visual reconhecível. Corredores, interseções e arenas devem pertencer ao mesmo universo artístico, com variações suficientes para reduzir a repetição visual.

## 4. Tecnologias e pipeline de assets

**Godot 4 (.NET) + C#** é a abordagem técnica proposta para a engine, geração procedural, lógica, física e gerenciamento do mundo. **Three.js + JavaScript + IA** é a abordagem escolhida para a modelagem dos assets. Não depender inicialmente de modelagem manual no Blender.

Fluxo previsto:

```text
IA → código JavaScript → geometria Three.js → GLTFExporter (.glb)
   → importação no Godot → cenas, colisões, iluminação e gameplay
```

O Three.js será utilizado para produzir e inspecionar os modelos, não como a engine final do jogo. Priorizar scripts de geração reutilizáveis e exportação GLB. Uma interface de Asset Studio pode ser construída posteriormente, mas não é necessária para começar.

Os modelos exportados devem respeitar escala, origem, orientação, dimensões de encaixe, materiais compatíveis com glTF e nomenclatura consistente. Shaders personalizados e colisões devem ser tratados no Godot quando não forem transferíveis. Validar a importação real de um primeiro asset antes de multiplicar os modelos.

## 5. Escala do mundo — decisão atual

O mapa anteriormente sugerido de 103 × 103 células foi considerado grande demais. A nova referência reduz aproximadamente pela metade a **área total**, não cada dimensão lateral. Isso mantém um labirinto grande e preserva uma matriz ímpar com centro definido.

| Parâmetro | Referência inicial |
|---|---:|
| Matriz lógica | 73 × 73 células |
| Total de células | 5.329 |
| Dimensão de cada célula | 10 × 10 m |
| Limites horizontais do mundo | 730 × 730 m |
| Área total delimitada | 532.900 m² (0,5329 km²) |
| Centro da matriz (índice a partir de zero) | (36, 36) |
| Centro no mundo 3D | (0, 0, 0) |
| Gruta central (referência) | 30 × 30 m; altura aproximada de 12 m |
| Corredor (referência) | 5 m de largura; 6 m de altura |
| Arena (referência inicial) | 70 × 70 m |
| Conexões da gruta | 4, proposta inicial |
| Conexões por arena | 4, proposta inicial; múltiplas são obrigatórias |

A área delimitada inclui paredes, espaços não navegáveis e salas. Não equivale à superfície caminhável nem ao comprimento dos corredores. As dimensões físicas, número de acessos e tamanho das arenas são parâmetros configuráveis, sujeitos a testes de escala e navegação. A quantidade de bosses não está definida; quatro arenas podem ser usadas como cenário de teste, sem estabelecer o número final.

## 6. Topologia e regras obrigatórias

O mundo deve ser uma rede de corredores e ambientes conectados, não uma sequência linear de fases. A representação lógica pode ser uma matriz, um grafo ou uma combinação dos dois.

### Gruta central

- Deve estar sempre no centro geométrico do labirinto e conservar sua posição e identidade entre gerações.
- É o ponto inicial do jogador e seu destino após vencer cada boss.
- Deve possuir acessos que se conectem à rede de corredores a cada geração.
- A geometria e a cena da gruta não devem ser destruídas junto com os segmentos procedurais.
- A proposta inicial é uma gruta de geometria orgânica, com quatro passagens cardeais. Não confundir o centro lógico de uma célula com a extensão física de uma sala de várias células.

### Corredores e conectividade

- Todos os espaços navegáveis devem possuir pelo menos uma rota até a gruta, em condições normais de exploração.
- A expressão “todos os caminhos levam à gruta” significa conectividade global: não exige que toda escolha de direção leve imediatamente ao centro.
- Devem existir circuitos e rotas alternativas. Evitar um labirinto puramente arbóreo, sem possibilidades de contorno.
- Becos sem saída conectados são permitidos nesta proposta; sua frequência é ajustável. Regiões isoladas não são permitidas.
- Nenhum boss deve ser passagem obrigatória para alcançar outro boss. O bloqueio temporário de uma arena durante combate é uma decisão futura.
- Não deve haver sobreposição indevida entre salas, corredores e paredes, nem acessos bloqueados por incompatibilidade geométrica.

### Arenas dos bosses

- Devem ser ambientes maiores do que os corredores, posicionados proceduralmente fora da gruta central.
- Cada arena precisa de múltiplos acessos reais à rede do labirinto, preferencialmente em lados diferentes.
- Uma saída que termina imediatamente em uma parede ou num trecho desconectado não conta como acesso válido.
- As posições e conexões das arenas podem mudar em cada regeneração.
- Uma arena não deve ser usada como ponte obrigatória entre regiões do mapa. Verificar isso removendo as arenas do grafo de circulação e testando a conectividade dos corredores restantes.
- Após a derrota de um boss, a nova geração não deve reinstanciá-lo como adversário ativo. O destino arquitetônico de sua arena antiga é indiferente: o mapa anterior será substituído.

## 7. Ciclo de regeneração

```text
Iniciar jogo
  → Instanciar gruta fixa
  → Gerar e validar labirinto com seed inicial
  → Construir ambiente 3D e posicionar jogador na gruta
  → Exploração
  → Boss derrotado
  → Registrar progressão / boss derrotado
  → Retornar jogador à gruta
  → Remover geometria procedural anterior
  → Gerar e validar nova topologia com nova seed
  → Construir novo labirinto e liberar exploração
  → Repetir até concluir a progressão
```

A gruta, o jogador e o estado da partida devem pertencer a uma camada persistente durante a troca de mapa. Apenas os elementos do mundo procedural devem ser substituídos. Impedir movimentação durante a transição se necessário e garantir que o jogador esteja em posição segura antes de remover colisões antigas.

O evento de derrota deverá ser simulado por uma tecla ou comando de depuração nesta fase. Não é necessário implementar o combate para testar a reconstrução. A regeneração não deve ocorrer apenas porque o jogador entrou novamente na gruta. O gatilho estabelecido é a derrota de um boss e o retorno ao centro.

A progressão de bosses deve permanecer em memória. Inventário, atributos e persistência em disco são extensões futuras. Quando todos os bosses forem derrotados, o fluxo de encerramento será definido separadamente.

## 8. Estratégia de geração procedural proposta

Utilizar uma geração determinística baseada em seed. O algoritmo poderá combinar DFS aleatorizado, uma estrutura de grafo e inserção de conexões extras. O DFS não é uma obrigação; outra abordagem é aceitável se respeitar todas as invariantes.

1. Inicializar matriz e gerador pseudoaleatório com seed explícita.
2. Reservar a região central da gruta e seus portais.
3. Reservar regiões válidas para as arenas de teste ou bosses ainda ativos; impedir interseções indevidas.
4. Gerar a malha de corredores conectada à gruta, preservando as reservas.
5. Criar conexões adicionais para formar circuitos e reduzir a linearidade.
6. Conectar cada arena à malha por múltiplos portais em posições válidas.
7. Validar topologia, acessibilidade, dimensões e limites do mapa.
8. Caso inválido, corrigir a topologia ou gerar outra candidata com tentativas limitadas e diagnóstico explícito.
9. Converter o layout validado em descritores de módulos, com posição, rotação e tipo.
10. Instanciar a geometria e as colisões no Godot.

A validação deve usar BFS/DFS a partir da gruta e confirmar que todos os elementos navegáveis foram alcançados. Verificar também os acessos das arenas, a conectividade sem atravessá-las, os limites físicos e a ausência de sobreposições. Para dimensões ímpares como 73, não presumir que o índice central possui a paridade exigida por algoritmos de carving com saltos de duas células; adaptar a representação e conectar o hub explicitamente.

## 9. Biblioteca modular 3D

Produzir inicialmente os seguintes modelos ou cenas reutilizáveis:

| Asset | Finalidade |
|---|---|
| Cave | Gruta fixa, área de spawn e portas de conexão |
| CorridorStraight | Corredor reto |
| CorridorCorner | Curva de 90 graus |
| CorridorTJunction | Junção de três vias |
| CorridorCross | Interseção de quatro vias |
| CorridorDeadEnd | Extremidade fechada, quando utilizada |
| Portal | Transição entre corredores e salas |
| BossArena | Sala ampla com múltiplos portais |

Utilizar um contrato modular com célula de 10 m, piso alinhado e portais de dimensões padronizadas. A referência de abertura é 5 m de largura e até 5 m de altura livre. A origem de cada módulo deve ser consistente; a rotação em torno do eixo vertical precisa manter os encaixes. Salas maiores ocupam várias células e necessitam de portas explicitamente mapeadas.

Na primeira etapa, exportar a gruta em GLB e testar no Godot. Os demais módulos podem começar como placeholders e ser substituídos por versões mid poly geradas em Three.js, sem modificar o algoritmo lógico.

## 10. Arquitetura sugerida

Separar geração lógica, renderização, gerenciamento de mundo e progressão. Estrutura de referência (adaptar ao repositório existente):

```text
LabyrinthGame/
├── asset-studio/
│   ├── generators/       # Scripts Three.js para modelagem
│   ├── materials/        # Materiais reutilizáveis
│   └── exporters/        # Exportação GLB
└── game/                 # Projeto Godot .NET
    ├── project.godot
    ├── assets/models/
    ├── scenes/
    │   ├── World.tscn
    │   ├── Cave.tscn
    │   ├── Player.tscn
    │   └── modules/
    └── scripts/
        ├── MazeGenerator.cs
        ├── MazeLayout.cs
        ├── MazeValidator.cs
        ├── MazeBuilder.cs
        ├── WorldManager.cs
        └── GameState.cs
```

- **MazeGenerator:** geração determinística da topologia, sem dependência de meshes.
- **MazeLayout:** dados de células, salas, conexões, portais, seed e posições.
- **MazeValidator:** invariantes, conectividade e diagnóstico de falhas.
- **MazeBuilder:** tradução da topologia em cenas, geometria e colisões.
- **WorldManager:** ciclo de vida, transição e regeneração segura.
- **GameState:** identificação dos bosses derrotados e estado persistente em memória.

A árvore de cenas deve distinguir `Persistent` (gruta e jogador) de `GeneratedMaze` (módulos substituíveis). A arquitetura é uma sugestão, não uma exigência de nomes de classes.

### Desempenho

Manter os dados lógicos do mapa completo na memória é adequado para esta escala. Evitar criar milhares de luzes dinâmicas, materiais independentes ou nós desnecessários. Medir tempo de geração, instanciação e taxa de quadros. Reutilizar meshes e materiais e considerar agrupamento de geometria estática. Prever divisão espacial em chunks, mas implementar streaming apenas quando os testes indicarem necessidade; não introduzir complexidade prematuramente. Se houver streaming, não confundir descarregamento de geometria com alteração da topologia.

## 11. Primeira entrega — mundo explorável

### Ordem de implementação

1. Inspecionar ou inicializar o projeto Godot .NET e o ambiente Three.js.
2. Criar a gruta central em Three.js, exportar GLB e importar no Godot com colisão funcional.
3. Criar um controlador de jogador mínimo para exploração e testes de colisão (perspectiva definitiva ainda não escolhida).
4. Criar os módulos provisórios de corredor, junções e arena.
5. Implementar a geração lógica 73 × 73 e a visualização de depuração em vista superior.
6. Implementar validações automatizadas de topologia, incluindo as arenas.
7. Instanciar os módulos no Godot e testar navegação, escala e iluminação.
8. Simular a derrota de um boss, retornar à gruta e regenerar o mundo com uma nova seed.
9. Testar múltiplas regenerações, medir desempenho e substituir placeholders por assets estilizados de forma incremental.

### Critérios de aceitação

- [ ] O jogo abre em uma gruta central navegável e com colisões funcionais.
- [ ] A gruta e o ponto de spawn permanecem estáveis após regenerações.
- [ ] O mapa padrão possui 73 × 73 células, com escala configurável.
- [ ] A mesma seed, configuração e conjunto de bosses ativos reproduzem a mesma topologia lógica.
- [ ] Seeds distintas normalmente produzem topologias distintas.
- [ ] Todas as áreas navegáveis têm rota até a gruta.
- [ ] As arenas têm múltiplos acessos válidos e não são passagens obrigatórias.
- [ ] Não existem salas sobrepostas indevidamente nem portais bloqueados.
- [ ] Um gatilho de teste registra a derrota, retorna o jogador à gruta e gera novo mapa.
- [ ] Um boss derrotado não volta a ser selecionado como ativo.
- [ ] A troca de mapa não deixa colisões antigas, módulos duplicados ou jogador preso na geometria.
- [ ] O validador executa sobre um lote de seeds (sugestão inicial: 100) e informa claramente eventuais falhas.
- [ ] O agente documenta como executar, testar e regenerar o protótipo.

## 12. Limites da etapa atual

Não implementar ainda bosses completos, combate avançado, IA de inimigos, economia, inventário, missões, diálogos definitivos, multiplayer, sistema de saves completo ou um editor de assets sofisticado. O goblin existe como elemento narrativo confirmado, mas sua modelagem e voz não são necessárias para validar o mundo.

Continuam em aberto: nome do jogo, perspectiva final, estilo de combate, quantidade e identidade dos bosses, aparência do protagonista, comportamento em caso de morte, método de retorno à gruta, proporções finais, variação vertical do labirinto e metas de desempenho mensuráveis. Para o protótipo, escolher soluções mínimas, reversíveis e documentadas.

**Diretriz final ao agente:** começar pela gruta e pelo mundo procedural. Entregar primeiro um ambiente funcional e testável. Preservar as regras centrais do projeto e não substituir o conceito por uma dungeon linear ou um mapa estático.
