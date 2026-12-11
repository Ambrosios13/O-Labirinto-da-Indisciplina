# The Labyrinth of Indiscipline

Protótipo do mundo: gruta central fixa e labirinto procedural de 73 × 73 células que se
reorganiza quando um boss é derrotado. A visão completa está em [PROJECT_CONTEXT.md](PROJECT_CONTEXT.md).

## Jogar com um clique

Baixe o projeto, abra a pasta `JOGO-PRONTO` e dê dois cliques em `JOGAR.cmd` (Windows 64 bits).
Não precisa instalar Godot nem .NET.

## Jogar

Dê dois cliques em `jogar.cmd`. Para repetir um mapa específico:

```powershell
.\jogar.cmd -- --seed 1234
```

| Controle | Ação |
|---|---|
| WASD / setas, mouse | andar (relativo à câmera) e girar a câmera |
| Shift | correr |
| Clique esquerdo | golpe leve; clique em sequência para o combo de 3 |
| Segurar o clique | golpe forte |
| Botão direito | bloquear; apertado no instante do ataque inimigo, apara: tempo lento, faíscas e o inimigo fica exposto |
| Espaço | rolar na direção andada (invulnerável no começo, encadeia no fim da rolada; apertado cedo, fica guardado); parado, um passo rápido para trás. Clique durante a rolada: golpe ao levantar |
| E | abrir baú |
| Q / R / F | curativo (cura 45) / elixir de fôlego (30 s de stamina rápida) / pedra de amolar (45 s de dano +35%) |
| M | mapa grande (o minimapa fica sempre no canto) |
| K | simular a derrota do boss da arena mais próxima |
| F3 | seed, célula, FPS e tempos de geração |
| Esc | soltar o mouse (clique para voltar) |

O mapa começa todo preto e se preenche com o caminho percorrido (salas aparecem inteiras; corredores vizinhos,
apagados). A cada boss derrotado o labirinto muda, novos inimigos surgem e o mapa escurece de novo.

Metade dos becos sem saída tem um **baú** (curativos são o item mais comum). Todo boss derrotado deixa um baú
com dois curativos. O jogo começa com 2 curativos.

## Regras da partida

1. Derrotar 4 bosses, em qualquer ordem. O 4º deixa a **Espada do Discernimento**.
2. Com a espada, surgem 3 bosses finais. É preciso derrotar **os três** para vencer. Sem a espada não há vitória.
3. Os bosses têm dificuldade alta e comparável. O orçamento comum está em `game/scripts/progression/Bosses.cs`.

Cada boss tem um jeito próprio de atacar. Todos ficam furiosos abaixo da metade da vida.

| Boss | Natureza do ataque |
|---|---|
| O Carcereiro (a Raiva) | corpo a corpo pesado: só o empurrão pode ser aparado; a investida que bate num pilar o atordoa |
| O Adiador (a Procrastinação) | atrasado: marca o chão (onde você está e onde vai estar) e as marcas explodem depois; foge quando você chega perto |
| As Máscaras (a Distração) | engano: cria cópias falsas que também atiram (somem com um golpe), leque de máscaras e estocada em linha |
| O Devorador (a Gula) | sucção: inala e puxa você para a boca da barriga; cospe ácido que vira poça lenta; barrigada em volta |
| O Dorminhoco (a Preguiça, final) | ondas: o ronco solta anéis (atravesse rolando), bocejo que deixa lento, rola pela arena; cochila e fica exposto |
| O Espelho (a Vaidade, final) | reflexo: enquanto brilha, devolve seus golpes; feixe de luz que varre, anel de estilhaços |
| O Colecionador (a Ganância, final) | cobrança: chuva de moedas, chama esqueletos cobradores, gira o saco; a garra rouba um curativo |

Código em `game/scripts/bosses/` (base comum em `Boss.cs`, perigos em `BossHazards.cs`); números em
`game/scripts/progression/Bosses.cs`; modelos em `asset-studio/generators/bosses.js`.

## O goblin

Ele fala quando você desperta e acompanha a exploração e as lutas. É imortal e não interfere: não tem
vida nem colisão, não ataca e os inimigos o ignoram. Dá dicas sobre inimigos, cada boss e a espada.
Explora por conta própria: corre na frente, entra em corredores laterais e aponta baús que vê.

Anda de vários jeitos (saltitando, marchando, pé ante pé, cambaleando, correndo), passeia, senta, dança
e se encolhe nas lutas. Tem mais de 150 falas e velhas canções do labirinto; aperte **T** para conversar.
Falas em `game/scripts/companion/GoblinLines.cs`; comportamento em `game/scripts/Goblin.cs`;
modelo em `asset-studio/generators/companion.js`.

## Combate

- Câmera em terceira pessoa, sobre o ombro; encostado na parede, ela se aproxima e o herói some para não tapar a visão.
- O **Rastejante** anda sozinho ou em dupla e sempre avisa antes de atacar: olhos acesos e braços erguidos.
- **Esqueletos** vêm em hordas de 3 a 5: frágeis e lentos, mas erguem a espada e golpeiam de cima.
- Até 3 inimigos atacam ao mesmo tempo; os outros cercam.
- **Parry**: um golpe aparado desequilibra o inimigo; o golpe seguinte é crítico (2,5×).
- Golpes, bloqueio e rolamento gastam fôlego (barra verde).
- Ao morrer, o jogador volta à gruta com o mesmo labirinto; os inimigos renascem.
- Nenhum inimigo entra na gruta.
- Números em `game/scripts/combat/CombatRules.cs` (jogador) e em `EnemyKind`, no topo de `game/scripts/Enemy.cs`.

Para abrir no editor: Godot 4.7 .NET → Importar → `game/project.godot`.

## Testar

Lógica do labirinto (sem abrir o Godot), com 100 seeds por padrão:

```powershell
dotnet run -c Release --project tests/MazeTests -- 200
```

Integração dentro do Godot: o jogador anda com física até cada arena, derrota os 4 bosses e confere
cada regeneração. Compile antes (`dotnet build game/Labirinto.sln`).

```powershell
.\godot.cmd --headless --fixed-fps 60 --path game -- --smoke-test --seed 1
```

Capturas de tela da gruta, corredor, arena e mapa:

```powershell
.\godot.cmd --path game -- --screenshots --seed 1
```

## Refazer os modelos 3D

Os GLB em `game/assets/models` são gerados por código Three.js. Não edite os arquivos GLB à mão.

```powershell
npm --prefix asset-studio install
```

```powershell
npm --prefix asset-studio run build
```

## Estrutura

| Caminho | Responsabilidade |
|---|---|
| `asset-studio/generators` | geometria da gruta, arena, portal, luminária e módulos de corredor |
| `game/scripts/maze` | layout, gerador e validador, em C# puro |
| `game/scripts/MazeBuilder.cs` | transforma o layout em cena e colisões, em blocos de 6 × 6 células |
| `game/scripts/WorldManager.cs` | camada persistente, transição e regeneração |
| `game/scripts/PlayerCombat.cs`, `Enemy.cs`, `EnemyDirector.cs` | combate e inimigos |
| `game/shaders` | pedra pintada, contorno de tinta e filtro de tela |
| `game/scripts/GameState.cs` | bosses derrotados e seeds, só em memória |

## Desempenho

```powershell
.\godot.cmd --path game --resolution 1920x1080 -- --benchmark --seed 1
```

Mede vistas fixas (gruta, os 4 corredores retos mais longos, arena e uma horda): média e p95 do tempo de quadro, GPU, draw calls.
Resultado também em `user://benchmark.txt`. Paredes de corredor e de sala geram oclusores (`MazeBuilder`), e o LOD vale à distância.

## Decisões provisórias (fáceis de mudar)

- Câmera em terceira pessoa (distância e ombro no topo de `game/scripts/Player.cs`).
- Nomes e temas dos bosses (vícios de indisciplina) são proposta, fáceis de trocar.
- Retorno à gruta por teletransporte com escurecimento de tela.
- Mapa plano, sem variação vertical. Sem pulo.
- Frequência de becos e circuitos em `MazeConfig` (`DeadEndBraid`, `ExtraConnectionChance`).

## Limitações conhecidas

- Largura, altura e frequências são configuráveis em `MazeConfig`. As medidas físicas (célula de 10 m,
  corredor de 5 m, arena de 70 m) também estão nos geradores de modelos e no `MazeBuilder`:
  mudar a escala exige alterar os três e refazer os GLB.
- Há um só tipo de inimigo comum e um boss pronto. Inimigos medianos, dungeons e os outros 6 bosses ainda não existem.
- Não há inventário nem saves. O final é só uma tela de vitória, e as falas do goblin são provisórias.
- Arte ainda é de primeira passada: pouca variação entre corredores (2 variantes por módulo).

## Gerar o executável

Requer os *export templates* .NET do Godot 4.7.2. A pasta inteira `build\LabirintoDaIndisciplina` é o jogo.

```powershell
.\godot.cmd --headless --path game --export-release Windows ..\build\LabirintoDaIndisciplina\LabirintoDaIndisciplina.exe
```
