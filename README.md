# Campo Minado VR

Campo minado em realidade virtual, feito em Unity com OpenXR. O tabuleiro fica no chão; o jogador anda por cima dele e usa as mãos (controles ou hand tracking) para abrir casas e plantar bandeiras.

## Requisitos

| Item | Versão |
|---|---|
| Unity | **6000.3.10f1** (Unity 6.3) |
| Render pipeline | URP 17.3.0 |
| XR | OpenXR 1.17.1, Meta OpenXR 2.5.1, Android XR OpenXR 1.3.1 |
| Interação | XR Interaction Toolkit 3.5.1, XR Hands 1.8.1, Input System 1.19.0 |
| Alvo | Android (Meta Quest / Android XR) e Standalone (PC VR) |

## Como abrir e rodar

1. Clone o repositório e abra a pasta no Unity Hub com a versão acima.
2. Abra a cena **`Assets/Scenes/BasicScene.unity`** (é a cena que entra no build).
3. Dê Play com o headset conectado (Link/Air Link) ou use o XR Device Simulator.

### Build para o headset

1. `File > Build Profiles` → selecione **Android** → *Switch Platform*.
2. Confirme que `BasicScene` está na lista de cenas.
3. Em `Project Settings > XR Plug-in Management > OpenXR (Android)`, o *Render Mode* está em **Single Pass Instanced**. Veja [Problemas conhecidos](#problemas-conhecidos) sobre o que isso exige dos materiais.
4. *Build And Run* com o headset conectado via USB (modo desenvolvedor ativo).

## Como jogar

| Ação | Como fazer |
|---|---|
| **Abrir casa** | Aponte com a **mão direita** e aperte o gatilho (ou faça a pinça). |
| **Colocar/tirar bandeira** | Aponte com a **mão esquerda** e aperte o gatilho (ou faça a pinça). |
| **Andar** | Estique as **duas mãos para frente** e segure. Recolha as mãos para parar. |

- A primeira casa aberta (e as vizinhas) nunca tem mina.
- O texto atrás do tabuleiro mostra quantas minas faltam, e avisa vitória ou derrota.
- A partida reinicia sozinha alguns segundos depois de ganhar ou perder.

## Estrutura do projeto

```
Assets/
├── CampoMinado/
│   ├── Editor/
│   │   └── MinesweeperGridEditor.cs   # Botões "Gerar Grid" / "Limpar Grid" no Inspector
│   ├── Materials/                     # TileBlack, TileLight, TileDark, GridLine, Ground (URP Lit)
│   └── Scripts/
│       ├── MinesweeperGrid.cs         # Gera o tabuleiro e converte raio → célula
│       ├── MinesweeperGame.cs         # Regras: minas, cascata, bandeiras, vitória/derrota, HUD
│       ├── MinesweeperCell.cs         # Estado e visual de uma célula
│       ├── MinesweeperFlag.cs         # Bandeira plantada numa célula
│       ├── MinesweeperBomb.cs         # Bomba (esboço, para prefab opcional)
│       ├── MinesweeperPlayerInput.cs  # Configura o XR Origin: gesto de andar + ponteiros
│       └── MinesweeperHandPointer.cs  # Raio de cada mão, hover, clique e haptics
├── Scenes/BasicScene.unity            # Cena principal
└── VRTemplateAssets/, Samples/, XR/   # Template VR da Unity e configurações de XR
```

## Arquitetura

```
CampoMinado (GameObject)
├── MinesweeperGrid  ── cria ──▶ GridRoot ─▶ Cell_x_y (MinesweeperCell) ...
└── MinesweeperGame  ── no Start ──▶ adiciona MinesweeperPlayerInput no XR Origin
                                        └─▶ cria 2 × MinesweeperHandPointer
```

Fluxo de uma jogada:

1. `MinesweeperHandPointer` lança um raio da mão e chama `MinesweeperGrid.TryGetCellAt(ray)`. O cálculo é feito no plano do topo das células, sem física, então o raio não bate no próprio jogador.
2. No clique, chama `cell.Reveal()` (mão direita) ou `cell.ToggleFlag()` (mão esquerda).
3. A célula repassa o pedido ao `MinesweeperGame` (`RequestReveal` / `RequestToggleFlag`), que aplica as regras.
4. O jogo chama de volta os métodos visuais da célula: `MarkRevealed`, `SetFlagged`, `ShowMine`, `ResetCell`.

Detalhes que vale saber antes de mexer:

- **Minas são sorteadas só na primeira revelação** (`PlaceMines`), para garantir o início seguro.
- **A cascata usa fila** (`FloodReveal`), não recursão, para não estourar a pilha em grids grandes.
- **As células têm escala não uniforme** (ex.: `0.6 × 0.02 × 0.6`). Por isso bandeira, mina e número são filhos do `GridRoot` (escala 1), e não da célula, senão ficariam achatados.

## Configuração no Inspector

### `MinesweeperGrid`

| Campo | Descrição |
|---|---|
| `width`, `height` | Número de colunas e linhas. |
| `cellSize` | Lado de cada célula, em metros. |
| `lineWidth` | Vão entre células (onde aparece a linha cinza). |
| `tileThickness` | Espessura das placas. |
| `tileMaterial`, `lineMaterial` | Materiais das células e da laje das linhas. Criados automaticamente ao clicar em **Gerar Grid**. |
| `buildOnStart` | Gera a grid no Play se ela não existir na cena. |

Depois de mudar dimensões, clique em **Gerar Grid** e salve a cena.

### `MinesweeperGame`

| Campo | Descrição |
|---|---|
| `mineCount` | Quantidade de minas (limitada ao tamanho da grid). |
| `safeFirstReveal` | Protege a primeira casa e as vizinhas. |
| `autoRestartDelay` | Segundos até reiniciar após o fim (0 = não reinicia). |
| `revealedMaterial` / `revealedAltMaterial` | Materiais da casa aberta (o alternativo forma o xadrez). |
| `explodedMaterial` | Casa da mina que explodiu. Vazio = vermelho criado em runtime. |
| `markerBaseMaterial` | Material **URP** usado como base para bandeira e mina criadas em runtime. Vazio = copia `revealedMaterial` ou o material das células. |
| `numberFontSize`, `numberColors` | Tamanho e cores dos números (1 a 8). |
| `flagPrefab` | Prefab com `MinesweeperFlag`. Vazio = bandeira simples (mastro + pano) montada em runtime. |
| `statusText` | Texto de status. Vazio = criado atrás da grid. |

Eventos disponíveis: `onGameStarted`, `onGameWon`, `onGameLost`, `onMinesRemainingChanged(int)`.

### `MinesweeperPlayerInput`

Adicionado automaticamente ao XR Origin no Play. Desliga os interactors e providers de locomoção do template que o jogo não usa e controla o `ContinuousMoveProvider` pelo gesto.

| Campo | Descrição |
|---|---|
| `startReach` / `stopReach` | Distância das mãos à frente da cabeça para começar/parar de andar (histerese). |
| `startHoldSeconds` | Tempo segurando o gesto antes de andar. |
| `walkSpeed` | Velocidade de caminhada (m/s). |

## Problemas conhecidos

### Bandeira e mina duplicadas em cada olho / fora do lugar (corrigido)

**Sintoma:** no headset, a bandeira aparecia duas vezes em cada olho e longe da casa; a mina aparecia muito bugada em cima das casas. No editor parecia normal.

**Causa:** sem `flagPrefab`, a bandeira e a mina são montadas com `GameObject.CreatePrimitive`, que usa o material padrão do primitivo. No build esse material não é do URP e cai no shader de erro, que **não suporta Single Pass Instanced**. Nesse modo os dois olhos são desenhados numa passada só; um shader sem suporte usa a matriz do olho errado e o objeto sai duplicado e deslocado.

**Correção:** `MinesweeperGame.GetTintedMaterial(Color)` cria os materiais copiando um material URP que já está no projeto (`markerBaseMaterial` → `revealedMaterial` → material das células). Os materiais são cacheados por cor e compartilhados por todas as bandeiras/minas.

**Regra geral para o projeto:** todo objeto que aparece no headset precisa de um material com shader compatível com URP e com Single Pass Instanced (URP Lit/Unlit, Shader Graph, TMP). Ao criar objetos em runtime, **nunca confie no material padrão** do `CreatePrimitive`; atribua um material URP explicitamente. Se aparecer algo rosa ou duplicado só no headset, o primeiro suspeito é o shader.


