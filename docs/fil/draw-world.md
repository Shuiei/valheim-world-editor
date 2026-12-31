<!-- source: 0898a15c -->
# Gumuhit ng mundo

Ipintura ang sarili mong mundo sa isang mapa, bawat biome, ilog, lawa at dagat kung saan mo gusto, at tingnan ang
mundong gagawin ng laro mula rito.

**Saan:** panimulang pahina, **Likha** → **Isang bagong mundo** → **Gumuhit ng mundo** · **Key:** wala ·
**Gumagana sa:** ang panimulang pahina (hindi kailangang may nakabukas na mundo)

<!-- picture: draw-world.webp: Gumuhit ng mundo, isang isla na may hanay ng bundok, Black Forest, Plains, isang ilog at ang simula -->

Ikaw ang gumuguhit ng master map: ang buong mundo na tanaw mula sa itaas, nasa itaas ang hilaga, mga 10 m bawat pixel.
Ang drawing ang nagpapasya sa hugis ng lupa at kung saan ang bawat biome. Sa laro pa rin ang lahat ng iba pa: ang mga
burol, bato at puno ng bawat biome, ang mga ilog at lawang idinadagdag nito, at kung saan nito inilalagay ang start
temple, ang mga altar ng boss, ang mga trader at ang mga dungeon.

> [!IMPORTANT]
> Nalalaro lang ang iginuhit na mundo gamit ang mod na **WorldEditorDrawnWorlds**, sa server at sa laro ng bawat player: ginagawa
> ng bawat laro ang sarili nitong lupa mula sa drawing. Tingnan ang
> [Laruin ang iginuhit na mundo](#laruin-ang-iginuhit-na-mundo).

## Gamitin ito

1. Sa panimulang pahina, piliin ang **Isang bagong mundo** sa ilalim ng **Likha**, saka **Gumuhit ng mundo**.
   Ipinapakita ang walang lamang dagat.
2. Sa **Legend**, pumili ng uri (**Meadows** para magsimula), saka mag-drag sa mapa para magpinta ng lupa. Itakda muna
   ang **Laki** ng brush: malaki para sa mga kontinente, maliit para sa mga ilog.
3. Ipinta ang ibang mga biome sa ibabaw nito, saka ang mga ilog, lawa at ang dagat sa tabi ng mga baybayin.
4. Opsiyonal: piliin ang **Panimulang punto** at mag-click kung saan darating ang mga player, at isang [marker](#mga-marker) para
   sa altar ng boss o trader na gusto mong ilagay sa isang lugar.
5. Pindutin ang **Mundo** para makita ang mundong ginagawa ng drawing mo, kasama kung saan ilalagay ng laro ang mga
   lugar nito. Pindutin ang **Drawing** para magpinta ulit.
6. Pindutin ang **I-save…** para itabi ang drawing bilang larawang PNG.
7. I-type ang **Pangalan** ng mundo, piliin kung saan ito **Naka-save sa**, at pindutin ang **Gawin ang mundo**.
   Isinusulat ng editor ang mundo at binubuksan ang mapa nito.

## Mga setting

| Setting | Ang ginagawa nito |
|---|---|
| **Brush** | Ipinipinta ang uring pinili sa legend sa dinaraanan ng drag mo. |
| **Punuin** | Ipinipinta ang buong area na na-click mo (lahat ng magkakadikit na iisa ang uri) ng piniling uri. |
| **Panimulang punto** | Inilalagay ang simula kung saan ka nag-click. Kung wala, nasa gitna ng mundo ang simula. |
| **Laki** | Ang radius ng brush, mula 10 m hanggang 3 km. |
| **Mga marker** | Pumili ng altar ng boss o trader, saka mag-click kung saan ito ilalagay. Tingnan ang [Mga marker](#mga-marker). |
| **Alisin ang marker** | Inaalis sa mapa ang piniling marker: ang laro ulit mismo ang maglalagay ng altar o trader na iyon. |
| **Legend** | Ang tanging mga kulay ng master map: isa bawat biome, at apat para sa tubig. Ang numero sa tabi ng bawat isa ang bahagi nito sa lupa (sa buong mapa para sa tubig). |
| **Bago** | Nagsisimula ulit sa walang lamang dagat. |
| **Buksan…** | Nagbubukas ng master map na naka-save bilang larawang PNG. |
| **I-save…** | Sine-save ang drawing bilang larawang PNG. |
| **I-undo**, **I-redo** | Binabawi ang mga huling pagbabago, o ginagawa ulit ang mga ito. |
| **Mula sa heightmap…** | Nagsisimula ng drawing mula sa heightmap. Tingnan ang [Magsimula mula sa heightmap](#magsimula-mula-sa-heightmap). |
| **Antas ng dagat** | Gaano kaabo ang heightmap sa ibabaw ng dagat, sa porsiyento (itim 0, puti 100). Itakda ito bago magbukas ng isa. |
| **Seed** | Pinagmumulan ng maliliit na bagay ng mundo: mga umbok, puno, bato, kung aling puwesto ang kukunin ng bawat lugar. Hindi nagbabago ang drawing. |
| **Drawing**, **Mundo** | Ipinapakita ang drawing para pintahan, o ang mundong ginagawa nito. |
| **Pangalan** | Ang pangalan ng mundo, gaya ng paglista ng laro dito (ito rin ang pangalan ng folder nito). |
| **Naka-save sa** | Kung saang folder ng mga mundo ng laro ito mapupunta, gaya sa [Isang bagong mundo](new-world.md#mga-setting). |
| **Gawin ang mundo** | Ginagawa ang mundo at binubuksan ang mapa nito. Hindi kailanman pinapatungan ang mundong may parehong pangalan na naroon na. |

## Ang legend

| Uri | Kulay | Ang ginagawa nito |
|---|---|---|
| Meadows | `#92A75C` | Meadows |
| Black Forest | `#6B743F` | Black Forest |
| Swamp | `#A37258` | Swamp: mababa at basang lupa |
| Mountain | `#E0E0D6` | Mountain, tumataas habang palalim sa loob nito; may mga paanan ng bundok sa paligid |
| Plains | `#E7AB78` | Plains, halos patag |
| Mistlands | `#333333` | Mistlands |
| Ashlands | `#7B2020` | Ashlands |
| Deep North | `#FFFFFF` | Deep North |
| Ilog | `#7CC4F0` | Daluyang nasa ilalim ng tubig, sa biome ng mga pampang nito |
| Lawa | `#3C8DD6` | Mababaw na tubig sa kalupaan, sa biome ng mga baybayin nito |
| Dagat | `#1F5FA8` | Ang dagat, mababaw sa tabi ng baybayin |
| Malalim na dagat | `#0B2A5B` | Ang malalim na dagat |
| Simula | `#FF00FF` | Kung saan dumarating ang mga player (sapat na ang isang pixel) |

Ang mga kulay ay ang mga kulay ng mapa ng laro, kaya kamukha ng mapa sa laro ang drawing.

## Mga marker

Inilalagay ng marker ang altar ng isang boss o isang trader kung saan mo pinili. Doon na inilalatag ng laro ang isang
iyon, at iyon lang: karaniwang ilan sa bawat isa ang ginagawa nito, at kapag may marker, ang inilagay mo lang ang
ginagawa nito. Ang laro pa rin mismo ang naglalagay ng lahat ng iba pa (ang ibang mga altar, ang ibang mga trader, ang
mga dungeon).

| Marker | Kulay | Ang biome nito |
|---|---|---|
| Eikthyr | `#FFFF00` | Meadows |
| The Elder | `#00FF00` | Black Forest |
| Bonemass | `#80FF00` | Swamp |
| Moder | `#00FFFF` | Mountain |
| Yagluth | `#FF8000` | Plains |
| The Queen | `#8000FF` | Mistlands |
| Fader | `#FF0000` | Ashlands |
| Haldor | `#0000FF` | Black Forest |
| Hildir | `#FF0080` | Meadows |
| The Bog Witch | `#00FF80` | Swamp |

Pumili ng isa sa ilalim ng **Mga marker** at mag-click sa mapa; mag-click ulit sa ibang lugar para ilipat ito. Sa
larawang ipininta sa ibang program, tuldok ng kulay nito ang marker.

Naghahanap ang laro ng puwesto palabas mula sa marker, gaya ng paghahanap nito ng start temple mula sa simula, gaano man
kalayo ang marker sa gitna ng mundo. Hinihingi pa rin nito ang sarili nitong lupa: ang biome ng marker, taas na
tinatanggap ng lugar (mataas sa Mountain si Moder, mababa sa Mistlands ang Queen, malapit sa baybayin), sapat na patag
na lupa, at malayo sa gilid ng biome. Kapag hindi tama ang lupa sa ilalim ng marker, naghahanap ito nang mas malayo, at
sinasabi ng [Mga pagsusuri](#mga-pagsusuri) kung gaano kalayo ito umabot.

![Gumuhit ng mundo na may mga marker para sa altar ng anim na boss at kay Haldor, napili si Haldor sa Mga marker](images/draw-world-markers.webp)

*Mga marker sa isang isla: bawat isa ay parisukat ng kulay nito sa mapa, napili si Haldor para ilagay o ilipat.*

![Ang view na Mundo ng parehong drawing: bawat minarkahang lugar ay nasa marker nito, ang altar ni Bonemass ay nasa tanging Swamp, malayo](images/draw-world-markers-world.webp)

*Ang view na Mundo nito: bawat altar at si Haldor ay nasa kinaroroonan ng mga marker nila. Wala sa biome nito ang marker
ni Bonemass, kaya inilagay ng laro ang altar nito sa tanging Swamp, sa gilid ng isla, at sinasabi ng Mga pagsusuri
kung gaano kalayo.*

## Gumuhit sa ibang program

Ang master map ay parisukat na larawang PNG na may mga kulay ng legend. Maaari kang magpinta ng isa sa kahit anong
paint program at buksan ito rito:

- Gumagana ang anumang parisukat na laki mula 256 × 256 pixel: sine-scale ito sa 2048 × 2048 para sa buong mundo, 20 km
  ang lapad. Tinatanggihan ang mas maliit na larawan (higit sa 78 m ng mundo ang bawat pixel nito); ganoon din sa
  heightmap.
- Itinuturing na kulay ng legend ang mga kulay na malapit dito, kaya ayos lang ang malambot o malabong gilid. Binibilang
  ang mga kulay na malayo sa lahat ng mga ito kapag binuksan mo ang larawan, at kinukuha ang bawat isa bilang
  pinakamalapit na kulay ng legend.
- Ilang magkakahiwalay na simula: ang una lang (ang pinakamataas sa larawan) ang pinapanatili, at sinasabi ito ng
  [Mga pagsusuri](#mga-pagsusuri) hanggang ikaw mismo ang maglagay ng simula gamit ang **Panimulang punto**. Ganoon din sa marker
  na iginuhit sa ilang lugar.

## Magsimula mula sa heightmap

Ang heightmap ay kulay-abong larawan ng buong mundo, itim ang pinakamababa at puti ang pinakamataas, nasa itaas ang
hilaga: iginuhit sa paint program, ginawa gamit ang terrain tool, o kinuha mula sa totoong lupa. Ginagawang drawing ng
**Mula sa heightmap…** ang isa:

- Pinapanatili ang mga taas: nasa hugis ng heightmap ang lupa ng mundo, at ipinapakita ito ng drawing nang may relief.
- Dagat ang lahat ng mas madilim kaysa sa **Antas ng dagat** (malalim na dagat kapag mas mababa pa nang husto).
- Nakukuha ng bawat lugar sa itaas nito ang biome na ibibigay ng laro sa taas na iyon, para sa seed sa **Seed**: mga
  bundok kung saan mataas, saka ang Meadows, Black Forest, Swamp, Plains at Mistlands ayon sa sariling ayos ng laro,
  ang Ashlands at Deep North lampas sa mga gilid nila.

Saka ito pintahan gaya ng anumang drawing. Inaayon ng uring ipininta mo ang mga taas sa kailangan nito: tumataas sa
ibabaw ng tubig ang lupang ipininta sa dagat, tumataas sa taas ng mga bundok ang bundok, lumulubog sa ilalim ng tubig
ang ilog o lawa.

Napapanatili ang taas ng lupang ipininta sa ibabaw ng mataas na lupa: nananatiling burol ang burol ng heightmap na
pininturahan ng Meadows, kasintaas ng dati. Kung kasintaas iyon ng mga bundok ng laro, ipinapakita ito ng drawing nang
pula, at sinasabi ito ng [Mga pagsusuri](#mga-pagsusuri) kapag sumasaklaw ito ng 100 cell o higit pa (mga isang
ektarya): pintahan ito ng Mountain para sa snow at mga nilalang ng Mountain, o ibaba ito sa heightmap.

![Gumuhit ng mundo na may burol ng heightmap na pininturahan ng Meadows, pula, at sinasabi ng Mga pagsusuri na kasintaas ito ng bundok](images/draw-world-high-ground.webp)

*Lumalampas sa taas ng mga bundok ang burol ng heightmap na pininturahan ng Meadows: ipinapakita ito ng drawing nang
pula, at sinasabi ng Mga pagsusuri kung gaano karami nito ang naroon.*

Isinusulat ng **I-save…** ang mga taas sa tabi ng larawan, bilang `<name>-heights.png` (16-bit na kulay-abong larawan).
Binabasa ulit ng **Buksan…** ang mga ito kapag naroon.

## Ang mundong ginagawa nito

Ipinapakita ng **Mundo** ang mundo gaya ng paggawa rito ng laro mula sa drawing, kasama ang simula (pula), ang mga
altar ng boss (lila) at ang mga puwesto ng trader (dilaw). Ilang segundo ito.

Inilalatag pa rin ng laro ang mga lugar nito ayon sa sarili nitong mga patakaran: napupunta lang ang bawat altar,
trader at dungeon sa biome nito, sa taas na tinatanggap nito, sa layo nito mula sa gitna ng mundo. Kapag walang
mapupuntahan ang altar ng isang boss o isang trader, pinapangalanan ito ng card na Mundo: gumuhit pa ng biome nito, o
mas malalaking area nito. Ipinapakita ang mga lugar kapag nabasa na ng editor ang mga file ng Valheim mo.

## Mga pagsusuri

Sinasabi ng **Mga pagsusuri** sa ilalim ng card na Mundo kung ano ang hindi gagana, bago mo gawin ang mundo. Nag-a-update
habang nagpipinta ka ang mga tungkol sa drawing:

- larawang may ilang simula, o marker sa ilang lugar (ang una lang sa bawat isa ang pinapanatili);
- ang simula sa tubig, o wala sa Meadows (sa Meadows lang inilalagay ng laro ang start temple);
- biome na hindi iginuhit, kasama ang itinatabi roon ng laro (ang boss nito, ang trader nito, ang metal nito, ang mga
  dungeon nito);
- walang Black Forest sa tabi ng tubig: sa mga pampang lang ng Black Forest tumutubo ang tin;
- [marker](#mga-marker) sa tubig, o sa ibang biome kaysa sa biome ng lugar nito;
- kapag may heightmap, lupa sa labas ng Mountain na kasintaas ng mga bundok ng laro, 100 cell o higit pa (pula sa
  drawing ang lahat nito): doon, nananatili ang biome na ipininta mo, walang snow o mga nilalang ng Mountain.

Dumarating ang mga tungkol sa mundo kapag nailatag na ito ng **Mundo** (ilang segundo pa):

- uri ng dungeon na wala o kaunti lang ang inilalatag ng laro (wala pang isang-kapat ng inilalatag nito sa isang mundo);
- walang Sunken Crypts (walang iron), walang Fuling village (walang black metal);
- minarkahang lugar na inilagay ng laro nang higit sa 300 m mula sa marker nito, o wala kahit saan.

Babala ang pagsusuri, hindi pagpigil: magagawa mo pa rin ang mundo.

![Ang view na Mundo ng Gumuhit ng mundo, isang islang iginuhit nang walang Ashlands, at Mga pagsusuri: walang Ashlands, kaunting Sunken crypt, walang Charred fortress](images/draw-world-checks.webp)

*Isang islang iginuhit nang walang Ashlands at may maliit na Swamp: pinapangalanan ng Mga pagsusuri ang biome na kulang,
ang mga Sunken crypt na kaunti lang ang inilalatag ng laro (1 sa 175, kaya kaunting iron) at ang mga Charred fortress
na wala itong inilalatag.*

## Laruin ang iginuhit na mundo

Nakatago ang drawing sa loob ng file ng mundo: kopyahin ang folder ng mundo at kasama na ang drawing.

1. I-install ang **WorldEditorDrawnWorlds** (ang folder na `WorldEditorDrawnWorlds` sa download ng editor (sa Mac, katabi ng `ValheimWorldEditor.app` sa na-unzip na download), o `WorldEditorDrawnWorlds-<version>.zip` sa pahinang
   [Releases](https://github.com/Shuiei/valheim-world-editor/releases) ng editor) sa server, o sa sarili mong laro kung
   ikaw ang host, gaya ng anumang BepInEx mod: `WorldEditorDrawnWorlds.dll` sa `BepInEx/plugins`.
2. I-install din ito ng bawat player na sumasali. Ipinapadala sa kanila ng server ang drawing habang sumasali sila.
3. Simulan ang mundo. Medyo mas matagal ang unang simula: inilalatag ng laro ang mga lugar nito, gaya sa anumang bagong
   mundo.

Kung wala ang mod, tinatanggihan ng laro ang mundo (sinasabi nitong hindi suportado ang bersiyon nito) sa halip na
gumawa ng ibang mundo. Hindi tinatanggap ng server na may mod ang mga player na wala nito.

Kapag nagawa na, bumubukas sa editor ang iginuhit na mundo gaya ng anumang ibang mundo: hubugin ito, magtayo rito,
i-edit ito nang live.

## Kasama ang Expand World

Nalalaro rin ang iginuhit na mundo kasama ang
[Expand World](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Size/). Binabasa ng editor ang mga mod na
naka-install sa Valheim mo o sa profile ng mod manager mo, gaya sa [Isang bagong mundo](new-world.md), at ipinapakita ng
view na Mundo ang mundo gaya ng paggawa rito ng laro kasama ang mga ito, na may linya sa ilalim ng **Mundo** na
nagsasabi kung ano ang sinusunod nito.

- **Expand World Size**: saklaw ng drawing ang buong mundo, gaano man kalaki. Kapag 2 ang **Stretch world** at 20000 ang
  **World radius**, mundong 40 km ang lapad ang ginagawa nito: mga 20 m ng lupa ang bawat pixel ng drawing sa halip na
  10. In-stretch din ang simula kasama ng iba. Ang **World radius** na mas malaki kaysa sa naaabot ng stretch (20000
  kapag walang stretch) ay nag-iiwan sa drawing sa gitna at dagat sa paligid nito.
- **Expand World Data**: ang drawing ang pumipili ng mga biome, hindi ang mga patakaran nito sa mundo; nalalapat pa rin
  ang mga file nito ng lokasyon, halaman at iba pa sa lupang iginuhit mo.

I-install ang parehong mga mod at setting ng Expand World sa server at sa laro ng bawat player, gaya ng hinihingi ng
Expand World.

![Ang view na Mundo ng Gumuhit ng mundo, iginuhit na mundo sa ilalim ng Expand World Size, radius 20000 at stretch 2, kasama ang linya nito sa ilalim ng Mundo](../images/draw-world-expand-world.webp)

*Sa ilalim ng Expand World Size (radius 20000, stretch 2) mundong doble ang lapad ang ginagawa ng drawing; sinasabi ng
linya sa ilalim ng Mundo kung ano ang sinusunod ng mundo.*

## Mga tip at limitasyon

- Ang putol-putol na bilog ang gilid ng mundo. Lampas dito, ilulubog ng laro sa dagat ang lahat, anuman ang iguhit mo
  roon.
- Gumuhit ng kaunting dagat sa pagitan ng mga biome at ng gilid ng mundo, at sa tabi ng mga baybayin, para maabot ang
  mga ito ng mga bangka.
- Nagdadagdag ang laro ng sarili nitong maliliit na ilog at lawa sa lupang iginuhit mo.
- Hindi itinatabi ang drawing kapag umalis sa pahina: **I-save…** muna ito.

## Kaugnay

- [Isang bagong mundo](new-world.md): pumili ng mundo ng isang seed at gawin ito.
- [Mga area at zone](concepts/areas-and-zones.md): kung paano binubuo ng laro ang mundo nang isa-isang zone.
