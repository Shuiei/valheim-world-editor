<!-- source: 0898a15c -->
# Desenhar um mundo

Pinte o seu próprio mundo num mapa, cada bioma, rio, lago e mar onde você quiser, e veja o mundo que o jogo vai gerar
a partir dele.

**Onde:** página inicial, **Criar** → **Um mundo novo** → **Desenhar um mundo** · **Tecla:** nenhuma ·
**Funciona em:** a página inicial (nenhum mundo precisa estar aberto)

<!-- picture: draw-world.webp: Desenhar um mundo, uma ilha com uma cordilheira, uma Floresta Negra, Planícies, um rio e o ponto inicial -->

Você desenha o mapa mestre: o mundo inteiro visto de cima, com o norte para cima, um pixel equivalendo a cerca de
10 m. O desenho decide a forma da terra e onde fica cada bioma. Todo o resto continua por conta do jogo: as colinas,
rochas e árvores de cada bioma, os rios e lagos que ele acrescenta e onde ele põe o templo inicial, os altares dos
chefes, os comerciantes e as masmorras.

> [!IMPORTANT]
> Um mundo desenhado só funciona com o mod **WorldEditorDrawnWorlds**, no servidor e no jogo de cada jogador: cada jogo gera o
> próprio terreno a partir do desenho. Veja [Jogar um mundo desenhado](#jogar-um-mundo-desenhado).

## Como usar

1. Na página inicial, escolha **Um mundo novo** em **Criar** e depois **Desenhar um mundo**. Um mar vazio é mostrado.
2. Na **Legenda**, escolha um tipo (**Prados** para começar) e arraste no mapa para pintar terra. Ajuste antes o
   **Tamanho** do pincel: grande para continentes, pequeno para rios.
3. Pinte os outros biomas por cima e depois rios, lagos e o mar ao longo das costas.
4. Opcional: escolha **Ponto inicial** e clique onde os jogadores devem chegar, e um [marcador](#marcadores) para o
   altar de um chefe ou um comerciante que você quer em algum lugar.
5. Pressione **Mundo** para ver o mundo que o seu desenho forma, com os lugares onde o jogo vai pôr os locais dele.
   Pressione **Desenho** para pintar de novo.
6. Pressione **Salvar…** para guardar o desenho como imagem PNG.
7. Digite o **Nome** do mundo, escolha onde ele é **Salvo em** e pressione **Criar mundo**. O editor grava o mundo e
   abre o mapa dele.

## Configurações

| Configuração | O que faz |
|---|---|
| **Pincel** | Pinta o tipo escolhido na legenda ao longo do arraste. |
| **Preencher** | Pinta toda a área clicada (toda a parte contínua de um mesmo tipo) com o tipo escolhido. |
| **Ponto inicial** | Põe o ponto inicial onde você clica. Sem ele, o ponto inicial fica no meio do mundo. |
| **Tamanho** | O raio do pincel, de 10 m a 3 km. |
| **Marcadores** | Escolha o altar de um chefe ou um comerciante e clique onde ele vai. Veja [Marcadores](#marcadores). |
| **Remover marcador** | Tira o marcador escolhido do mapa: o jogo volta a posicionar sozinho esse altar ou comerciante. |
| **Legenda** | As únicas cores que um mapa mestre tem: uma por bioma e quatro para a água. O número ao lado de cada uma é a parte dela na terra (no mapa inteiro, para a água). |
| **Novo** | Recomeça num mar vazio. |
| **Abrir…** | Abre um mapa mestre salvo como imagem PNG. |
| **Salvar…** | Salva o desenho como imagem PNG. |
| **Desfazer**, **Refazer** | Desfaz as últimas alterações ou as refaz. |
| **De um mapa de altura…** | Começa um desenho a partir de um mapa de altura. Veja [Começar de um mapa de altura](#começar-de-um-mapa-de-altura). |
| **Nível do mar** | Quão cinza o mapa de altura é na superfície do mar, em porcentagem (preto 0, branco 100). Ajuste antes de abrir um. |
| **Semente** | De onde vêm os detalhes do mundo: relevos, árvores, rochas, qual local cada lugar ocupa. O desenho continua o mesmo. |
| **Desenho**, **Mundo** | Mostra o desenho, para pintar nele, ou o mundo que ele forma. |
| **Nome** | O nome do mundo, como o jogo o lista (também o nome da pasta dele). |
| **Salvo em** | Em qual das pastas de mundos do jogo ele vai, como em [Um mundo novo](new-world.md#configurações). |
| **Criar mundo** | Gera o mundo e abre o mapa dele. Um mundo de mesmo nome que já esteja lá nunca é sobrescrito. |

## A legenda

| Tipo | Cor | O que forma |
|---|---|---|
| Prados | `#92A75C` | Prados |
| Floresta Negra | `#6B743F` | Floresta Negra |
| Pântano | `#A37258` | Pântano: terreno baixo e úmido |
| Montanha | `#E0E0D6` | Montanha, mais alta quanto mais para dentro dela; contrafortes ao redor |
| Planícies | `#E7AB78` | Planícies, quase todas planas |
| Terras Nebulosas | `#333333` | Terras Nebulosas |
| Terras Cinzentas | `#7B2020` | Terras Cinzentas |
| Extremo Norte | `#FFFFFF` | Extremo Norte |
| Rio | `#7CC4F0` | Um canal debaixo d'água, no bioma das margens dele |
| Lago | `#3C8DD6` | Água rasa no interior, no bioma das margens dele |
| Mar | `#1F5FA8` | O mar, raso ao longo da costa |
| Mar profundo | `#0B2A5B` | O mar profundo |
| Ponto inicial | `#FF00FF` | Onde os jogadores chegam (um pixel basta) |

As cores são as cores do mapa do jogo, então um desenho se parece com o mapa dentro do jogo.

## Marcadores

Um marcador põe o altar de um chefe ou um comerciante onde você escolher. O jogo então monta aquele ali, e só aquele:
normalmente ele faz alguns de cada, e com um marcador faz só o que você posicionou. Todo o resto (os outros altares,
os outros comerciantes, as masmorras) o jogo continua posicionando sozinho.

| Marcador | Cor | Bioma dele |
|---|---|---|
| Eikthyr | `#FFFF00` | Prados |
| O Ancião | `#00FF00` | Floresta Negra |
| Bonemass | `#80FF00` | Pântano |
| Moder | `#00FFFF` | Montanha |
| Yagluth | `#FF8000` | Planícies |
| A Rainha | `#8000FF` | Terras Nebulosas |
| Fader | `#FF0000` | Terras Cinzentas |
| Haldor | `#0000FF` | Floresta Negra |
| Hildir | `#FF0080` | Prados |
| A Bruxa do Pântano | `#00FF80` | Pântano |

Escolha um em **Marcadores** e clique no mapa; clique de novo em outro lugar para movê-lo. Numa imagem pintada em
outro programa, um marcador é um ponto da cor dele.

O jogo procura um local a partir do marcador, como procura o templo inicial a partir do ponto inicial, por mais longe
que o marcador esteja do meio do mundo. Ele ainda exige o próprio terreno: o bioma do marcador, uma altura que o lugar
aceite (Moder no alto da Montanha, a Rainha embaixo nas Terras Nebulosas, perto da costa), terreno plano o bastante e
longe da borda do bioma. Onde o terreno sob o marcador não serve, ele procura mais longe, e as
[Verificações](#verificações) dizem até onde ele foi.

![Desenhar um mundo com marcadores para os altares de seis chefes e Haldor, Haldor escolhido em Marcadores](images/draw-world-markers.webp)

*Marcadores numa ilha: cada um é um quadrado da sua cor no mapa, Haldor escolhido para posicionar ou mover.*

![A vista Mundo do mesmo desenho: cada lugar marcado no seu marcador, o altar de Bonemass no único Pântano, longe](images/draw-world-markers-world.webp)

*A vista Mundo dele: cada altar e Haldor onde estão os marcadores. O marcador de Bonemass está fora do bioma dele,
então o jogo pôs o altar no único Pântano, na borda da ilha, e as Verificações dizem a que distância.*

## Desenhar em outro programa

Um mapa mestre é uma imagem PNG quadrada com as cores da legenda. Você pode pintar uma em qualquer programa de desenho
e abri-la aqui:

- Qualquer tamanho quadrado a partir de 256 × 256 pixels funciona: ele é redimensionado para 2048 × 2048 para o mundo
  inteiro, de 20 km de largura. Uma imagem menor é recusada (cada pixel dela valeria mais de 78 m do mundo); o mesmo
  vale para um mapa de altura.
- Cores próximas das da legenda contam como elas, então bordas suaves ou borradas não são problema. Cores longe de
  todas elas são contadas quando você abre a imagem, e cada uma é tomada como a cor mais próxima da legenda.
- Vários pontos iniciais separados: só o primeiro (o mais alto na imagem) é mantido, e as
  [Verificações](#verificações) avisam até você pôr o ponto inicial você mesmo com **Ponto inicial**. O mesmo vale
  para um marcador desenhado em vários lugares.

## Começar de um mapa de altura

Um mapa de altura é uma imagem cinza do mundo inteiro, preto o mais baixo e branco o mais alto, com o norte para cima:
desenhada num programa de desenho, feita com uma ferramenta de terreno ou tirada de um relevo real.
**De um mapa de altura…** transforma uma em desenho:

- As alturas são mantidas: a terra do mundo tem a forma do mapa de altura, e o desenho a mostra em relevo.
- Tudo o que for mais escuro que o **Nível do mar** é mar (mar profundo bem abaixo dele).
- Cada lugar acima dele recebe o bioma que o jogo lhe daria naquela altura, para a semente em **Semente**: montanhas
  onde é alto, depois os Prados, a Floresta Negra, o Pântano, as Planícies e as Terras Nebulosas pela distribuição do
  próprio jogo, as Terras Cinzentas e o Extremo Norte além das bordas deles.

Depois pinte por cima como em qualquer desenho. Um tipo que você pinta ajusta as alturas ao que ele precisa: terra
pintada no mar sobe acima da água, uma montanha sobe até a altura das montanhas, um rio ou lago afunda debaixo d'água.

Terra pintada sobre terreno alto mantém a altura: uma colina do mapa de altura pintada de Prados continua uma colina,
tão alta quanto era. Onde ela é tão alta quanto as montanhas do jogo, o desenho a mostra em vermelho, e as
[Verificações](#verificações) avisam quando ela cobre 100 células ou mais (cerca de um hectare): pinte-a de Montanha
para ter neve e criaturas da Montanha, ou rebaixe-a no mapa de altura.

![Desenhar um mundo com uma colina do mapa de altura pintada de Prados, em vermelho, e as Verificações dizendo que é alta como montanhas](images/draw-world-high-ground.webp)

*Uma colina do mapa de altura pintada de Prados passa da altura das montanhas: o desenho a mostra em vermelho, e as
Verificações dizem quanto dela existe.*

**Salvar…** grava as alturas ao lado da imagem, como `<name>-heights.png` (uma imagem cinza de 16 bits). **Abrir…** as
lê de volta quando estão lá.

## O mundo que ele forma

**Mundo** mostra o mundo como o jogo vai gerá-lo a partir do desenho, com o ponto inicial (vermelho), os altares dos
chefes (roxo) e os pontos dos comerciantes (amarelo). Leva alguns segundos.

O jogo ainda monta os lugares dele pelas próprias regras: cada altar, comerciante e masmorra só vai no seu bioma, numa
altura que aceite, à sua distância do meio do mundo. Quando o altar de um chefe ou um comerciante não tem para onde ir,
o cartão Mundo o nomeia: desenhe mais do bioma dele ou áreas maiores dele. Os lugares aparecem depois que o editor ler
os arquivos do seu Valheim.

## Verificações

As **Verificações** abaixo do cartão Mundo dizem o que não funcionaria, antes de você criar o mundo. As que tratam do
desenho se atualizam enquanto você pinta:

- uma imagem com vários pontos iniciais, ou um marcador em vários lugares (só o primeiro de cada um é mantido);
- o ponto inicial na água, ou fora dos Prados (o jogo só põe o templo inicial nos Prados);
- um bioma não desenhado, com o que o jogo guarda nele (o chefe, o comerciante, o metal, as masmorras dele);
- nenhuma Floresta Negra junto à água: o estanho só aparece nas margens da Floresta Negra;
- um [marcador](#marcadores) na água, ou num bioma diferente do bioma do lugar dele;
- com um mapa de altura, terra fora da Montanha tão alta quanto as montanhas do jogo, de 100 células ou mais (toda ela
  mostrada em vermelho no desenho): ali o bioma continua o que você pintou, sem neve nem criaturas da Montanha.

As que tratam do mundo vêm depois que **Mundo** o montou (alguns segundos a mais):

- um tipo de masmorra que o jogo não monta nenhuma vez, ou monta poucas (menos de um quarto do que ele monta num mundo);
- nenhuma Sunken Crypt (sem ferro), nenhuma vila fuling (sem metal negro);
- um lugar marcado que o jogo pôs a mais de 300 m do marcador, ou em lugar nenhum.

Uma verificação é um aviso, não um bloqueio: você ainda pode criar o mundo.

![A vista Mundo de Desenhar um mundo para uma ilha desenhada sem Terras Cinzentas, com as Verificações: sem Terras Cinzentas, poucas Sunken crypts, sem Charred fortresses](images/draw-world-checks.webp)

*Uma ilha desenhada sem Terras Cinzentas e com um Pântano pequeno: as Verificações nomeiam o bioma que falta, as
Sunken crypts que o jogo monta poucas vezes (1 de 175, então pouco ferro) e as Charred fortresses que ele não monta
nenhuma vez.*

## Jogar um mundo desenhado

O desenho é guardado dentro do arquivo do mundo: copie a pasta do mundo e o desenho vem junto.

1. Instale o **WorldEditorDrawnWorlds** (a pasta `WorldEditorDrawnWorlds` do download do editor (no Mac, ao lado de `ValheimWorldEditor.app` no download descompactado), ou `WorldEditorDrawnWorlds-<version>.zip` na página
   [Releases](https://github.com/Shuiei/valheim-world-editor/releases) do editor) no servidor, ou no seu próprio jogo
   se você hospeda, do mesmo jeito que qualquer mod do BepInEx: `WorldEditorDrawnWorlds.dll` em `BepInEx/plugins`.
2. Todo jogador que entra também o instala. O servidor envia o desenho a eles quando entram.
3. Inicie o mundo. A primeira inicialização demora um pouco mais: o jogo monta os lugares dele, como em qualquer mundo
   novo.

Sem o mod, o jogo recusa o mundo (diz que a versão dele não é compatível) em vez de gerar outro. Um servidor com o mod
recusa jogadores que não o têm.

Depois de criado, um mundo desenhado abre no editor como qualquer outro mundo: remodele, construa nele, edite-o ao
vivo.

## Com o Expand World

Um mundo desenhado também funciona com o [Expand World](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Size/).
O editor lê os mods instalados no seu Valheim ou no perfil do gerenciador de mods, como em [Um mundo novo](new-world.md),
e a vista Mundo mostra o mundo como o jogo com eles o gera, com uma linha abaixo de **Mundo** dizendo o que ele segue.

- **Expand World Size**: o desenho cobre o mundo inteiro, qualquer que seja o tamanho. Com **Stretch world** em 2 e
  **World radius** em 20000, ele forma um mundo de 40 km de largura: cada pixel do desenho vale cerca de 20 m de
  terreno em vez de 10. O ponto inicial é esticado junto com o resto. Um **World radius** maior do que o alcance do
  esticamento (20000 sem esticar) deixa o desenho no meio e mar em volta.
- **Expand World Data**: o desenho escolhe os biomas, não as regras de mundo dele; os arquivos de locais, vegetação e
  outros dele continuam valendo na terra que você desenhou.

Instale os mesmos mods do Expand World e as mesmas configurações no servidor e no jogo de cada jogador, como o Expand
World pede.

![A vista Mundo de Desenhar um mundo para um mundo desenhado sob o Expand World Size, raio 20000 e esticamento 2, com a linha abaixo de Mundo](../images/draw-world-expand-world.webp)

*Sob o Expand World Size (raio 20000, esticamento 2), o desenho forma um mundo duas vezes mais largo; a linha abaixo de
Mundo diz o que o mundo segue.*

## Dicas e limites

- O círculo tracejado é a borda do mundo. Além dela, o jogo afunda tudo no mar, seja lá o que você desenhar ali.
- Desenhe um pouco de mar entre os biomas e a borda do mundo, e ao longo das costas, para que os barcos possam
  chegar até eles.
- O jogo acrescenta os próprios rios e lagos pequenos na terra que você desenha.
- Sair da página não mantém o desenho: use **Salvar…** antes.

## Relacionados

- [Um mundo novo](new-world.md): escolha o mundo de uma semente e crie-o.
- [Áreas e zonas](concepts/areas-and-zones.md): como o jogo constrói o mundo zona por zona.
