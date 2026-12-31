<!-- source: 0898a15c -->
# Dessiner un monde

Peignez votre propre monde sur une carte, chaque biome, rivière, lac et mer là où vous le voulez, et voyez le monde que
le jeu en fera.

**Où :** page d'accueil, **Création** → **Un nouveau monde** → **Dessiner un monde** · **Touche :** aucune ·
**Fonctionne dans :** la page d'accueil (aucun monde n'a besoin d'être ouvert)

<!-- picture: draw-world.webp: Dessiner un monde, une île avec une chaîne de montagnes, une Forêt noire, des Plaines, une rivière et le point de départ -->

Vous dessinez la carte maîtresse : le monde entier vu de dessus, le nord en haut, un pixel faisant environ 10 m. Le
dessin décide de la forme des terres et de l'emplacement de chaque biome. Tout le reste reste l'affaire du jeu : les
collines, rochers et arbres de chaque biome, les rivières et lacs qu'il ajoute, et l'endroit où il met le temple de
départ, les autels des boss, les marchands et les donjons.

> [!IMPORTANT]
> Un monde dessiné ne se joue qu'avec le mod **WorldEditorDrawnWorlds**, sur le serveur et dans le jeu de chaque joueur : chaque
> jeu crée son propre terrain à partir du dessin. Voir [Jouer un monde dessiné](#jouer-un-monde-dessiné).

## L'utiliser

1. Sur la page d'accueil, choisissez **Un nouveau monde** sous **Création**, puis **Dessiner un monde**. Une mer vide
   s'affiche.
2. Dans la **Légende**, choisissez un type (**Prairies** pour commencer), puis faites glisser sur la carte pour peindre
   des terres. Réglez d'abord la **Taille** du pinceau : grande pour les continents, petite pour les rivières.
3. Peignez les autres biomes par-dessus, puis les rivières, les lacs et la mer le long des côtes.
4. Facultatif : choisissez **Point de départ** et cliquez là où les joueurs doivent arriver, et un [repère](#repères)
   pour l'autel d'un boss ou un marchand que vous voulez à un endroit précis.
5. Appuyez sur **Monde** pour voir le monde que donne votre dessin, avec l'endroit où le jeu mettra ses lieux. Appuyez
   sur **Dessin** pour peindre de nouveau.
6. Appuyez sur **Enregistrer…** pour garder le dessin en image PNG.
7. Tapez le **Nom** du monde, choisissez où il est **Enregistré dans**, et appuyez sur **Créer le monde**. L'éditeur
   écrit le monde et ouvre sa carte.

## Réglages

| Réglage | Ce qu'il fait |
|---|---|
| **Pinceau** | Peint le type choisi dans la légende le long de votre glissé. |
| **Remplir** | Peint toute la zone cliquée (toute la zone d'un même type, d'un seul tenant) avec le type choisi. |
| **Point de départ** | Met le départ là où vous cliquez. Sans lui, le départ est au milieu du monde. |
| **Taille** | Le rayon du pinceau, de 10 m à 3 km. |
| **Repères** | Choisissez l'autel d'un boss ou un marchand, puis cliquez où il va. Voir [Repères](#repères). |
| **Retirer le repère** | Retire de la carte le repère choisi : le jeu place de nouveau lui-même cet autel ou ce marchand. |
| **Légende** | Les seules couleurs d'une carte maîtresse : une par biome, et quatre pour l'eau. Le nombre à côté de chacune est sa part des terres (de toute la carte pour l'eau). |
| **Nouveau** | Recommence sur une mer vide. |
| **Ouvrir…** | Ouvre une carte maîtresse enregistrée en image PNG. |
| **Enregistrer…** | Enregistre le dessin en image PNG. |
| **Défaire**, **Rétablir** | Annule les dernières modifications, ou les refait. |
| **Depuis une carte des hauteurs…** | Commence un dessin à partir d'une carte des hauteurs. Voir [Partir d'une carte des hauteurs](#partir-dune-carte-des-hauteurs). |
| **Niveau de la mer** | Le niveau de gris de la carte des hauteurs à la surface de la mer, en pourcentage (noir 0, blanc 100). Réglez-le avant d'en ouvrir une. |
| **Graine** | D'où viennent les petits détails du monde : bosses, arbres, rochers, l'emplacement pris par chaque lieu. Le dessin reste le même. |
| **Dessin**, **Monde** | Affiche le dessin sur lequel peindre, ou le monde qu'il donne. |
| **Nom** | Le nom du monde, tel que le jeu le liste (c'est aussi le nom de son dossier). |
| **Enregistré dans** | Dans lequel des dossiers de mondes du jeu il va, comme sur [Un nouveau monde](new-world.md#réglages). |
| **Créer le monde** | Crée le monde et ouvre sa carte. Un monde du même nom déjà présent n'est jamais écrasé. |

## La légende

| Type | Couleur | Ce qu'il crée |
|---|---|---|
| Prairies | `#92A75C` | Prairies |
| Forêt noire | `#6B743F` | Forêt noire |
| Marécages | `#A37258` | Marécages : terrain bas et humide |
| Montagnes | `#E0E0D6` | Montagnes, de plus en plus hautes vers l'intérieur ; des contreforts autour |
| Plaines | `#E7AB78` | Plaines, presque plates |
| Terres brumeuses | `#333333` | Terres brumeuses |
| Terres cendrées | `#7B2020` | Terres cendrées |
| Grand Nord | `#FFFFFF` | Grand Nord |
| Rivière | `#7CC4F0` | Un chenal sous l'eau, dans le biome de ses berges |
| Lac | `#3C8DD6` | Eau peu profonde dans les terres, dans le biome de ses rives |
| Mer | `#1F5FA8` | La mer, peu profonde le long de la côte |
| Mer profonde | `#0B2A5B` | La mer profonde |
| Point de départ | `#FF00FF` | Là où arrivent les joueurs (un pixel suffit) |

Les couleurs sont celles de la carte du jeu : un dessin ressemble ainsi à la carte en jeu.

## Repères

Un repère place l'autel d'un boss ou un marchand là où vous le choisissez. Le jeu agence alors celui-là à cet endroit,
et celui-là seulement : d'habitude il en crée plusieurs de chaque, et avec un repère il ne crée que celui que vous avez
placé. Tout le reste (les autres autels, les autres marchands, les donjons), le jeu le place toujours lui-même.

| Repère | Couleur | Son biome |
|---|---|---|
| Eikthyr | `#FFFF00` | Prairies |
| L'Ancien | `#00FF00` | Forêt noire |
| Bonemass | `#80FF00` | Marécages |
| Moder | `#00FFFF` | Montagnes |
| Yagluth | `#FF8000` | Plaines |
| La Reine | `#8000FF` | Terres brumeuses |
| Fader | `#FF0000` | Terres cendrées |
| Haldor | `#0000FF` | Forêt noire |
| Hildir | `#FF0080` | Prairies |
| La Bog Witch | `#00FF80` | Marécages |

Choisissez-en un sous **Repères** et cliquez sur la carte ; cliquez ailleurs pour le déplacer. Dans une image peinte
dans un autre logiciel, un repère est un point de sa couleur.

Le jeu cherche un emplacement à partir du repère, comme il cherche le temple de départ à partir du point de départ,
aussi loin que soit le repère du milieu du monde. Il exige toujours son propre terrain : le biome du repère, une
hauteur que le lieu accepte (Moder en hauteur dans les Montagnes, la Reine bas dans les Terres brumeuses, près de la
côte), un terrain assez plat, et loin du bord du biome. Là où le terrain sous le repère ne convient pas, il cherche
plus loin, et les [Vérifications](#vérifications) disent jusqu'où il est allé.

![Dessiner un monde avec des repères pour les autels de six boss et Haldor, Haldor choisi sous Repères](images/draw-world-markers.webp)

*Des repères sur une île : chacun un carré de sa couleur sur la carte, Haldor choisi pour être placé ou déplacé.*

![La vue Monde du même dessin : chaque lieu marqué sur son repère, l'autel de Bonemass sur le seul Marécage, au loin](images/draw-world-markers-world.webp)

*Sa vue Monde : chaque autel et Haldor là où sont leurs repères. Le repère de Bonemass est hors de son biome : le jeu a
donc mis son autel sur le seul Marécage, au bord de l'île, et les Vérifications disent à quelle distance.*

## Dessiner dans un autre logiciel

Une carte maîtresse est une image PNG carrée aux couleurs de la légende. Vous pouvez en peindre une dans n'importe quel
logiciel de dessin et l'ouvrir ici :

- Toute taille carrée à partir de 256 × 256 pixels convient : elle est mise à 2048 × 2048 pour le monde entier, 20 km
  de large. Une image plus petite est refusée (chacun de ses pixels ferait plus de 78 m du monde) ; de même pour une
  carte des hauteurs.
- Les couleurs proches de celles de la légende comptent comme elles : des bords doux ou flous conviennent. Les
  couleurs éloignées de toutes sont comptées à l'ouverture de l'image, et chacune prend la couleur la plus proche de la
  légende.
- Plusieurs points de départ séparés : seul le premier (le plus haut dans l'image) est gardé, et les
  [Vérifications](#vérifications) le signalent jusqu'à ce que vous mettiez vous-même le départ avec **Point de
  départ**. De même pour un repère dessiné à plusieurs endroits.

## Partir d'une carte des hauteurs

Une carte des hauteurs est une image grise du monde entier, noir le plus bas et blanc le plus haut, le nord en haut :
dessinée dans un logiciel de dessin, faite avec un outil de terrain, ou tirée d'un vrai relief. **Depuis une carte des
hauteurs…** en fait un dessin :

- Les hauteurs sont gardées : les terres du monde ont la forme de la carte des hauteurs, et le dessin l'affiche en
  relief.
- Tout ce qui est plus sombre que le **Niveau de la mer** est de la mer (mer profonde bien en dessous).
- Chaque endroit au-dessus reçoit le biome que le jeu lui donnerait à cette hauteur, pour la graine de **Graine** :
  des montagnes là où c'est haut, puis les Prairies, la Forêt noire, les Marécages, les Plaines et les Terres
  brumeuses selon l'agencement du jeu, les Terres cendrées et le Grand Nord au-delà de leurs limites.

Peignez ensuite par-dessus comme sur n'importe quel dessin. Un type que vous peignez ramène les hauteurs à ce dont il a
besoin : des terres peintes dans la mer s'élèvent au-dessus de l'eau, une montagne s'élève à la hauteur des montagnes,
une rivière ou un lac s'enfonce sous l'eau.

Des terres peintes sur un terrain élevé gardent leur hauteur : une colline de la carte des hauteurs peinte en Prairies
reste une colline, aussi haute qu'avant. Là où elle est aussi haute que les montagnes du jeu, le dessin l'affiche en
rouge, et les [Vérifications](#vérifications) le signalent dès qu'elle couvre 100 cellules ou plus (environ un
hectare) : peignez-la en Montagnes pour avoir la neige et les créatures des Montagnes, ou abaissez-la dans la carte des
hauteurs.

![Dessiner un monde avec une colline de carte des hauteurs peinte en Prairies, en rouge, et les Vérifications la disant aussi haute que des montagnes](images/draw-world-high-ground.webp)

*Une colline de la carte des hauteurs peinte en Prairies s'élève au-dessus de la hauteur des montagnes : le dessin
l'affiche en rouge, et les Vérifications disent quelle surface elle couvre.*

**Enregistrer…** écrit les hauteurs à côté de l'image, sous `<name>-heights.png` (une image grise 16 bits). **Ouvrir…**
les relit quand elles s'y trouvent.

## Le monde qu'il donne

**Monde** montre le monde tel que le jeu le créera à partir du dessin, avec le départ (rouge), les autels des boss
(violet) et les emplacements des marchands (jaune). Cela prend quelques secondes.

Le jeu agence toujours ses lieux selon ses propres règles : chaque autel, marchand et donjon ne va que dans son biome,
à une hauteur qu'il accepte, à sa distance du milieu du monde. Quand l'autel d'un boss ou un marchand n'a nulle part
où aller, la carte Monde le nomme : dessinez davantage de son biome, ou de plus grandes zones. Les lieux s'affichent une
fois que l'éditeur a lu les fichiers de votre Valheim.

## Vérifications

Les **Vérifications** sous la carte Monde disent ce qui ne fonctionnerait pas, avant que vous créiez le monde. Celles
qui portent sur le dessin se mettent à jour pendant que vous peignez :

- une image avec plusieurs points de départ, ou un repère à plusieurs endroits (seul le premier de chacun est gardé) ;
- le point de départ sur l'eau, ou hors des Prairies (le jeu ne met le temple de départ que dans les Prairies) ;
- un biome non dessiné, avec ce que le jeu y garde (son boss, son marchand, son métal, ses donjons) ;
- aucune Forêt noire au bord de l'eau : l'étain ne pousse que sur les rives de la Forêt noire ;
- un [repère](#repères) sur l'eau, ou sur un autre biome que celui de son lieu ;
- avec une carte des hauteurs, des terres hors des Montagnes aussi hautes que les montagnes du jeu, sur 100 cellules ou
  plus (toutes sont en rouge sur le dessin) : le biome y reste celui que vous avez peint, sans neige ni créatures des
  Montagnes.

Celles qui portent sur le monde viennent une fois que **Monde** l'a agencé (quelques secondes de plus) :

- un type de donjon dont le jeu n'agence aucun, ou peu (moins d'un quart de ce qu'il agence dans un monde) ;
- aucune crypte engloutie (pas de fer), aucun village fuling (pas de métal noir) ;
- un lieu marqué que le jeu a mis à plus de 300 m de son repère, ou nulle part.

Une vérification est un avertissement, pas un blocage : vous pouvez toujours créer le monde.

![La vue Monde de Dessiner un monde, une île dessinée sans Terres cendrées, avec ses Vérifications : pas de Terres cendrées, peu de cryptes englouties, pas de Charred fortresses](images/draw-world-checks.webp)

*Une île dessinée sans Terres cendrées et avec de petits Marécages : les Vérifications nomment le biome manquant, les
cryptes englouties dont le jeu agence peu (1 sur 175, donc peu de fer) et les Charred fortresses dont il n'agence
aucune.*

## Jouer un monde dessiné

Le dessin est gardé dans le fichier du monde : copiez le dossier du monde et le dessin vient avec.

1. Installez **WorldEditorDrawnWorlds** (le dossier `WorldEditorDrawnWorlds` du téléchargement de l'éditeur (sur Mac, à côté de `ValheimWorldEditor.app` dans le téléchargement décompressé), ou `WorldEditorDrawnWorlds-<version>.zip` sur la page
   [Releases](https://github.com/Shuiei/valheim-world-editor/releases) de l'éditeur) sur le serveur, ou dans votre
   propre jeu si vous hébergez, comme n'importe quel mod BepInEx : `WorldEditorDrawnWorlds.dll` dans `BepInEx/plugins`.
2. Chaque joueur qui rejoint l'installe aussi. Le serveur leur envoie le dessin quand ils rejoignent.
3. Lancez le monde. Le premier lancement prend un peu plus de temps : le jeu agence ses lieux, comme pour tout nouveau
   monde.

Sans le mod, le jeu refuse le monde (il dit que sa version n'est pas prise en charge) plutôt que d'en créer un autre.
Un serveur qui a le mod refuse les joueurs qui ne l'ont pas.

Une fois créé, un monde dessiné s'ouvre dans l'éditeur comme n'importe quel autre monde : remodelez-le, construisez
dessus, modifiez-le en direct.

## Avec Expand World

Un monde dessiné se joue aussi avec [Expand World](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Size/).
L'éditeur lit les mods installés dans votre Valheim ou dans votre profil de gestionnaire de mods, comme sur
[Un nouveau monde](new-world.md), et la vue Monde montre le monde tel que le jeu le crée avec eux, avec une ligne sous
**Monde** qui dit ce qu'il suit.

- **Expand World Size** : le dessin couvre le monde entier, quelle que soit sa taille. Avec **Stretch world** à 2 et
  **World radius** à 20000, il donne un monde de 40 km de large : chaque pixel du dessin fait environ 20 m de terrain
  au lieu de 10. Le point de départ est étiré avec le reste. Un **World radius** plus grand que ce que l'étirement
  atteint (20000 sans étirement) laisse le dessin au milieu, entouré de mer.
- **Expand World Data** : le dessin choisit les biomes, pas ses règles de monde ; ses fichiers de lieux, de végétation
  et les autres s'appliquent toujours sur les terres que vous avez dessinées.

Installez les mêmes mods Expand World et les mêmes réglages sur le serveur et dans le jeu de chaque joueur, comme
Expand World le demande.

![La vue Monde de Dessiner un monde, un monde dessiné sous Expand World Size, rayon 20000 et étirement 2, avec sa ligne sous Monde](../images/draw-world-expand-world.webp)

*Sous Expand World Size (rayon 20000, étirement 2), le dessin donne un monde deux fois plus large ; la ligne sous Monde
dit ce que le monde suit.*

## Astuces et limites

- Le cercle en pointillés est le bord du monde. Au-delà, le jeu enfonce tout dans la mer, quoi que vous y dessiniez.
- Dessinez de la mer entre les biomes et le bord du monde, et le long des côtes, pour que les bateaux puissent les
  atteindre.
- Le jeu ajoute ses propres petites rivières et petits lacs sur les terres que vous dessinez.
- Quitter la page ne garde pas le dessin : enregistrez-le d'abord avec **Enregistrer…**.

## Voir aussi

- [Un nouveau monde](new-world.md) : choisir le monde d'une graine et le créer.
- [Secteurs et zones](concepts/areas-and-zones.md) : comment le jeu construit le monde zone par zone.
