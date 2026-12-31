<!-- source: 0898a15c -->
# Dibujar un mundo

Pinta tu propio mundo en un mapa, cada bioma, río, lago y mar donde lo quieras, y mira el mundo que el juego creará a
partir de él.

**Dónde:** página de inicio, **Crear** → **Un mundo nuevo** → **Dibujar un mundo** · **Tecla:** ninguna ·
**Funciona en:** la página de inicio (no hace falta tener ningún mundo abierto)

<!-- picture: draw-world.webp: Dibujar un mundo, una isla con una cordillera, una Selva Negra, Llanuras, un río y el punto de inicio -->

Dibujas el mapa maestro: todo el mundo visto desde arriba, el norte arriba, un píxel son unos 10 m. El dibujo decide la
forma de la tierra y dónde está cada bioma. Todo lo demás sigue siendo del juego: las colinas, rocas y árboles de cada
bioma, los ríos y lagos que añade, y dónde pone el templo de inicio, los altares de los jefes, los comerciantes y las
mazmorras.

> [!IMPORTANT]
> Un mundo dibujado solo se juega con el mod **WorldEditorDrawnWorlds**, en el servidor y en el juego de cada jugador: cada juego
> crea su propio terreno a partir del dibujo. Consulta [Jugar un mundo dibujado](#jugar-un-mundo-dibujado).

## Úsalo

1. En la página de inicio, elige **Un mundo nuevo** en **Crear** y luego **Dibujar un mundo**. Se muestra un mar vacío.
2. En la **Leyenda**, elige un tipo (**Praderas** para empezar) y arrastra sobre el mapa para pintar tierra. Ajusta
   antes el **Tamaño** del pincel: grande para continentes, pequeño para ríos.
3. Pinta los demás biomas encima, luego ríos, lagos y el mar a lo largo de las costas.
4. Opcional: elige **Punto de inicio** y haz clic donde deban llegar los jugadores, y un [marcador](#marcadores) para
   el altar de un jefe o un comerciante que quieras en algún sitio.
5. Pulsa **Mundo** para ver el mundo que crea tu dibujo, con dónde pondrá el juego sus lugares. Pulsa **Dibujo** para
   volver a pintar.
6. Pulsa **Guardar…** para conservar el dibujo como imagen PNG.
7. Escribe el **Nombre** del mundo, elige dónde queda **Guardado en** y pulsa **Crear mundo**. El editor escribe el
   mundo y abre su mapa.

## Ajustes

| Ajuste | Qué hace |
|---|---|
| **Pincel** | Pinta el tipo elegido en la leyenda a lo largo de tu arrastre. |
| **Rellenar** | Pinta toda la zona en la que haces clic (toda la de un mismo tipo, contigua) con el tipo elegido. |
| **Punto de inicio** | Pone el inicio donde haces clic. Sin él, el inicio está en el centro del mundo. |
| **Tamaño** | El radio del pincel, de 10 m a 3 km. |
| **Marcadores** | Elige el altar de un jefe o un comerciante y haz clic donde va. Consulta [Marcadores](#marcadores). |
| **Quitar marcador** | Quita del mapa el marcador elegido: el juego vuelve a colocar por sí mismo ese altar o comerciante. |
| **Leyenda** | Los únicos colores que tiene un mapa maestro: uno por bioma y cuatro para el agua. El número junto a cada uno es su parte de la tierra (de todo el mapa para el agua). |
| **Nuevo** | Empieza de nuevo sobre un mar vacío. |
| **Abrir…** | Abre un mapa maestro guardado como imagen PNG. |
| **Guardar…** | Guarda el dibujo como imagen PNG. |
| **Deshacer**, **Rehacer** | Deshace los últimos cambios, o los vuelve a hacer. |
| **Desde un mapa de alturas…** | Empieza un dibujo desde un mapa de alturas. Consulta [Empezar desde un mapa de alturas](#empezar-desde-un-mapa-de-alturas). |
| **Nivel del mar** | Qué tono de gris tiene el mapa de alturas en la superficie del mar, en porcentaje (negro 0, blanco 100). Ajústalo antes de abrir uno. |
| **Semilla** | De dónde salen los detalles del mundo: relieves, árboles, rocas, qué sitio ocupa cada lugar. El dibujo sigue igual. |
| **Dibujo**, **Mundo** | Muestra el dibujo para pintar en él, o el mundo que crea. |
| **Nombre** | El nombre del mundo, como lo lista el juego (también el nombre de su carpeta). |
| **Guardado en** | En cuál de las carpetas de mundos del juego va, como en [Un mundo nuevo](new-world.md#ajustes). |
| **Crear mundo** | Crea el mundo y abre su mapa. Nunca se sobrescribe un mundo con el mismo nombre que ya exista. |

## La leyenda

| Tipo | Color | Qué crea |
|---|---|---|
| Praderas | `#92A75C` | Praderas |
| Selva Negra | `#6B743F` | Selva Negra |
| Pantano | `#A37258` | Pantano: terreno bajo y húmedo |
| Montaña | `#E0E0D6` | Montaña, más alta cuanto más adentro; colinas a su alrededor |
| Llanuras | `#E7AB78` | Llanuras, casi todas planas |
| Tierras de niebla | `#333333` | Tierras de niebla |
| Tierras de ceniza | `#7B2020` | Tierras de ceniza |
| Extremo Norte | `#FFFFFF` | Extremo Norte |
| Río | `#7CC4F0` | Un cauce bajo el agua, en el bioma de sus orillas |
| Lago | `#3C8DD6` | Agua poco profunda tierra adentro, en el bioma de sus orillas |
| Mar | `#1F5FA8` | El mar, poco profundo a lo largo de la costa |
| Mar profundo | `#0B2A5B` | El mar profundo |
| Punto de inicio | `#FF00FF` | Donde llegan los jugadores (basta un píxel) |

Los colores son los del mapa del juego, así que un dibujo se parece al mapa del juego.

## Marcadores

Un marcador pone el altar de un jefe o un comerciante donde elijas. El juego traza entonces ese allí, y solo ese:
normalmente crea unos cuantos de cada uno, y con un marcador crea solo el que colocaste. Todo lo demás (los otros
altares, los otros comerciantes, las mazmorras) lo sigue colocando el juego.

| Marcador | Color | Su bioma |
|---|---|---|
| Eikthyr | `#FFFF00` | Praderas |
| El Anciano | `#00FF00` | Selva Negra |
| Bonemass | `#80FF00` | Pantano |
| Moder | `#00FFFF` | Montaña |
| Yagluth | `#FF8000` | Llanuras |
| La Reina | `#8000FF` | Tierras de niebla |
| Fader | `#FF0000` | Tierras de ceniza |
| Haldor | `#0000FF` | Selva Negra |
| Hildir | `#FF0080` | Praderas |
| La Bruja del pantano | `#00FF80` | Pantano |

Elige uno en **Marcadores** y haz clic en el mapa; vuelve a hacer clic en otro sitio para moverlo. En una imagen
pintada en otro programa, un marcador es un punto de su color.

El juego busca un sitio desde el marcador hacia fuera, como busca el templo de inicio desde el punto de inicio, por
lejos que esté el marcador del centro del mundo. Sigue pidiendo su propio terreno: el bioma del marcador, una altura que
el lugar acepte (Moder en lo alto de la Montaña, la Reina en lo bajo de las Tierras de niebla, cerca de la costa), un
terreno bastante llano y lejos del borde del bioma. Donde el terreno bajo el marcador no sirve, busca más lejos, y las
[Comprobaciones](#comprobaciones) dicen hasta dónde fue.

![Dibujar un mundo con marcadores para los altares de seis jefes y Haldor, Haldor elegido en Marcadores](images/draw-world-markers.webp)

*Marcadores en una isla: cada uno es un cuadrado de su color en el mapa, Haldor elegido para colocarlo o moverlo.*

![La vista Mundo del mismo dibujo: cada lugar marcado en su marcador, el altar de Bonemass en el único Pantano, lejos](images/draw-world-markers-world.webp)

*Su vista Mundo: cada altar y Haldor donde están sus marcadores. El marcador de Bonemass está fuera de su bioma, así que
el juego puso su altar en el único Pantano, en el borde de la isla, y las Comprobaciones dicen a qué distancia.*

## Dibujar en otro programa

Un mapa maestro es una imagen PNG cuadrada con los colores de la leyenda. Puedes pintar uno en cualquier programa de
dibujo y abrirlo aquí:

- Sirve cualquier tamaño cuadrado desde 256 × 256 píxeles: se escala a 2048 × 2048 para todo el mundo, 20 km de lado.
  Una imagen más pequeña se rechaza (cada uno de sus píxeles sería más de 78 m del mundo); lo mismo para un mapa de
  alturas.
- Los colores cercanos a los de la leyenda cuentan como ellos, así que los bordes suaves o difuminados no son problema.
  Los colores lejanos de todos ellos se cuentan al abrir la imagen, y cada uno se toma como el color más cercano de la
  leyenda.
- Varios puntos de inicio separados: solo se conserva el primero (el más alto en la imagen), y las
  [Comprobaciones](#comprobaciones) lo dicen hasta que pongas tú el inicio con **Punto de inicio**. Lo mismo para un
  marcador dibujado en varios sitios.

## Empezar desde un mapa de alturas

Un mapa de alturas es una imagen gris de todo el mundo, negro lo más bajo y blanco lo más alto, el norte arriba:
dibujada en un programa de dibujo, hecha con una herramienta de terreno o tomada de tierras reales. **Desde un mapa de
alturas…** la convierte en un dibujo:

- Se conservan las alturas: la tierra del mundo tiene la forma del mapa de alturas, y el dibujo la muestra en relieve.
- Todo lo más oscuro que el **Nivel del mar** es mar (mar profundo bastante por debajo).
- Cada lugar por encima recibe el bioma que le daría el juego a esa altura, para la semilla de **Semilla**: montañas
  donde es alto, luego las Praderas, la Selva Negra, el Pantano, las Llanuras y las Tierras de niebla según la
  disposición propia del juego, las Tierras de ceniza y el Extremo Norte más allá de sus bordes.

Luego pinta encima como en cualquier dibujo. Un tipo que pintas ajusta las alturas a lo que necesita: la tierra pintada
en el mar se eleva sobre el agua, una montaña sube a la altura de las montañas, un río o un lago se hunde bajo el agua.

La tierra pintada sobre terreno alto conserva su altura: una colina del mapa de alturas pintada de Praderas sigue siendo
una colina, tan alta como era. Donde es tan alta como las montañas del juego, el dibujo la muestra en rojo, y las
[Comprobaciones](#comprobaciones) lo dicen cuando cubre 100 celdas o más (alrededor de una hectárea): píntala de
Montaña para tener nieve y criaturas de la Montaña, o bájala en el mapa de alturas.

![Dibujar un mundo con una colina del mapa de alturas pintada de Praderas, en rojo, y las Comprobaciones diciendo que es tan alta como las montañas](images/draw-world-high-ground.webp)

*Una colina del mapa de alturas pintada de Praderas supera la altura de las montañas: el dibujo la muestra en rojo, y
las Comprobaciones dicen cuánto hay.*

**Guardar…** escribe las alturas junto a la imagen, como `<name>-heights.png` (una imagen gris de 16 bits). **Abrir…**
las vuelve a leer cuando están ahí.

## El mundo que crea

**Mundo** muestra el mundo tal como lo creará el juego a partir del dibujo, con el inicio (rojo), los altares de los
jefes (morado) y los lugares de los comerciantes (amarillo). Tarda unos segundos.

El juego sigue trazando sus lugares con sus propias reglas: cada altar, comerciante y mazmorra solo va en su bioma, a
una altura que acepte, a su distancia del centro del mundo. Cuando el altar de un jefe o un comerciante no tiene dónde
ir, la tarjeta Mundo lo nombra: dibuja más de su bioma, o zonas más grandes de él. Los lugares se muestran cuando el
editor ha leído los archivos de tu Valheim.

## Comprobaciones

Las **Comprobaciones** bajo la tarjeta Mundo dicen qué no funcionaría, antes de crear el mundo. Las del dibujo se
actualizan mientras pintas:

- una imagen con varios puntos de inicio, o un marcador en varios sitios (solo se conserva el primero de cada uno);
- el punto de inicio en el agua, o fuera de las Praderas (el juego solo pone el templo de inicio en las Praderas);
- un bioma sin dibujar, con lo que el juego guarda allí (su jefe, su comerciante, su metal, sus mazmorras);
- ninguna Selva Negra junto al agua: el estaño solo crece en las orillas de la Selva Negra;
- un [marcador](#marcadores) en el agua, o en otro bioma que el de su lugar;
- con un mapa de alturas, tierra fuera de la Montaña tan alta como las montañas del juego, de 100 celdas o más (toda
  ella en rojo en el dibujo): allí el bioma sigue siendo el que pintaste, sin nieve ni criaturas de la Montaña.

Las del mundo llegan cuando **Mundo** lo ha trazado (unos segundos más):

- un tipo de mazmorra del que el juego no traza ninguna, o pocas (menos de una cuarta parte de lo que traza en un
  mundo);
- sin Criptas hundidas (sin hierro), sin aldeas fuling (sin metal negro);
- un lugar marcado que el juego puso a más de 300 m de su marcador, o en ninguna parte.

Una comprobación es un aviso, no un bloqueo: puedes crear el mundo igualmente.

![Vista Mundo de una isla sin Tierras de ceniza y sus Comprobaciones: sin Tierras de ceniza, pocas Criptas hundidas, sin Fortalezas carbonizadas](images/draw-world-checks.webp)

*Una isla dibujada sin Tierras de ceniza y con un Pantano pequeño: las Comprobaciones nombran el bioma que falta, las
Criptas hundidas de las que el juego traza pocas (1 de 175, así que poco hierro) y las Fortalezas carbonizadas de las
que no traza ninguna.*

## Jugar un mundo dibujado

El dibujo se guarda dentro del archivo del mundo: copia la carpeta del mundo y el dibujo va con ella.

1. Instala **WorldEditorDrawnWorlds** (la carpeta `WorldEditorDrawnWorlds` de la descarga del editor (en Mac, junto a `ValheimWorldEditor.app` en la descarga descomprimida), o `WorldEditorDrawnWorlds-<version>.zip` en la página
   [Releases](https://github.com/Shuiei/valheim-world-editor/releases) del editor) en el servidor, o en tu propio juego
   si alojas la partida, igual que cualquier mod de BepInEx: `WorldEditorDrawnWorlds.dll` en `BepInEx/plugins`.
2. Cada jugador que se une también lo instala. El servidor les envía el dibujo al unirse.
3. Inicia el mundo. El primer inicio tarda un poco más: el juego traza sus lugares, como en cualquier mundo nuevo.

Sin el mod, el juego rechaza el mundo (dice que su versión no es compatible) en lugar de crear uno distinto. Un servidor
con el mod rechaza a los jugadores que no lo tienen.

Una vez creado, un mundo dibujado se abre en el editor como cualquier otro mundo: remodélalo, construye en él, edítalo
en vivo.

## Con Expand World

Un mundo dibujado también se juega con [Expand World](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Size/).
El editor lee los mods instalados en tu Valheim o en el perfil de tu gestor de mods, como en
[Un mundo nuevo](new-world.md), y la vista Mundo muestra el mundo como lo crea el juego con ellos, con una línea bajo
**Mundo** que dice qué sigue.

- **Expand World Size**: el dibujo cubre todo el mundo, por grande que sea. Con **Stretch world** en 2 y **World
  radius** en 20000, crea un mundo de 40 km de ancho: cada píxel del dibujo son unos 20 m de terreno en lugar de 10. El
  punto de inicio se estira con el resto. Un **World radius** mayor de lo que alcanza el estiramiento (20000 sin
  estirar) deja el dibujo en el centro y mar a su alrededor.
- **Expand World Data**: el dibujo elige los biomas, no sus reglas del mundo; sus archivos de ubicaciones, vegetación y
  demás siguen aplicándose en la tierra que dibujaste.

Instala los mismos mods de Expand World y los mismos ajustes en el servidor y en el juego de cada jugador, como pide
Expand World.

![La vista Mundo de Dibujar un mundo de un mundo dibujado con Expand World Size, radio 20000 y estiramiento 2, con su línea bajo Mundo](../images/draw-world-expand-world.webp)

*Con Expand World Size (radio 20000, estiramiento 2) el dibujo crea un mundo el doble de ancho; la línea bajo Mundo dice
qué sigue el mundo.*

## Consejos y límites

- El círculo discontinuo es el borde del mundo. Más allá, el juego hunde todo en el mar, dibujes lo que dibujes allí.
- Dibuja algo de mar entre los biomas y el borde del mundo, y a lo largo de las costas, para que los barcos puedan
  llegar.
- El juego añade sus propios ríos y lagos pequeños en la tierra que dibujas.
- Salir de la página no conserva el dibujo: pulsa antes **Guardar…**.

## Relacionado

- [Un mundo nuevo](new-world.md): elige el mundo de una semilla y créalo.
- [Áreas y zonas](concepts/areas-and-zones.md): cómo construye el juego el mundo zona por zona.
