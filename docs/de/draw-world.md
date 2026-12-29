<!-- source: 0898a15c -->
# Welt zeichnen

Male deine eigene Welt auf eine Karte, jedes Biom, jeden Fluss, See und jedes Meer, wo du es willst, und sieh dir die
Welt an, die das Spiel daraus macht.

**Wo:** Startseite, **Erstellen** → **Eine neue Welt** → **Welt zeichnen** · **Taste:** keine · **Funktioniert in:**
der Startseite (es muss keine Welt geöffnet sein)

<!-- picture: draw-world.webp: Welt zeichnen, eine Insel mit einer Bergkette, einem Schwarzwald, Ebenen, einem Fluss und dem Startpunkt -->

Du zeichnest die Masterkarte: die ganze Welt von oben gesehen, Norden oben, ein Pixel etwa 10 m. Die Zeichnung
bestimmt die Form des Landes und wo jedes Biom liegt. Alles andere bleibt beim Spiel: die Hügel, Felsen und Bäume jedes
Bioms, die Flüsse und Seen, die es hinzufügt, und wo es den Starttempel, die Altäre der Bosse, die Händler und die
Dungeons hinsetzt.

> [!IMPORTANT]
> Eine gezeichnete Welt läuft nur mit der Mod **WorldEditorDrawnWorlds**, auf dem Server und im Spiel jedes Spielers: jedes Spiel
> erzeugt seinen eigenen Boden aus der Zeichnung. Siehe [Eine gezeichnete Welt spielen](#eine-gezeichnete-welt-spielen).

## Benutzen

1. Wähle auf der Startseite unter **Erstellen** **Eine neue Welt**, dann **Welt zeichnen**. Ein leeres Meer wird
   gezeigt.
2. Wähle in der **Legende** eine Art (zu Beginn **Wiesen**) und ziehe dann auf der Karte, um Land zu malen. Stelle
   vorher die **Größe** des Pinsels ein: groß für Kontinente, klein für Flüsse.
3. Male die anderen Biome darüber, dann Flüsse, Seen und das Meer entlang der Küsten.
4. Optional: wähle **Startpunkt** und klicke, wo die Spieler ankommen sollen, und einen [Marker](#marker) für den Altar
   eines Bosses oder einen Händler, den du an einer bestimmten Stelle willst.
5. Drücke **Welt**, um die Welt zu sehen, die deine Zeichnung ergibt, mit den Orten, die das Spiel setzen wird. Drücke
   **Zeichnung**, um weiterzumalen.
6. Drücke **Speichern…**, um die Zeichnung als PNG-Bild zu behalten.
7. Tippe unter **Name** den Namen der Welt ein, wähle unter **Gespeichert in**, wo sie hinkommt, und drücke **Welt
   erstellen**. Der Editor schreibt die Welt und öffnet ihre Karte.

## Einstellungen

| Einstellung | Was sie tut |
|---|---|
| **Pinsel** | Malt die in der Legende gewählte Art entlang deines Ziehens. |
| **Füllen** | Malt die ganze angeklickte Fläche (alles zusammenhängende einer Art) mit der gewählten Art. |
| **Startpunkt** | Setzt den Start, wo du klickst. Ohne ihn liegt der Start in der Mitte der Welt. |
| **Größe** | Der Radius des Pinsels, von 10 m bis 3 km. |
| **Marker** | Wähle den Altar eines Bosses oder einen Händler und klicke, wo er hin soll. Siehe [Marker](#marker). |
| **Marker entfernen** | Nimmt den gewählten Marker von der Karte: das Spiel platziert diesen Altar oder Händler wieder selbst. |
| **Legende** | Die einzigen Farben einer Masterkarte: eine pro Biom und vier für Wasser. Die Zahl daneben ist ihr Anteil am Land (an der ganzen Karte beim Wasser). |
| **Neu** | Beginnt neu auf leerem Meer. |
| **Öffnen…** | Öffnet eine als PNG-Bild gespeicherte Masterkarte. |
| **Speichern…** | Speichert die Zeichnung als PNG-Bild. |
| **Rückgängig**, **Wiederholen** | Nimmt die letzten Änderungen zurück oder führt sie wieder aus. |
| **Aus Höhenkarte…** | Beginnt eine Zeichnung aus einer Höhenkarte. Siehe [Mit einer Höhenkarte beginnen](#mit-einer-höhenkarte-beginnen). |
| **Meeresspiegel** | Wie grau die Höhenkarte an der Meeresoberfläche ist, in Prozent (schwarz 0, weiß 100). Vor dem Öffnen einer Höhenkarte einstellen. |
| **Seed** | Woher die kleinen Dinge der Welt kommen: Buckel, Bäume, Felsen, welchen Ort jeder Platz nimmt. Die Zeichnung bleibt dieselbe. |
| **Zeichnung**, **Welt** | Zeigt die Zeichnung zum Malen oder die Welt, die sie ergibt. |
| **Name** | Der Name der Welt, wie das Spiel ihn auflistet (auch der Name ihres Ordners). |
| **Gespeichert in** | In welchen Weltordner des Spiels sie kommt, wie bei [Eine neue Welt](new-world.md#einstellungen). |
| **Welt erstellen** | Erstellt die Welt und öffnet ihre Karte. Eine schon vorhandene Welt gleichen Namens wird nie überschrieben. |

## Die Legende

| Art | Farbe | Was sie ergibt |
|---|---|---|
| Wiesen | `#92A75C` | Wiesen |
| Schwarzwald | `#6B743F` | Schwarzwald |
| Sumpf | `#A37258` | Sumpf: niedriger, nasser Boden |
| Berge | `#E0E0D6` | Berge, umso höher, je weiter innen; Vorgebirge darum herum |
| Ebenen | `#E7AB78` | Ebenen, meist flach |
| Nebellande | `#333333` | Nebellande |
| Aschlande | `#7B2020` | Aschlande |
| Tiefer Norden | `#FFFFFF` | Tiefer Norden |
| Fluss | `#7CC4F0` | Eine Rinne unter Wasser, im Biom ihrer Ufer |
| See | `#3C8DD6` | Flaches Wasser im Landesinneren, im Biom seiner Ufer |
| Meer | `#1F5FA8` | Das Meer, flach entlang der Küste |
| Tiefsee | `#0B2A5B` | Die Tiefsee |
| Startpunkt | `#FF00FF` | Wo die Spieler ankommen (ein Pixel genügt) |

Die Farben sind die Kartenfarben des Spiels, so sieht eine Zeichnung aus wie die Karte im Spiel.

## Marker

Ein Marker setzt den Altar eines Bosses oder einen Händler, wo du willst. Das Spiel legt dann genau diesen dort an, und
nur diesen: sonst macht es meist mehrere von jedem, mit einem Marker nur den einen, den du gesetzt hast. Alles andere
(die anderen Altäre, die anderen Händler, die Dungeons) platziert das Spiel weiter selbst.

| Marker | Farbe | Sein Biom |
|---|---|---|
| Eikthyr | `#FFFF00` | Wiesen |
| Der Älteste | `#00FF00` | Schwarzwald |
| Bonemass | `#80FF00` | Sumpf |
| Moder | `#00FFFF` | Berge |
| Yagluth | `#FF8000` | Ebenen |
| Die Königin | `#8000FF` | Nebellande |
| Fader | `#FF0000` | Aschlande |
| Haldor | `#0000FF` | Schwarzwald |
| Hildir | `#FF0080` | Wiesen |
| Bog Witch | `#00FF80` | Sumpf |

Wähle einen unter **Marker** und klicke auf die Karte; klicke woanders, um ihn zu verschieben. In einem Bild, das in
einem anderen Programm gemalt wurde, ist ein Marker ein Punkt seiner Farbe.

Das Spiel sucht vom Marker aus nach einem Platz, so wie es vom Startpunkt aus den Starttempel sucht, egal wie weit der
Marker von der Mitte der Welt entfernt ist. Es verlangt weiter seinen eigenen Boden: das Biom des Markers, eine Höhe,
die der Ort annimmt (Moder hoch in den Bergen, die Königin tief in den Nebellanden, nahe der Küste), genug flachen Boden
und Abstand zum Rand des Bioms. Wo der Boden unter dem Marker nicht passt, sucht es weiter außen, und die
[Prüfungen](#prüfungen) sagen, wie weit es ging.

![Welt zeichnen mit Markern für die Altäre von sechs Bossen und Haldor, Haldor unter Marker gewählt](images/draw-world-markers.webp)

*Marker auf einer Insel: jeder ein Quadrat seiner Farbe auf der Karte, Haldor zum Setzen oder Verschieben gewählt.*

![Die Ansicht Welt derselben Zeichnung: jeder markierte Ort auf seinem Marker, der Altar von Bonemass weit weg auf dem einzigen Sumpf](images/draw-world-markers-world.webp)

*Ihre Ansicht Welt: jeder Altar und Haldor dort, wo ihre Marker sind. Der Marker von Bonemass liegt außerhalb seines
Bioms, also hat das Spiel seinen Altar auf den einzigen Sumpf gesetzt, am Rand der Insel, und die Prüfungen sagen, wie
weit.*

## In einem anderen Programm zeichnen

Eine Masterkarte ist ein quadratisches PNG-Bild mit den Farben der Legende. Du kannst eine in jedem Malprogramm malen
und hier öffnen:

- Jede quadratische Größe ab 256 × 256 Pixel geht: sie wird für die ganze Welt, 20 km breit, auf 2048 × 2048
  skaliert. Ein kleineres Bild wird abgelehnt (jedes seiner Pixel wäre mehr als 78 m der Welt); ebenso eine
  Höhenkarte.
- Farben nahe denen der Legende zählen als diese, weiche oder verschwommene Ränder sind also kein Problem. Farben, die
  von allen weit entfernt sind, werden beim Öffnen des Bildes gezählt, und jede wird als nächstliegende Farbe der
  Legende genommen.
- Mehrere getrennte Startpunkte: nur der erste (der höchste im Bild) bleibt, und die [Prüfungen](#prüfungen) sagen es,
  bis du den Start selbst mit **Startpunkt** setzt. Ebenso für einen Marker, der an mehreren Stellen gezeichnet ist.

## Mit einer Höhenkarte beginnen

Eine Höhenkarte ist ein graues Bild der ganzen Welt, schwarz am tiefsten und weiß am höchsten, Norden oben: in einem
Malprogramm gezeichnet, mit einem Geländewerkzeug erstellt oder von echtem Land genommen. **Aus Höhenkarte…** macht
daraus eine Zeichnung:

- Die Höhen bleiben: das Land der Welt hat die Form der Höhenkarte, und die Zeichnung zeigt sie im Relief.
- Alles, was dunkler als der **Meeresspiegel** ist, ist Meer (Tiefsee weit darunter).
- Jeder Ort darüber bekommt das Biom, das das Spiel ihm in dieser Höhe geben würde, für den Seed unter **Seed**: Berge,
  wo es hoch ist, dann Wiesen, Schwarzwald, Sumpf, Ebenen und Nebellande nach der eigenen Anordnung des Spiels, die
  Aschlande und der Tiefe Norden hinter ihren Rändern.

Dann male darüber wie über jede Zeichnung. Eine Art, die du malst, bringt die Höhen auf das, was sie braucht: ins Meer
gemaltes Land hebt sich über das Wasser, Berge steigen auf die Höhe der Berge, ein Fluss oder See sinkt unter das
Wasser.

Land, das über hohen Boden gemalt wird, behält seine Höhe: ein Hügel der Höhenkarte, als Wiesen gemalt, bleibt ein Hügel,
so hoch wie vorher. Wo er so hoch ist wie die Berge des Spiels, zeigt die Zeichnung ihn rot, und die
[Prüfungen](#prüfungen) sagen es, sobald er 100 Zellen oder mehr bedeckt (etwa ein Hektar): male ihn als Berge für
Schnee und Kreaturen der Berge oder senke ihn in der Höhenkarte ab.

![Welt zeichnen mit einem als Wiesen gemalten Hügel der Höhenkarte, in Rot, und den Prüfungen, die sagen, dass er so hoch wie Berge ist](images/draw-world-high-ground.webp)

*Ein als Wiesen gemalter Hügel der Höhenkarte steigt über die Höhe der Berge: die Zeichnung zeigt ihn rot, und die
Prüfungen sagen, wie viel davon es gibt.*

**Speichern…** schreibt die Höhen neben das Bild, als `<name>-heights.png` (ein 16-Bit-Graubild). **Öffnen…** liest sie
wieder ein, wenn sie da sind.

## Die Welt, die daraus wird

**Welt** zeigt die Welt, wie das Spiel sie aus der Zeichnung erstellen wird, mit dem Start (rot), den Altären der Bosse
(lila) und den Orten der Händler (gelb). Das dauert ein paar Sekunden.

Das Spiel legt seine Orte weiter nach seinen eigenen Regeln an: jeder Altar, Händler und Dungeon kommt nur auf sein
Biom, in eine Höhe, die er annimmt, in seinem Abstand von der Mitte der Welt. Wenn der Altar eines Bosses oder ein
Händler keinen Platz findet, nennt ihn die Karte Welt: zeichne mehr von seinem Biom oder größere Flächen davon. Die
Orte werden gezeigt, sobald der Editor die Dateien deines Valheim gelesen hat.

## Prüfungen

Die **Prüfungen** unter der Karte Welt sagen, was nicht funktionieren würde, bevor du die Welt erstellst. Die zur
Zeichnung aktualisieren sich beim Malen:

- ein Bild mit mehreren Startpunkten oder ein Marker an mehreren Stellen (nur der erste von jedem bleibt);
- der Startpunkt auf Wasser oder nicht in den Wiesen (das Spiel setzt den Starttempel nur in die Wiesen);
- ein nicht gezeichnetes Biom, mit dem, was das Spiel dort hat (seinen Boss, seinen Händler, sein Metall, seine
  Dungeons);
- kein Schwarzwald am Wasser: Zinn wächst nur an Ufern des Schwarzwalds;
- ein [Marker](#marker) auf Wasser oder auf einem anderen Biom als dem seines Ortes;
- mit einer Höhenkarte: Land außerhalb der Berge, so hoch wie die Berge des Spiels, ab 100 Zellen (jedes Stück davon
  ist rot auf der Zeichnung): dort bleibt das Biom das gemalte, ohne Schnee und ohne Kreaturen der Berge.

Die zur Welt kommen, sobald **Welt** sie angelegt hat (ein paar Sekunden mehr):

- eine Dungeonart, von der das Spiel keinen oder wenige anlegt (unter einem Viertel dessen, was es in einer Welt
  anlegt);
- keine Versunkenen Krypten (kein Eisen), keine Fuling-Dörfer (kein Schwarzmetall);
- ein markierter Ort, den das Spiel mehr als 300 m von seinem Marker entfernt oder nirgends hingesetzt hat.

Eine Prüfung ist eine Warnung, kein Halt: du kannst die Welt trotzdem erstellen.

![Die Ansicht Welt einer ohne Aschlande gezeichneten Insel mit ihren Prüfungen: keine Aschlande, wenige Versunkene Krypten, keine Charred fortresses](images/draw-world-checks.webp)

*Eine Insel ohne Aschlande und mit einem kleinen Sumpf: die Prüfungen nennen das fehlende Biom, die Versunkenen Krypten,
von denen das Spiel wenige anlegt (1 von 175, also wenig Eisen), und die Charred fortresses, von denen es keine anlegt.*

## Eine gezeichnete Welt spielen

Die Zeichnung steckt in der Datei der Welt: kopiere den Ordner der Welt, und die Zeichnung kommt mit.

1. Installiere **WorldEditorDrawnWorlds** (den Ordner `WorldEditorDrawnWorlds` im Download des Editors (auf dem Mac neben `ValheimWorldEditor.app` im entpackten Download), oder `WorldEditorDrawnWorlds-<version>.zip` auf der Seite
   [Releases](https://github.com/Shuiei/valheim-world-editor/releases) des Editors) auf dem Server oder in deinem
   eigenen Spiel, wenn du hostest, wie jede BepInEx-Mod: `WorldEditorDrawnWorlds.dll` nach `BepInEx/plugins`.
2. Jeder Spieler, der beitritt, installiert sie ebenfalls. Der Server schickt ihnen die Zeichnung beim Beitreten.
3. Starte die Welt. Der erste Start dauert etwas länger: das Spiel legt seine Orte an, wie bei jeder neuen Welt.

Ohne die Mod lehnt das Spiel die Welt ab (es sagt, ihre Version werde nicht unterstützt), statt eine andere zu
erstellen. Ein Server mit der Mod weist Spieler ab, die sie nicht haben.

Einmal erstellt, öffnet sich eine gezeichnete Welt im Editor wie jede andere Welt: forme sie, bau darauf, bearbeite sie
live.

## Mit Expand World

Eine gezeichnete Welt läuft auch mit [Expand World](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Size/).
Der Editor liest die in deinem Valheim oder Profil des Mod-Managers installierten Mods, wie bei
[Eine neue Welt](new-world.md), und die Ansicht Welt zeigt die Welt, wie das Spiel mit ihnen sie erstellt, mit einer
Zeile unter **Welt**, die sagt, wonach sie sich richtet.

- **Expand World Size**: die Zeichnung deckt die ganze Welt ab, wie groß auch immer. Mit **Stretch world** auf 2 und
  **World radius** auf 20000 ergibt sie eine 40 km breite Welt: jedes Pixel der Zeichnung ist etwa 20 m Boden statt 10.
  Der Startpunkt wird mit gestreckt. Ein **World radius**, der größer ist als das, was die Streckung erreicht (20000
  ohne Streckung), lässt die Zeichnung in der Mitte und Meer drumherum.
- **Expand World Data**: die Zeichnung wählt die Biome, nicht seine Weltregeln; seine Dateien für Orte, Vegetation und
  anderes gelten weiter auf dem Land, das du gezeichnet hast.

Installiere dieselben Expand-World-Mods und Einstellungen auf dem Server und im Spiel jedes Spielers, wie Expand World
es verlangt.

![Die Ansicht Welt einer gezeichneten Welt unter Expand World Size, Radius 20000 und Streckung 2, mit ihrer Zeile unter Welt](../images/draw-world-expand-world.webp)

*Unter Expand World Size (Radius 20000, Streckung 2) ergibt die Zeichnung eine doppelt so breite Welt; die Zeile unter
Welt sagt, wonach sich die Welt richtet.*

## Tipps und Grenzen

- Der gestrichelte Kreis ist der Rand der Welt. Dahinter lässt das Spiel alles im Meer versinken, was du dort auch
  zeichnest.
- Zeichne etwas Meer zwischen die Biome und den Rand der Welt und entlang der Küsten, damit Boote sie erreichen.
- Das Spiel fügt dem gezeichneten Land seine eigenen kleinen Flüsse und Seen hinzu.
- Beim Verlassen der Seite wird die Zeichnung nicht behalten: **Speichern…** sie vorher.

## Verwandte Seiten

- [Eine neue Welt](new-world.md): die Welt eines Seeds aussuchen und erstellen.
- [Bereiche und Zonen](concepts/areas-and-zones.md): wie das Spiel die Welt Zone für Zone aufbaut.
