# 棱镜前线 · 古典油画插画

[画风对比页](../plan-docs/card-styles.html)中的 E 组「古典油画」是全套插画的参考。苔背巨鹿、燎火汗王、引光术、霜镜先知直接取自该页内嵌的 `--oil` 图集，原始提示词见[试稿的共同描述和 E 段](../plan-docs/card-styles-prompts.md)。

初稿使用了当时的牌名。后续改名及转为法术的卡牌仍使用同一 ID 和图集位置，详见[逐卡改动](三色定位与卡组调整.md#逐卡改动)。

## 卡牌

基础卡池中其余 32 张插画用内置 imagegen 生成。每次以同一张 E 组四宫格为参考图，在下方共同提示词后追加一组场景。组名按左上、右上、左下、右下列出卡号，省略 `PF1_` 前缀。

生成后将每张 627 × 627 的原画按 [CardLibrary.Atlas](../ui/CardLibrary.cs) 的顺序打包到 [9 张 PNG 图集](../assets/cards)。游戏从每个象限的四边各内缩 4 像素取样，手牌、战场、图鉴和详情页都使用方形画窗。

### 共同提示词

```text
Use case: stylized-concept. Repaint the supplied Prismfront oil painting atlas with four NEW subjects for this same set of cards. Preserve the EXACT style, painterly surface, raking light, deep backgrounds, face scale, crop and layout. Replace every subject. ONE full-bleed FOUR-ILLUSTRATION art atlas, high resolution square canvas. EXACT 2 by 2 grid of separate square oil paintings with edges touching at the exact 50% centerlines. Each painting a different subject. NO gutter, margins, grid lines, borders, frames, UI, letters, text, watermarks, labels or signatures. Do not repeat the reference subjects.
Art direction: Museum-quality classical fantasy portraiture in oil on linen, quiet and dramatic, unmistakably painted from life, old master chiaroscuro with powerful contemporary brush economy. Deep almost black single-toned grounds suffused with muted forest green / oxblood / midnight blue. One shaft of pearly window light rakes across the form from upper left. Noble mature faces and sculptural, realistic anatomy, natural hair, grounded believable proportions, soulful presence, sensual pigment with spare impasto accents only at the point of focus. Paint the shadows as broad luminous dark masses. Dramatic, intimate, luxurious, restrained. No digital fantasy VFX. Bold iconic silhouette, the subject fills its own square. Strongly lit center of interest, centered horizontally, keep clear of the edges and especially the top left corner. Readable at the size of a postage stamp, avoid busy detail, sparkles and small objects.
The four NEW paintings in this order:
```

### R01 · R02 · R03 · G11

```text
UPPER LEFT: Embermane Scout. A watchful lynx with russet fur and alert black tufted ears, peering back over his shoulder from a crimson cloth hood; bright amber eyes, a bronze clasp. Oxblood ground.
UPPER RIGHT: Embermane Fighter. A fierce scarred male lion gladiator with a short, wild copper mane, roaring to the right in profile, curved white fangs, one braid tied with red silk, light from embers on his bronze shoulder. Oxblood ground.
LOWER LEFT: Molten Brute. Massive stocky volcanic dwarf with a smoldering braided red beard, broad craggy face, black iron helm, clenched armored fist blazing with the golden heat of a forge near his chest. Oxblood ground.
LOWER RIGHT: Verdant Duel. In a dark green woodland two opposing knights in profile meet, one in moss-green and one in silver, at close quarters. Their two blades cross in an X at the center, a single glint of sunlight on the steel, a dark arch of living ivy. Deep forest-green ground, rich warm highlights.
```

### R04 · R05 · R06 · R07

```text
All four are of the Khanate of the volcanic steppe. Dark oxblood skies, warm side-light, red fabrics and antique bronze.
UPPER LEFT: Slant Spearman. A proud adult anthropomorphic leopard woman in red scaled armor, scarlet plume, feline profile facing left. Her long spear cuts gracefully across the foreground on a diagonal from bottom right to upper left, its leaf-shaped head catching the light.
UPPER RIGHT: Linebreaker. A powerful snow white lion warrior with a scarlet crest, pale mane blowing in the wind, icy eyes glaring to the right past the curve of a huge bronze crescent axe. Weathered red cloak, white muzzle and dark nose, no crown.
LOWER LEFT: Siege Behemoth. A gigantic armored woolly mammoth charging through the dust, seen head on, dark shaggy russet fur, two long ivory tusks banded with brass, red ceremonial drapery. A dwarven turret strapped atop the animal. Golden light on long curling tusks.
LOWER RIGHT: Ember Lance. A single long, sharp, diamond-like sliver of white-hot flame in flight across a dark oxblood sky. Strong dynamic diagonal. The glowing spear-shaped point flies towards the lower left, a slender streak of liquid gold fading into a thin curling trail of scarlet smoke behind it. No person or hand.
```

### R08 · R09 · R10 · R11

```text
All four are visions of fire magic with the depth of a classical Romantic landscape painting. Muted oxblood skies luminous with flames, warm golden highlights on red-brown grounds. No portraits or animals. Give each a unique, strongly readable composition.
UPPER LEFT: Worldfire. An eclipse high in a black and red sky. A mighty straight vertical column of pure white and gold fire descends from that black sun onto a distant mountain, consuming the horizon. Silhouettes of tiny ancient towers in the foreground. A sublime biblical scene.
UPPER RIGHT: Fireball. Close view of a single massive perfectly spherical ball of roiling incandescent orange fire flying toward us, a curled plume of ochre flame winding behind it against nearly black clouds. One brilliant glowing orb in the center.
LOWER LEFT: Impact Ember. A black-armored knight in a flowing burnt red cloak flung backwards to the right by a dramatic fiery burst sweeping in from the left. A powerful side-lit close view of the knight arching back in mid-air against a fan of golden coals and deep smoke.
LOWER RIGHT: Crimson Storm. A huge sinuous twisting red tornado of flame and smoke sweeping across a tiny ruined citadel at night. One fork of pale lightning. A dark funnel spiraling down from a vast crimson storm cloud, curling in an S shape toward the earth.
```

### HERO_GREEN · G01 · G02 · G03

```text
All four are in the deep dark forest green and honey gold of the reference stag.
UPPER LEFT: Verdant Sage. Serene regal adult dryad queen with warm olive skin, rich dark green tresses threaded with white blossoms, a delicate gilt branch diadem with a single radiant amber gem on her brow casting a gilded light. A sweeping leaf green mantle. Looking up to the left in three-quarter view.
UPPER RIGHT: Sapling Scion. A small, endearing living sapling creature of twisted warm wood perched on a mossy log. A curly sprig with three large fresh pale green leaves growing from its head. Expressive face with two intelligent big golden eyes.
LOWER LEFT: Grove Warden. An upright mysterious forest ranger, face entirely hidden by a striking pale carved wooden owl mask with large dark eye holes. Hood of layered deep green leaves, sweeping mantle of dark forest green, turning to the right.
LOWER RIGHT: Verdant Behemoth. A huge roaring tawny brown bear, wet nose and bright gold eyes, with boulder armor draped in moss and a few wild ferns growing from its shoulders. Strongly side-lit face. Massive and majestic.
```

### G05 · G06 · G07 · G12

```text
All four with the somber near-black forest-green background of the reference stag and jewel-like moss and olive tones.
UPPER LEFT: Titanbough Elder. A living ancient oak. Close-up of the monumental face of a sentient tree with wise, deep-set amber eyes, brows carved of rugged knotted dark bark, a beard of tangled roots and pale lichen, and a crown of high branching boughs with fresh leaves. Large and powerful.
UPPER RIGHT: Thorn Guardian. A stern and rugged olive-green skinned male bramble spirit with angular features. His shoulders and collar are encased in a wild wreath of giant sharp black thorns, a few tipped with ruby red. Harsh profile, dark cropped hair like spikes, rim of golden light.
LOWER LEFT: Divine Bough. Noble elven paladin, with luminous fair hair, in a leaf-shaped suit of ivory and gold armor, looking up to the left from behind a large round shield of finely intertwined living golden branches, a luminous green gem in the center. Radiant side light.
LOWER RIGHT: Renewing Prayer. Close portrait of a lovely adult dryad with long chestnut hair draped in an emerald green veil. Eyes closed, leaning forward in profile with hands pressed together in prayer near her lips. A few bright translucent new green leaves and a golden shaft of healing light illuminate her gentle face.
```

### G08 · G09 · G10 · B10

```text
UPPER LEFT: Battlebloom. Straw-gold light on an elegant adult flower elemental rising from a great blooming peony. Her serene dark bronze face and shoulders framed by a magnificent spreading crown of pink and ivory petals. Deep emerald green background.
UPPER RIGHT: Canopy Elder. Noble elderly male forest elf with a long silver beard, pointed ears, a simple crown of golden branches. He looks down benevolently over the green stone atop a carved staff. Dark green robes with highlights of ochre, deep forest green background.
LOWER LEFT: Verdant Blessing. An exquisite still life of two cupped hands holding dark earth from which one radiant seedling grows. Three broad translucent green leaves tipped with dew catch a shaft of warm golden sunlight. Hands strongly lit, centered, no face. Deep green background.
LOWER RIGHT: Tactical Recorder. Blue academy, deep blue ground. A studious adult auburn-haired woman in a high collared navy-blue silk uniform. She wears a golden monocle and is poised with a long ivory quill over a celestial chart of tiny stars connected by fine gold lines. A few glints of cool reflected blue light on her intent face. No readable letters.
```

### HERO_BLUE · B01 · B03 · B08

```text
All four are from the blue academy of light. Rich midnight blue and white pearl, accents of antique gold.
UPPER LEFT: Refraction Master. A handsome, imperious mature male archmage with long silver hair, trimmed short beard, calculating gaze, simple golden diadem, raised collar of dark ultramarine silk. A single small hovering glass triangle refracts a sliver of iridescent light by his cheek. Looking to the right.
UPPER RIGHT: Refraction Swap. Two different silhouetted figures in cobalt and golden cloaks passing one another in opposite directions through a translucent blue mirror, their two fluttering silk cloaks flowing in a clear S-shaped swirl. Twin figures exchanging places, mysterious, bright vertical shaft of light between them. No portrait.
LOWER LEFT: Silencing Insight. An enigmatic adult woman in a midnight blue velvet hood edged in gold, closed eyes, lit on one side by a cool violet glow. A single pale finger held vertically to her lips shushing the viewer. Front view.
LOWER RIGHT: Inversion Pull. Dark haired athletic young adult male mage in a deep blue robe, hair tied in a topknot, leaning back as he pulls a taut bright icy-blue tether with his massive gilded gauntlet. His strong face and fist caught in the cool light, rich chiaroscuro.
```

### B04 · B05 · B06 · B07

```text
All four in deep midnight blue with touches of light blue, indigo silk, cool violet and hints of gold leaf.
UPPER LEFT: Forced Refraction. A close view of a dark armored warrior in a blue cape being swept to the right by a fan of sharp, angular pale-blue rays refracted in a giant triangular prism of brilliant clear glass. The armored figure is thrown off balance, cloak streaming, startlingly bright silvery light on one side.
UPPER RIGHT: Null Erasure. A stark black circle in a violet night sky, with a narrow ring of pale lavender light at its rim. A small cloaked human figure seen from the back at the lower edge of the void, dissolving into a few sweeping strokes of dark pigment, being swallowed by the abyss. Minimal, ominous.
LOWER LEFT: Warp Apprentice. Close portrait of a joyful young adult woman with short windswept deep blue hair and billowing ivory scarf leaning forward, bursting out of an arched doorway of turquoise light. Hopeful upturned smiling face, blue silk clothes.
LOWER RIGHT: Memory Scholar. An elderly black male scholar with silver wire spectacles, a splendid white beard, and a midnight blue scholar's cap reading from an open ancient book. Two large, luminous sky-blue butterflies rise up from the book, softly lighting his absorbed face. No legible writing.
```

## 破阵

破阵的 15 张可构筑卡与 1 张衍生随从也用内置 imagegen 生成。使用同一张 E 组四宫格作为参考图，沿用上方共同提示词，每张原图直接作为一份 1254 × 1254 图集。下列顺序对应左上、右上、左下、右下。

### [R12 · R13 · R14 · R15](../assets/cards/stampede.png)

```text
All four for the Khanate of the volcanic steppe. Oxblood, vermilion and gold light.
UPPER LEFT: Emberhoof Vanguard. A magnificent dark bay stallion at full gallop, noble head in profile flying toward the right, flared nostrils, wild copper mane swept back like fire, crimson tassels streaming from an antique golden bridle, no rider. Dark red dust.
UPPER RIGHT: Ironmane Champion. A huge anthropomorphic wild boar with ivory tusks and angry amber eyes in burnished bronze scale mail, throwing back his head to roar a challenge. A dark bristling crest and folds of scarlet silk. Strong frontal silhouette.
LOWER LEFT: Breach Herald. A weathered female dwarf with dark auburn braids in a crimson wool cloak blowing an enormous curved pale ram's horn with bronze bands. Strong profile facing left, eye intent, a single shaft of amber sunlight on the horn.
LOWER RIGHT: Searing Heart. A dramatic close still life. A dark burnished antique breastplate on an empty stand, a blazing white-gold sunbeam slants down from the upper left and punches a single molten hole through the center, glowing trails of hot orange light. No person, no gore.
```

### [G13 · G14 · G15 · WOLF](../assets/cards/moonwood.png)

```text
All four in the deep shadowed emerald forests of the Verdant Council. Fern green, touches of honey gold, cool silvery light.
UPPER LEFT: Mossback Tortoise. The massive wise craggy head of a giant land tortoise, looking right, leathery amber eye, a huge segmented shield-like stone shell thick with soft moss, a few curling green ferns growing on the shell. Grandeur and weight.
UPPER RIGHT: Moonwood Matriarch. A regal adult white she-wolf in profile, head tipped back and howling, a mane of moonlit ivory fur flowing over her chest. A large pale crescent moon shining through deep forest green mist behind her. No other wolves.
LOWER LEFT: Bark Singer. A noble dark-skinned adult elven woman with high cheekbones, pointed ears and close-cropped curls, lifting her chin to sing. Warm light glides over her face and the intricate, natural overlapping plates of burnished golden bark growing over her emerald mantle.
LOWER RIGHT: Moonwood Pup. One endearing small silver-grey wolf cub looking straight at us, bright amber eyes, round young features, big soft ears and dark nose, one oversized paw on a bed of vivid green moss. A leafy glade, dark forest ground.
```

### [B11 · B12 · B13 · B14](../assets/cards/reflections.png)

```text
All four from the academy of light. Rich midnight blue backgrounds, indigo silk, icy pearly light and restrained accents of gold.
UPPER LEFT: Lightfoot Courier. A young adult male messenger with windblown black curls, laughing and turning to glance back as he runs, cobalt scarf flying behind him, pressing a cream letter sealed with a gold seal to his chest, strong diagonal silhouette, no lettering.
UPPER RIGHT: Shard Adept. A formidable mature female mage with severe angular features and long jet black hair in a high knot, midnight silk and silver collar. Staring out at us from behind two large levitating razor-sharp mirror shards catching the light, reflected fragments of one intense eye.
LOWER LEFT: Brittle Prism. Stark still life of a single luminous, thick triangular prism of blue crystal, a bright branching fissure of white light splitting it in half, a few clean fragments breaking away. Deep ultramarine background. Minimal and iconic.
LOWER RIGHT: Tidal Prison. The dark silhouette of a cloaked magician encased upright in a broad jagged spike of translucent silver-blue ice rising from the churning waves. Cool slanting white light through cracks in the great glacier, frozen spray, a deep indigo storm sky.
```

### [R16 · G16 · G17 · B15](../assets/cards/rally.png)

```text
UPPER LEFT: Anthem of the Steppes. A huge scarlet silk battle standard with a golden sun disc emblem billowing high above a row of distant riders silhouetted against a magnificent fiery sunset. Glowing edges, dark red and gold clouds, no letters or symbols apart from the plain sun disk.
UPPER RIGHT: Briar Bastion. Close view of a heroic adult elven guardian facing left, half hidden behind a broad circular emerald shield formed by twisting dark thorn branches with bright green leaves and a single glowing amber stone at its heart. Deep forest green ground.
LOWER LEFT: Call of the Pack. Exactly two powerful silver-grey wolves racing together toward the viewer, one leaping down from a mossy log, the other charging alongside, their bright eyes and fur caught in a shaft of moonlight through deep green forest mist. Close and dynamic.
LOWER RIGHT: Divided Tides. A magical still life. An open ancient book with parchment pages on a dark lectern, two great contrasting curls of pale blue seawater rise out of the binding and divide to left and right like beating wings. A glint of gold, rich midnight blue ground. No writing.
```

## 场景

两张背景分别用内置 imagegen 生成，游戏在绘制时叠加文字和交互控件。

### [浮空城](../assets/citadel.png)

```text
Use case: stylized-concept. One panoramic 16:9 widescreen, full-bleed museum-quality classical fantasy oil painting on linen for the original game Prismfront. Old master chiaroscuro, the grandeur of a nineteenth-century Romantic landscape, luminous dark masses, pearly shafts of raking light, subtle visible natural bristle strokes, scumbled mist and broken impasto highlights on warm ground. Noble, deeply atmospheric and haunting, grounded believable architecture. Midnight Prussian blue, warm ochres and raw umber, antique gold, muted vermilion. A real handmade canvas from edge to edge. No digital VFX, no modern objects, text, lettering, signatures, cards, diagram, HUD, UI, border or framing. Illustrate the great floating citadel of the ancient empire suspended over a sea of clouds. The left 38% of the entire painting is quiet black-blue shadow inside a ruined monumental stone arch, a weathered pillar overgrown with dark ivy, deep shadow and very little detail for menu text which will be added later. All the light and spectacle is on the RIGHT: high above a city of warm ivory spires, a huge translucent, sharply faceted tall diamond-shaped glass prism levitates, its bright core positioned at 72% across and 29% down. It is encircled by two fine elliptic ancient golden astronomical rings. A single shaft of soft, pearly sunlight passes through this prism, splitting into three delicate rays of vermilion, malachite green and sapphire light, subtly tinting the silver clouds. Under it an exquisite island of Italianate towers and domes on a single crag suspended in midair, thin waterfalls plunge into the mist. Golden light kisses the spires. Shadowed distant mountains lost in the romantic towering clouds. A few tiny birds for scale. Strong silhouette, restful dark shadow, luminous warm detail, a sense of longing and wonder. No people.
```

### [暮色战场](../assets/arena.png)

```text
Use case: stylized-concept. One panoramic 16:9 widescreen, full-bleed museum-quality classical fantasy oil painting on linen for the original game Prismfront. Old master chiaroscuro, the grandeur of a nineteenth-century Romantic landscape, luminous dark masses, pearly shafts of raking light, subtle visible natural bristle strokes, scumbled mist and broken impasto highlights on warm ground. Noble, deeply atmospheric and haunting, grounded believable architecture. Midnight Prussian blue, warm ochres and raw umber, antique gold, muted vermilion. A real handmade canvas from edge to edge. No digital VFX, no modern objects, text, lettering, signatures, cards, diagram, HUD, UI, border or framing. A magnificent abandoned battlefield of the fallen empire at dusk, view from a broken marble terrace across a valley of ruined aqueducts, distant domes and jagged mountains half submerged in steel blue mist. A broken sky with a golden rift through dark stormclouds sends one oblique beam from upper left into the mist across the distant valley. Place the glowing amber horizon at ONE THIRD down from the top. Tiny half-buried stone spires and an immense shattered ring rise beyond dark hills in the distance. At the extreme LEFT edge only, a monumental weathered column and a long torn vermilion war standard hanging down into view with warm gold embroidery of a simple empty diamond; at the extreme RIGHT edge a matching beautiful ultramarine blue banner beside a ruined pillar. Both banners hang within the outermost ten percent, catching a muted glimmer of light on silk. A small fire in a bronze brazier on each far side at mid height casts ochre highlights on broken stone. The central space is a continuous open landscape of atmospheric distance, quite dark, broad simple forms, no figure. In the lower half, a dark empty flat ancient stone terrace with a worn circular inlay in deep twilight shadow. Allow overlays to remain legible; keep the top sky very dark and the foreground in shadow. No characters, no game board grid. The painting itself is the entire scene.
```

## 英雄专属卡

12 位新英雄、27 种新专属卡和灵芽共用 10 张四宫格图集。用内置 imagegen 以 [stampede.png](../assets/cards/stampede.png) 为画风和布局参考，下方共同提示词后依次追加每组的场景描述。四格顺序对应左上、右上、左下、右下。

```text
Use case: stylized-concept. Make a new edition of the supplied original Prismfront art atlas. Keep EXACTLY its layout, style, surface, raking light and subject scale. Repaint every quadrant with the NEW subjects listed below. This is a square 2 by 2 grid of four independent square full-bleed oil paintings touching at exact 50% centerlines. NO gutters, borders, frames, grid lines, text, letters, signatures, watermarks or UI. No subject from the old atlas should reappear.
Classical fantasy painting on linen, intimate old master chiaroscuro, sculptural anatomy, natural hair, soulful gazes, deep luminous darks, restrained gold impasto accents. A pearly shaft from the upper left lights each subject, bold close silhouettes centered in their own square legible even at thumbnail size. Avoid busy background detail, sparkles and modern digital effects.
```

### [HERO_FALCON · HERO_FORGE · HERO_BREACH · HERO_SUN](../assets/cards/khanate.png)

```text
Portraits of four very different legendary heroes of the volcanic steppe. Rich oxblood, crimson silk, antique gold.
UPPER LEFT: The Falcon Marshal. Fearless young adult steppe horsewoman with tawny skin, black windblown braids, scarlet cloak, a bronze winged headband. In three-quarter view looking sharply over her shoulder to the right. Beside her one small red falcon, wings folded.
UPPER RIGHT: The Cinder Castellan. A monumental elder dwarf, white-hot light glows up from below onto a soot-dark craggy face, great square black beard bound with two gold bands, heavy blackened iron crown shaped like fortress battlements, rich scarlet shoulders. Glaring down to the left.
LOWER LEFT: The Breach Lord. A proud anthropomorphic rhinoceros warlord, a huge single pale horn, grey weathered skin, great golden earring, a gilded steel gorget under a flowing red mantle. Profile facing right.
LOWER RIGHT: The Sun Oracle. An imposing dark-skinned adult priestess with a smooth shaved head, an ancient hammered gold sun disk halo glowing behind her, thin streak of red paint down her chin. Eyes lifted to golden fire reflected on her cheek. Crimson ceremonial robes.
```

### [HERO_DUEL · HERO_BRIAR · HERO_MOON · HERO_SPRING](../assets/cards/council.png)

```text
Portraits of four very different legendary heroes of the deep forest. Black emerald green, moss, amber, touches of ivory.
UPPER LEFT: The Wild Duelist. A magnificent male anthropomorphic black panther, upright and regal, proud green eyes, fine whiskers, wearing flower-engraved gilded green plate armor and a laurel diadem. In three quarter view looking to the right.
UPPER RIGHT: The Briar Duchess. Stern adult warrior queen with deep olive skin, high cheekbones and intense amber eyes, a spreading crown of twisting black thorns with crimson berries, hunter green cloak and verdigris plate. Nearly front view.
LOWER LEFT: The Moonwood Caller. Noble mature elven man with long loose silver hair and a cropped beard, wearing a thick white wolf pelt mantle, head of wolf clearly visible over one shoulder, small crescent silver crown. Strong profile looking left in cool shaft of moonlight.
LOWER RIGHT: The Everlasting Spring. An elderly dryad with kind eyes, a gentle smile and sun-dark wrinkled skin, white hair swept up into a beautifully twisted bun interwoven with white magnolia flowers. Holds a delicate glowing green bud near her face. Deep leaf green silk.
```

### [HERO_STAR · HERO_VOID · HERO_MIRROR · HERO_FROST](../assets/cards/academy.png)

```text
Portraits of four very different legendary heroes of the floating academy over the sea. Deep midnight blue and indigo silk, antique gold, silver and pearl.
UPPER LEFT: The Celestial Archivist. A confident, middle-aged woman with warm brown skin, round brass spectacles and dark curls piled high with a few gold pins, looking up past a golden armillary sphere. Cobalt collar, starlight in her eyes.
UPPER RIGHT: The Void Arbiter. A stern and imposing figure, face completely veiled by a smooth silver mask with long angular closed eyes and a single tiny black circle set in its brow. A high midnight blue hood trimmed in antique gold. A distant solar eclipse frames the head. Symmetric and mysterious.
LOWER LEFT: The Mirrorsea Envoy. Handsome young adult merman with sea-blue skin, luminous eyes, swept-back black hair, delicate high translucent fin ears and a silver diadem of angular mirrored crystals. Turning to the left towards a shaft of cool light. Navy silk mantle.
LOWER RIGHT: The Frost Regent. Imperious mature queen with long white hair swept to the right by icy wind, wearing a dramatic diadem of long translucent blue icicles, a rich Prussian blue robe and ermine collar. Quiet profile looking down, pale aquamarine light on her face.
```

### [R17 · R18 · R19 · R20](../assets/cards/flank.png)

```text
Four paintings for the steppe cavalry. Vermilion and deep umber grounds, glints of brass and sunlight.
UPPER LEFT: A single massive ceremonial war drum at an angle, oxhide stretched over crimson lacquer, bronze lion relief ornament on the side and two padded mallets rebounding in a burst of golden dust. Dramatic still life, no people.
UPPER RIGHT: A tawny kestrel with fierce dark eyes and a tiny scarlet silk pennant tied to one leg in a spectacular diagonal dive down to the LEFT, close view of its head, wings and talons, on a dark vermilion ground. No rider.
LOWER LEFT: A powerful golden cheetah with black tear stripes leaping to the RIGHT, long red ribbons trailing from a bronze collar. Close portrait, mouth open, spotted golden fur, dark crimson dust.
LOWER RIGHT: A tiny red-cloaked rider on a dark steed dragged sideways to the LEFT by an immense curling breaker of bronze-red sand. Sweeping diagonal, dark red sky, glinting sand against dramatic shadows.
```

### [R21 · R22 · R23 · R24](../assets/cards/caldera.png)

```text
Four paintings of volcanic sorcery, oxblood and nearly black skies, molten gold, deep red.
UPPER LEFT: A colossal animated iron furnace golem whose riveted iron head and shoulders resemble a smoky fortress. Two eyes of molten fire and a blazing slatted furnace opening in its chest. Seen from below, monumental portrait.
UPPER RIGHT: Volcanic bombardment. One enormous rough incandescent lava rock trailing a broad plume of smoke as it falls diagonally toward a dark medieval red stone battlement. A scattering of glowing smaller rocks, raking evening light.
LOWER LEFT: Cinder Raven. A single black raven, with the tips of its long dark feathers turning into wisps of copper flame. Intelligent amber eye, strong beak seen in profile, wings half raised against deep maroon.
LOWER RIGHT: Sun Keeper. A devout mature male acolyte with bronze skin, close cropped black beard and red ceremonial cowl, holding high a glowing golden brazier in the shape of a sun, light flooding his uplifted face.
```

### [R25 · G18 · G19 · G20](../assets/cards/oath.png)

```text
Upper left is the last red spell, the next three belong to the ancient woodland, dark forest green grounds.
UPPER LEFT: A magical sun brand. Close-up of the back of a clenched dark iron gauntlet, an incandescent golden sun disk with short rays branded into it, glowing through the seams against a deep crimson-red background. No face.
UPPER RIGHT: A woodland enchantment. Three slender saplings twisting together into a single intricate knot with three branches crowned in luminous spring leaves, vivid yellow sunlight catching their tips against a near black green ground.
LOWER LEFT: A proud anthropomorphic golden spotted leopard champion, moss-green silk over one shoulder, polished bronze laurel on brow, leaning low and ready to pounce. A bright green jungle behind in deepest shadow.
LOWER RIGHT: An angry wild porcupine. Close expressive view of the bristling animal, a huge fan of ivory and black quills standing on end, a few green leaves caught in it, dark mossy ground, warm backlight.
```

### [G21 · G22 · G23 · G24](../assets/cards/thicket.png)

```text
Four paintings from the deep forest. Moss green, malachite, amber and golden leaf.
UPPER LEFT: A rugged, broad-shouldered adult male elf with a dark ginger beard and a high green hood, bracing a large kite-shaped shield made from braided willow over one shoulder. Side view, dramatic chiaroscuro.
UPPER RIGHT: A single huge green thorn vine rising in an arch to form a thorny crown around a glowing golden amber stone in the center. Dew on tender leaves, dark olive shadows, still life.
LOWER LEFT: A graceful young roe deer with a white-spotted gold coat lowering her head to drink at a sunlit forest pool. Gleaming droplets and a small white flower against the lovely animal's ear. Enveloping green shadows.
LOWER RIGHT: A jovial old orchard spirit, wrinkled applewood face with a crooked smile and moss beard, two small branches growing like antlers and heavy with white blossoms. He offers a single luminous green seed in bark hands. Dark fern forest.
```

### [G25 · BUD · B16 · B17](../assets/cards/solstice.png)

```text
Two forest subjects in deep emerald and two magical subjects in midnight blue.
UPPER LEFT: A great wave of delicate tiny white wildflowers breaking like a crest in a dark meadow and sweeping into a sunlit clearing, golden dawn through ancient oaks, rich green, painterly romantic landscape. No people.
UPPER RIGHT: Budling. One tiny, adorable living flower bud, round pale green face and two curious big dark eyes, nestled in a little calyx of green leaves, huge pink-tipped white bud on its head. Sunlit dew on dark moss, portrait.
LOWER LEFT: Return Current. A lone adult robed magician in a cobalt cloak gliding toward the LEFT on a great arc of luminous silvery-blue water curving back on itself. Dark sapphire dusk, a single gold clasp and spray lit by moonlight.
LOWER RIGHT: Star Kite. A magical origami crane folded from luminous ivory parchment diagrammed with fine golden constellations, wings outstretched against midnight blue clouds. One trailing dark blue ribbon, no text or letters.
```

### [B18 · B19 · B20 · B21](../assets/cards/archive.png)

```text
Four paintings of blue magic on very deep ultramarine grounds, metal gold highlights and spectral indigo.
UPPER LEFT: A celestial astrolabe of chased gold on blue velvet, its central sapphire shining and projecting one great stylized eight pointed silver star. Close and luminous still life, no writing.
UPPER RIGHT: A stern middle-aged East Asian male scholar with swept black hair, navy high-collar robe and an elegantly long silver ear cuff. Looking toward a narrow floating vertical crack of pale violet light, finger poised before it. Dark indigo ground.
LOWER LEFT: The Endwalker. A menacing apparition in a trailing blue-black cloak with an empty impenetrably dark hood, pale silver shoulders and thin skeletal hands surrounding a tiny violet eclipse. Strong silhouette, deep shadow.
LOWER RIGHT: The Ring of Silence. A single enormous luminous silver ring spreading horizontally in the night over three tiny dark figures standing side by side on a rocky ridge. Flowing ink-blue fog below, the last of a bright light above, haunting Romantic landscape.
```

### [B22 · B23 · B24 · B25](../assets/cards/winter.png)

```text
Four paintings of the ice court. Midnight blue grounds, vivid gold highlights, luminous silver-blue ice and indigo.
UPPER LEFT: The Mist Acolyte. A young adult elf woman in a cobalt velvet cowl lined with white fur, short white curls, exhaling a curl of frosty air from pursed lips into her cupped hands, profile to the right.
UPPER RIGHT: A gigantic armored polar bear guardian with pale blue eyes and antique silver shoulder armor inset with a large sapphire, frosted breath on its muzzle. Three quarter view roaring toward the left, dark blue background.
LOWER LEFT: A circular wave of great translucent ice spires exploding up around three distant cloaked figures on a frozen lake at midnight. Moonlight on razor sharp facets, deep Prussian blue, powerful sweeping landscape.
LOWER RIGHT: A single six-pointed star of ice in a night sky, deep sculpted crystalline facets, one corner trailing a swift serpentine tail of blue-white frost. Silver and deep indigo, minimal and iconic. No other objects.
```

## 三色联动

30 张新专属卡使用内置 imagegen 绘制，以 [oath.png](../assets/cards/oath.png) 为画风和构图参考。前七张图集共用下方提示词，再分别追加各自的场景描述。四幅画按左上、右上、左下、右下排列。最后一张为横向两格，列出完整提示词。

```text
Use case: stylized-concept. Original Prismfront fantasy strategy game card art. Repaint this reference art atlas with FOUR entirely new subjects. The input is a guide to surface, palette, legibility and exact layout only. Keep the square, full-bleed 2 by 2 grid. Four separate SQUARE paintings meeting precisely at the horizontal and vertical 50% centerlines. NO gutter, border, frame, vignette edge, UI, icon, letters, signature, text, logo or watermark. No subject or light crosses from one painting into another. All four must be different.
Old master fantasy oil paintings on linen, raking pearly light from the upper left, deep luminous shadows, sweeping naturalistic brushwork and spare impasto glints at the focal point. Readable at postage stamp size, intimate close composition with one strong central silhouette filling its square, keep the top left uncluttered, no busy landscapes. Restrained and dramatic. No modern objects, no digital effects.
```

### [R26 · R27 · R28 · R29](../assets/cards/cavalry.png)

```text
Four paintings in warm antique bronze and scarlet against deep oxblood and volcanic smoke.
TOP LEFT: A noble chestnut stallion racing into the wind, close head and powerful neck. Streaming copper mane, gilded bridle with fresh green laurel, broad white blaze, dark scarlet cloth tossing to the right. Face toward left, soulful bright eye. No rider.
TOP RIGHT: A great curling golden ox horn engraved with clouds, wrapped with a rich red silk cord and one long flowing azure tassel in a fierce golden beam of dawn. Dynamic diagonal still life against dark crimson, no person.
BOTTOM LEFT: A peregrine falcon banked sharply to the right. Amber eye, striped falcon face, swept wings, streak of scarlet plumage and a blue jewel on the leather collar. Talons tucked, a bold fast profile in flight.
BOTTOM RIGHT: Enormous crimson and gold pinions of a rising firebird arc around a sprouting green branch, an uplifting fan of luminous feathers sweeping toward the right in the golden light. No birds' heads or people.
```

### [R30 · R31 · R32 · R33](../assets/cards/breach.png)

```text
Four paintings of the volcanic steppe with oxblood skies and antique bronze.
TOP LEFT: An immense dark ram with gilded curled horns lowering its powerful head to charge, wreath of green bay leaves caught in its hammered brass headpiece, fiery breath and red pennant.
TOP RIGHT: A domed ancient forge of black basalt splitting open in a burst of molten golden cinders. Falling embers arc outwards to either side. One vivid blue-white spark in the heart of the blast.
BOTTOM LEFT: A noble red-furred bison bellowing, scarlet knotted cloth and copper rings woven through its iron-grey bearded mane, oxlike horns and golden eyes, three-quarter profile lit against deep terracotta clouds.
BOTTOM RIGHT: A low angle view along a deep zig-zag fissure of incandescent red-orange lava opening across black volcanic stone towards a distant ridge. A jagged bolt of ice-blue lightning shoots down into the middle of the rift.
```

### [R34 · R35 · G26 · G27](../assets/cards/sunrise.png)

```text
TOP LEFT: A proud red fox with luminous golden eyes turning back to look at us, copper fur outlined against a blazing solar corona, a green sprig behind its ear, crimson sky.
TOP RIGHT: The shattered sun. Centered in a smoky scarlet sky, a white hot golden disc split down the middle by a brilliant blue icy crystalline sliver. Pieces of the disc glow incandescent yellow and scatter apart, bold and almost abstract.
BOTTOM LEFT: A brilliant emerald hummingbird hovering beside a white bellflower with a single pearl-like blue dewdrop. Its tiny fanned tail and shimmering blue throat catch the slanting sun in a dark green wood.
BOTTOM RIGHT: A loop of twisted green ivy, flourishing with thick fresh leaves and vivid scarlet dancing ribbons, billowing around a bronze oak leaf brooch in a glade. A shaft of golden light and a deep forest-green background.
```

### [G28 · G29 · G30 · G31](../assets/cards/briars.png)

```text
Four forest scenes with muted deep green shadows, honey gold light.
TOP LEFT: An extraordinary giant emerald praying mantis raising its two leaf-like forelimbs like a duelist in a poised stance. A ruby-red silken sash tied at the shoulder, triangular face with startlingly alert eyes.
TOP RIGHT: In the depths of a mossy green forest, a glowing silver crescent moon reflected at the center of an intense turquoise pool, bold circular ripples spreading around a single vertical glimmer of light. Fern fronds frame the water.
BOTTOM LEFT: An enormous moss-green horned lizard with rough natural thorny scales, amber eye, bristling ivory spines. A single rose in bloom and tiny dark blue blossoms curl around his back as he looks sternly to the right.
BOTTOM RIGHT: A floating circular crown of intertwining thorny vines bound with crimson ribbons, one glorious red rose in front. Dark green shadows, distant sunlight on the vicious looking thorns and a hint of green leaves.
```

### [G32 · G33 · G34 · G35](../assets/cards/verdure.png)

```text
Four oil paintings of old moonlit woods and sunlit glades.
TOP LEFT: A solitary elegant adult elven tracker with warm brown skin and raven-black hair. His serious weathered face in three-quarter view framed by a dark leaf-green cloak and a wolf-pelt hood, grey wolf ears above the brow. Red jasper clasp on his cloak.
TOP RIGHT: A luminous large silver full moon over a dark emerald pine forest. Hugging the tops of the silhouetted pines, a sweeping, distinct, dome-like arc of beautiful blue-green northern lights covers the whole valley.
BOTTOM LEFT: A great honey-colored bear, gentle, seated in deep forest shade, turning his broad face up into warm sunlight. A wreath of pink and red wild peonies with golden centers rests around his neck.
BOTTOM RIGHT: Close view of one fresh green two-leaf sprout rising in a beam of pale golden sunlight, a single fat luminous raindrop rolls from the near leaf. Strong silvery blue diagonal rain in the background, honey highlights on wet moss. Deep green shadows.
```

### [B26 · B27 · B28 · B29](../assets/cards/orrery.png)

```text
Four scenes of the midnight-blue academy with silver and sapphire accents.
TOP LEFT: A sable marten with gleaming dark-brown fur and a pale bib peering through a cobalt-blue oval glass hoop. A long vermilion streamer curls over one side, its whiskers and eyes catch the light, snout protruding in front of the hoop.
TOP RIGHT: Two tall silver oval hand mirrors turned towards each other above a dark blue lake, reflecting the light of the same bright star. One emerald ivy tendril winds around both handles. Deep ultramarine, silver leaf and green.
BOTTOM LEFT: A silver barn owl with heart-shaped face and speckled wings peering down from a golden armillary sphere. Fresh ivy drapes along the lower arc. Moonlight on tawny feathers, near-black indigo behind.
BOTTOM RIGHT: An intricate celestial orrery of bright gold and copper with two nested elliptical orbits crossing on the diagonal. A striking red planet and a smaller pearl-like blue one in conjunction against the midnight blue sky. No markings or writing.
```

### [B30 · B31 · B32 · B33](../assets/cards/undertow.png)

```text
All four scenes are in deep navy and midnight blue, illuminated by pearly silver.
TOP LEFT: A slim black cat with sharp golden eyes, framed by a hood and mantle of lapis blue velvet. A little red wax seal on a silver chain hangs from its collar. Ears high, eyes staring directly at the viewer.
TOP RIGHT: A deep blue velvet curtain flowing across a quiet, empty arcaded stone cloister, suffused by the light of the moon. An emerald vine with white flowers curls across the fabric. One strong diagonal from bottom left to upper right.
BOTTOM LEFT: A majestic enormous sapphire seahorse in profile, iridescent sea-green scales and silvery mirror-like plates on its chest, curving leafy fins, little crown of shining silver spines, caught in swirling shafts of light beneath the sea.
BOTTOM RIGHT: A surging deep blue wave smashing into a round silver mirror. Large sharp silver shards fly upwards dramatically, reflecting sunset red. One twisting sweeping wave crest and the broken circle of glass dominate the picture.
```

### [B34 · B35](../assets/cards/glacier.png)

```text
Use case: stylized-concept. Original Prismfront fantasy strategy game card art. Repaint this reference art atlas with TWO entirely new subjects. The input is a guide to surface, palette, legibility and exact layout only. Use a wide LANDSCAPE 2:1 aspect ratio canvas. Exactly TWO independent SQUARE paintings side by side, in ONE ROW meeting at the 50% vertical midline. NO gutter, border, frame, vignette edge, UI, icon, letters, signature, text, logo or watermark. No subject or light crosses from one painting into another. Both must be different.
Old master fantasy oil paintings on linen, raking pearly light from the upper left, deep luminous shadows, sweeping naturalistic brushwork and spare impasto glints at the focal point. Readable at postage stamp size, intimate close composition with one strong central silhouette filling its square, keep the top left uncluttered, no busy landscapes. Restrained and dramatic. No modern objects, no digital effects.
LEFT: A magical white arctic hare bounding across deep blue snow, intense blue eyes, long white ears swept back, tiny fresh emerald leaves woven through a collar of blue silk, silver rim light on warm fur. Against midnight-blue shadow.
RIGHT: A heavy six-pointed geometric ice crystal of translucent pale blue frost suspended before a backdrop of deep indigo. Two dramatic vivid orange flame plumes burst outward to the left and right. The crystal dominates the center, dazzling light caught inside its facets.
```

## 新英雄与专属卡 · Rising

内置 imagegen 生成的 8 张图集各有 4 行 4 列。每张图集使用下面的共同提示词，加上各自的场景描述。按行从左到右列出启用的 15 张卡，最后一格留空不用。游戏用 [CardLibrary](../ui/CardLibrary.cs) 取样，官网用同一张英雄图集的 WebP 副本。

```text
Create one square high-resolution card-art atlas for Prismfront, an original fantasy game. EXACT 4 columns by 4 rows, SIXTEEN SEPARATE equal square oil paintings edge to edge. Edges touch precisely at 25%, 50%, 75% of the canvas, perfectly aligned rectangular lattice, zero gutters. No lettering, numbering, frames, text, captions, borders, signatures or UI. Every square has just one bold subject, dramatic close crop, centered focal point readable at thumbnail size, no overlap. Museum-quality classical oil paintings on linen. Old master chiaroscuro, deep near-black grounds, rich warm side-light from upper left, sculptural believable anatomy, expressive and dignified. Luminous dark shadows, impasto glints at the focus, elegant broad brushstrokes. Each is a different composition. No cartoon or 3D CGI. In reading order, left to right:
```

### [rising](../assets/cards/rising.png)

HERO_TIGER · HERO_RIDER · HERO_BULL · HERO_KITE · HERO_LIONESS · HERO_HERBALIST · HERO_HERON · HERO_SHELL · HERO_STAG · HERO_PANTHER · HERO_ECLIPSE · HERO_SURF · HERO_CLOCK · HERO_TEMPEST · HERO_WHALE

```text
Fifteen magnificent, very distinct fantasy HERO bust portraits and one magical relic. Eyes and face near center, crop at shoulders.
Row 1, oxblood shadows and scarlet: scarred orange tiger chieftain with bronze jaw guard; black stallion centaur prince with flying black mane and red scarf; stern bison king in ornate brass armor with sweeping horns; white-headed bearded vulture lord with a scarlet feather collar.
Row 2: red leonine queen in profile, golden crown lit by sunrise on red background; moss green hooded elder woman herbalist smiling with a small glowing amber vial; regal anthropomorphic white heron dancer with jade crest and long beak against forest green; ancient giant tortoise sage with moss on shell, golden eye and emerald forest.
Row 3: emerald forest stag king wearing interwoven flowering antlers; dark forest black panther oracle with green eyes, jeweled golden circlet and emerald veil; in midnight blue a pale silver haired adult female astronomer with red crescent moon diadem; sea-blue dark skinned male tidal sorcerer with dreadlocks and curling wave.
Row 4, midnight blues silver accents: elderly timekeeper with white mustache, blue glass monocle and hood; dark-haired female storm caller in profile lit by white lightning; majestic blue humpback whale with silver constellation markings, facing up out of the sea; still life of a single gold-bound glowing blue triangular prism on dark velvet.
```

### [outliers](../assets/cards/outliers.png)

R36 · R37 · R38 · R43 · R44 · R45 · R50 · R51 · R52 · R57 · R58 · R59 · R64 · R65 · R66

```text
All sixteen paintings depict different warriors and beasts of a volcanic steppe empire, crimson fabrics, smoky oxblood backgrounds and gleaming bronze. Each is a close-up portrait.
Row 1: orange tiger cub scout; battle-scarred red-haired man roaring; black hyena with brass collar; swift roan courier horse with windswept mane.
Row 2: tawny eagle swooping in profile; smiling nomad woman rider in red scarf; boar in heavy iron barding; disciplined helmeted guard behind round bronze shield.
Row 3: horned armored ox; fierce red feathered kite bird; nomad with two curved ivory trophies; vulture with a white ruff.
Row 4: golden lion cub; red-cloaked standard bearer; golden jackal with embossed red collar; bronze roaring lion mask.
```

### [pact](../assets/cards/pact.png)

R39 · R40 · R41 · R46 · R47 · R48 · R53 · R54 · R55 · R60 · R61 · R62 · R67 · R68 · R69

```text
Sixteen SPELL paintings from a volcanic steppe empire. Dark oxblood grounds, crimson cloth, fire and molten orange gold accents, each a very distinct landscape, magical vision or artifact.
Row 1: three fiery diagonal tiger claw streaks; oath bound in two hands clasped by a red ribbon; golden liquid pouring into a bronze chalice; blazing wheel rolling at speed.
Row 2: dust storm rushing through a canyon; leaping red horse silhouette crossing an open chasm; monumental molten bronze shield; two powerful armored bulls crashing heads.
Row 3: blazing spark on an iron anvil; golden crescent slicing a red sky; blazing shower of scarlet feathers; glowing golden talon silhouetted in red smoke.
Row 4: silhouette of lioness leaping at the sunset; a blazing breach in the gates of a citadel; rich red banner billowing on a lonely peak; golden burning orb.
```

### [woodland](../assets/cards/woodland.png)

G36 · G37 · G38 · G43 · G44 · G45 · G50 · G51 · G52 · G57 · G58 · G59 · G64 · G65 · G66

```text
Sixteen creatures and allies of a woodland court. Moss green and honey gold, rain-dark ancient forest. Each is a different close portrait.
Row 1: white rabbit carrying herbs; black bear with a fern crown; smiling young adult female apothecary in leaf hood; elegant kingfisher in flight.
Row 2: long-legged small egret amid reeds; emerald green dragonfly in sunbeam; forest pangolin rolled into a ball; giant stone-faced moss golem.
Row 3: emerald armored scarab beetle; adorable living sprig of oak with tiny eyes; copper red squirrel cradling an acorn; owl with pink cherry blossom crown.
Row 4: spotted mist leopard; wary black badger; lithe masked elven scout under leaf canopy; pale emerald frog.
```

### [orchard](../assets/cards/orchard.png)

G39 · G40 · G41 · G46 · G47 · G48 · G53 · G54 · G55 · G60 · G61 · G62 · G67 · G68 · G69

```text
Sixteen fantasy scenes of green woodland court, dark evergreen grounds with rich honeyed light. Portraits of creatures or distinct iconic visions of magic and objects.
Row 1: regal ivory doe with moss on head; little amber bottle of healing salve in leaves; one yellow flower blooming on a scarred oak trunk; emerald-robed dancer throwing out a green silk ribbon.
Row 2: two white cranes spiraling together in flight; river bending through tall pines; green plated armadillo sentinel; monumental wall of living bark.
Row 3: a perfect hexagonal tortoise shell glowing with green runes without letters; old orchard warden with leafy beard; two luminous little saplings sprouting from one acorn; blossoming white branches sweeping out over forest.
Row 4: masked rider with emerald eyes in a dark cloak; mist opening to a golden meadow; cluster of paw prints in luminous moss; amber sphere.
```

### [seers](../assets/cards/seers.png)

B36 · B37 · B38 · B43 · B44 · B45 · B50 · B51 · B52 · B57 · B58 · B59 · B64 · B65 · B66

```text
Sixteen allies and arcane phenomena from an ocean academy. Midnight blues and luminous silver highlights. Portraits of fantastic creatures or iconic magical scenes.
Row 1: red-eyed pale blue bat in flight; hooded adult man with silver crescent diadem; red crescent eclipsing the blue moon; blue sea otter.
Row 2: giant turquoise manta ray; enormous spiraling whirlpool in dark blue sea; clockwork owl with brass rings; spectacled elderly lady in dark blue reading a scroll.
Row 3: gold and silver hourglass pouring stars upwards; a bright blue storm petrel in flight; thunder giant with lightning in his beard; forked lightning strikes the sea.
Row 4: ghostly white dolphin leaping in moonlight; luminous silver jellyfish; crashing wave coiling back on itself; silver anchor.
```

### [tempest](../assets/cards/tempest.png)

B39 · B40 · B41 · B46 · B47 · B48 · B53 · B54 · B55 · B60 · B61 · B62 · B67 · B68 · B69

```text
Sixteen different arcane SPELL visions from an ocean academy. Midnight blues and luminous silver highlights, strong lighting, simple, striking compositions of objects or dramatic landscapes.
Row 1: a trail of falling red stars across night sky; moonlit silver needles in a fan; red blood moon reflected in dark lake; storm wave sweeping a ship to the right.
Row 2: twin teal tidal streams chasing each other in a circle; jagged blue glacier splitting apart; gold clock dial in blue cosmic mist; ancient open tome with pages blowing away.
Row 3: two white candles burning vivid blue flame; storm funnel rising out of ocean; ball lightning in the center of dark clouds; thunderstorm over a tiny island.
Row 4: single silver shell full of sea water; ribbon of pale blue water folding into a floating archway; ship disappearing into a bank of mist; blue glass ball.
```

### [omens](../assets/cards/omens.png)

R42 · R49 · R56 · R63 · R70 · G42 · G49 · G56 · G63 · G70 · B42 · B49 · B56 · B63 · B70

```text
Sixteen distinct magical SPELL illustrations. Isolated iconic objects or simple dramatic landscapes.
Row 1 in fiery oxblood and bronze: amber tiger's eye; horseshoe glowing orange with sparks; maroon flag with gilded horns; single crimson feather on fire.
Row 2: rising golden sun through crimson clouds; in deep woodland emerald green, healing spring well; floating leaf gliding across a forest pond; shield of living green vines.
Row 3: on dark green a golden seed in an open hand; black panther's glowing green eyes in mist; in midnight blue a moonlit pool with a ruby teardrop falling into it; high ocean wave bending left in moonlight.
Row 4 in deep navy blue and silver: brass pocket watch; lightning strikes a tower; silver whale tail rising out of sea; antique compass.
```

## 英雄场景插画

英雄卡面统一使用按英雄卡牌 ID 命名的[场景插画](../assets/heroes)，包括图鉴和编辑器的选人卡、出战阵容、战场单位、拖动预览与详情。插画里可以找到专属卡和搭档，比如熔城督军身后的攻城巨兽、苔谷药师给赤痕虎侯敷的琥珀膏。[半身头像](../assets/cards)只用于主菜单的牌组缩略图、编辑器右栏、推荐搭档、复燃泉、对手首发和行动记录等小图标。

下面是内置 imagegen 的参考图与提示词。前七组按行从左到右读取四格，共用以下开头。最后一组为横向双图，单独列出完整提示词。每格四边各去掉 4 像素，以质量 94 编码为 WebP。前七组每幅 619 × 619 像素，最后一组每幅 879 × 879 像素。

```text
Use case: illustration-story. Create ONE premium square atlas of narrative hero splash paintings for Prismfront, an original fantasy card game. EXACTLY TWO columns and TWO rows of independent equal square paintings meeting edge to edge at the exact 50% centerlines. No padding, letters, captions, numbering, frames, lines, logos, UI, card borders or signatures. No crossover between squares. Preserve the reference heroes' species, faces, ages, colors and distinctive regalia. Completely recompose from scratch. Pull the camera BACK: each is an actual unfolding scene, powerful full or three-quarter figures in motion, legs and gestures, with dramatically different camera angles and silhouettes. No posed busts. Make the hero visually dominant, face legible, keep essential action within inner 90% of each square. Match the references' museum-quality classical oil painting on linen, sculptural anatomy, tactile bristle strokes, luminous deep dark masses, vivid rim light and precious impasto glints. Strong storytelling and clear shapes at a small scale. No anime, CGI, gore or photorealism.
```

### [燎火汗王](../assets/heroes/PF1_HERO_RED.webp) · [翠冠贤者](../assets/heroes/PF1_HERO_GREEN.webp) · [折光导师](../assets/heroes/PF1_HERO_BLUE.webp) · [赤痕虎侯](../assets/heroes/PF1_HERO_TIGER.webp)

参考图按顺序为 [ember](../assets/cards/ember.png)、 [grove](../assets/cards/grove.png)、 [tide](../assets/cards/tide.png)、 [rising](../assets/cards/rising.png)。

```text
Inputs: image 1 top LEFT is the hero for the first scene, image 2 top LEFT is the second, image 3 top LEFT is the third, image 4 top LEFT is the fourth. Only FOUR separate square paintings.
TOP LEFT. Red and bronze. The crowned lion king of image 1 with the wild red mane roars, twisting his powerful torso to strike a huge scarlet war drum with a relief of a golden lion on its side. One padded mallet raised high, the other just struck in a spray of hot sparks and gold dust. A red-maned warhorse charges past below a red standard. View from just beyond the rim of the drum.
TOP RIGHT. Rich dark forest green and amber. In the roots of an immense tree, the young adult dryad sage with green curls, amber crown, white blossoms and elven ears from image 2 bends down towards her tiny living sapling companion with great eyes (image 2 upper right). Her outstretched hands weave three living branches into a luminous golden knot that shelters it. Profile, a quiet intimate moment of connection with a shaft of amber sunlight piercing the canopy.
BOTTOM LEFT. Deep cobalt, gold and white. Silver-haired male mentor with a trim white beard and slim gold circlet (image 3). Mid-stride, he sweeps his long blue mantle across the picture while stepping out of a glowing triangular portal on a stone bridge over the sea. His ally the crowned red-maned lion from image 1 is partially visible vanishing in the opposite direction through the far side of the glass. Imagine the spell in the upper right of image 3 performed by this duo. Put the mage larger in the foreground.
BOTTOM RIGHT. Oxblood, vermilion and sparks. Scarred tiger lord from top left of image 4, with his characteristic golden chin guard, red cloak and red oath ribbon knotted around his forearm, springs diagonally from the high ground to finish off a towering shadow wraith. Tiger's open paw sweeps three orange streaks across the night. The specter explodes into black smoke and fragments of obsidian. Breathtaking foreshortening.
```

### [赤隼统领](../assets/heroes/PF1_HERO_FALCON.webp) · [熔城督军](../assets/heroes/PF1_HERO_FORGE.webp) · [破军犀王](../assets/heroes/PF1_HERO_BREACH.webp) · [焚日祭司](../assets/heroes/PF1_HERO_SUN.webp)

参考图按顺序为 [khanate](../assets/cards/khanate.png)。

```text
Input: image 1 is the portrait reference sheet. Keep the character in the corresponding quadrant, but each performing their signature feat. Hot sun through red volcanic dust, burnt sienna, bronze and crimson.
TOP LEFT. Sideways tracking shot. The young female Falcon Marshal with black braids, scarlet cloak and winged circlet crouches low in the saddle of a galloping roan horse and releases her red falcon into a spiraling gust. The bird's outspread wing sweeps close to the viewer as her cloak billows backward. Fast, horizontal.
TOP RIGHT. Low angle. The stout elder dwarf with a square black beard, two gold beard cuffs and battlement crown leaps forward through flying timber at a broken gate. Behind him his enormous armored woolly siege mammoth in red ceremonial cloth breaks into the sunlight through the arch, two curling ivory tusks framing the airborne dwarf.
BOTTOM LEFT. Head-on at ground level. The bipedal rhinoceros lord in red mantle, gold earring and gorget plants a great gauntlet into the earth, horn lowered, sending a jagged orange shockwave of broken earth out towards us. A pair of charging dark bison close in from the flanks in dust.
BOTTOM RIGHT. Seen from high above a temple stair. The shaven-headed dark-skinned Sun Oracle in flowing red and gold robes spins with one arm raised to the blazing sun disk, casting a fiery sun-shaped brand on the gauntlet of a fallen shadow knight. A fiery raven sails beside her.
```

### [翠刃斗魁](../assets/heroes/PF1_HERO_DUEL.webp) · [荆棘女爵](../assets/heroes/PF1_HERO_BRIAR.webp) · [月林唤狼者](../assets/heroes/PF1_HERO_MOON.webp) · [长春花母](../assets/heroes/PF1_HERO_SPRING.webp)

参考图按顺序为 [council](../assets/cards/council.png)。

```text
Input: image 1 is the identity reference, preserve each hero in the corresponding quadrant. Paint the heroes in the deep emerald forests of the canopy court. Alternate sun shafts and moonlight, warm gold on jade, moss, ivory blossoms.
TOP LEFT. The male black panther duelist, in his golden laurel and gold-inlaid green plate, drops into a deep wide lunge in a woodland dueling circle of ivy. In profile, he and his companion the waist-high jade praying mantis mirror one another's pose, one paw forward, the mantis raising its folded forelegs. Long low side angle, leaves kicked up.
TOP RIGHT. Stern dark-haired Duchess with a crown of black thorns and red berries braces beside a red-bearded elven sentinel. Her extended hand commands thorn branches to burst out from his round willow shield and coil around them into a great bristling arch. Enemy shadows recoil. Spiraling action seen past the shield.
BOTTOM LEFT. At a blue moonlit stream the silver-haired mature elf man, slim crescent circlet and white fur mantle, throws his head back in a long howl, hand cupped at his lips, other arm spread. Two young white wolves bound through splashing water towards us in the foreground. Cool mist over the pines, a silver moon between branches.
BOTTOM RIGHT. In a warm shaft of golden spring sun, an elderly dryad with white hair piled high with magnolia blossoms dances barefoot in a glade. Seen from above, sweeping both long emerald sleeves in a circle, her touch sends a wave of white blooms sweeping across the dark meadow around a leaping fawn. Peaceful joy.
```

### [星图馆长](../assets/heroes/PF1_HERO_STAR.webp) · [虚空裁官](../assets/heroes/PF1_HERO_VOID.webp) · [镜海使者](../assets/heroes/PF1_HERO_MIRROR.webp) · [霜潮女王](../assets/heroes/PF1_HERO_FROST.webp)

参考图按顺序为 [academy](../assets/cards/academy.png)。

```text
Input: the supplied image is a character and clothing reference only. Each original character must stay in their quadrant. Set in the ocean academy. Midnight blues, rich ultramarine, silver, ice, candlelit gold.
TOP LEFT. Golden light streaming through a library dome at night. Warm brown scholarly woman, dark piled curls, round brass spectacles, blue coat, leans far over a brass armillary sphere. One hand spins its orbital rings, the other reaches up toward three blue crystals newly kindled by a golden eight-pointed star. A luminous star chart unfurls into the darkness. Intimate high-angle composition, angular bent pose, her absorbed wonder.
TOP RIGHT. Awe-inspiring vertical composition. The faceless indigo-robed arbiter in the distinctive silver mask with a tiny black dot at the brow floats above the shattered steps of a tribunal before a black eclipse. One hand gestures DOWN to close a silver magic ring around a row of small wraiths in the foreground. The nearest one shatters into ash. Monumental foreshortening, looking up from behind the wraiths.
BOTTOM LEFT. Underwater dynamism. The athletic sea-blue merman with black swept-back hair, fin ears and a mirror crystal diadem curls in a twisting swimming dive, a long finned tail disappearing into the depths. His fingertip touches a hovering triangular mirror prism at the center of a breaking wave, sending a radial pattern of bright cracks and flying silvery reflections across the sea. Turquoise light from above.
BOTTOM RIGHT. A mature ice queen, spiky crystal crown and long flying silver hair, in a billowing Prussian blue gown leaps from a glacier alongside her enormous silver-armored polar bear. She flings a luminous six-pointed ice star diagonally forward from her outstretched palm, leaving a trail of hoarfrost that freezes black surf in its wake. Strong forward momentum, rich fur textures.
```

### [逐风少主](../assets/heroes/PF1_HERO_RIDER.webp) · [铜角可汗](../assets/heroes/PF1_HERO_BULL.webp) · [赤翎鹫王](../assets/heroes/PF1_HERO_KITE.webp) · [曙光狮后](../assets/heroes/PF1_HERO_LIONESS.webp)

参考图按顺序为 [rising](../assets/cards/rising.png)。

```text
Input: reference is a 4 by 4 identity sheet. Use ONLY row 1 columns 2,3,4 and row 2 column 1, in that order. OUTPUT TWO BY TWO. Oxblood, gold and scarlet of the volcanic steppe, distinct light and time of day in each.
TOP LEFT. Dynamic wide profile of the young adult black-haired male centaur prince with golden headband, horse ears, long scarlet scarf and the powerful body of a black stallion below the waist. He leaps across a chasm high over a sunlit red sandstone canyon, looking back to his friend a red-scarfed woman rider crossing behind him. A circular spinning wheel of fire traces the arc behind his flying hooves.
TOP RIGHT. The towering bison king, dark fur, brass diadem between great horns, in embossed bronze armor, kneels with head lowered, shoulder against a huge glowing wall of hammered copper that he summons out of the earth. A shower of white hot impacts ripples the metal. A line of his helmeted guards shelters behind it, their round shields catching the light. Low defensive pose, deep ember night.
BOTTOM LEFT. A plunging bird's eye view of the majestic bearded vulture king with white head, large hooked beak, red feather collar and glints of gold. He banks sharply, enormous dark wings thrown open in a striking asymmetric diagonal dive over a battlefield. His talons trace a scything golden crescent of light, splitting an ash specter into flying embers far below him, fiery feathers trailing behind.
BOTTOM RIGHT. A crowned red-haired golden lioness queen with ruby earrings and a long crimson cloak springs through the breach in the city gates toward us in the first light of day, one paw extended. Her red-cloaked standard bearer and a golden lion cub follow her lead from the dust. Arch of gate, a huge golden dawn sun behind her, edge light catching every strand of fur, heroic triumphant mood.
```

### [苔谷药师](../assets/heroes/PF1_HERO_HERBALIST.webp) · [碧汀白鹭](../assets/heroes/PF1_HERO_HERON.webp) · [玄甲长老](../assets/heroes/PF1_HERO_SHELL.webp) · [花角鹿王](../assets/heroes/PF1_HERO_STAG.webp)

参考图按顺序为 [rising](../assets/cards/rising.png)。

```text
Input: reference is a 4 by 4 identity sheet. Pick ONLY row 2 columns 2 to 4, then row 3 column 1. OUTPUT TWO BY TWO. Four quiet but vivid scenes of woodland magic. Intense forest greens, bright honey and ivory, charcoal shadows.
TOP LEFT. Beneath hanging moss the smiling grey-haired elderly herbalist in a hood of tiny white flowers and moss bends over a seated tiger lord with a scar on his face and golden chin guard (first reference cell). She gently pours glowing golden ointment from her tiny amber vial onto his bandaged forearm. A white rabbit brings fresh leaves in its mouth. A tender, intimate moment, golden reflected light from the amber illuminates their faces.
TOP RIGHT. In the reeds of a green river the graceful white heron with jade crest and flowing emerald silk ribbons dances mid-turn on one long leg. Arching neck and spread white wings, mirrored by a smaller white egret in the air just above it. A flash of blue kingfisher crossing the ripples, gold morning light behind the pair. Dazzling sweeping S of plumage.
BOTTOM LEFT. Worm's eye view in the dark of an ancient forest, the giant wise tortoise with its mossy rock shell and golden eye plants one pillar-like foot beside a small pangolin. A blazing honeycomb pattern of green light cascades from its shell and wraps the little one in a layer of protective emerald scales, catching a shower of tumbling stones overhead. Emphasize their huge difference in size.
BOTTOM RIGHT. The majestic stag king in a cloak of gold-embroidered green velvet bends one knee and gently lowers his great crown of white flowering antlers over a glowing acorn split in two on a bed of moss. Two tiny living saplings with bright eyes and pink buds emerge and reach toward his muzzle. A copper squirrel watches. Quiet reverence in dappled sunlight. Side profile, sweeping curves of antlers.
```

### [青雾豹姬](../assets/heroes/PF1_HERO_PANTHER.webp) · [蚀月星使](../assets/heroes/PF1_HERO_ECLIPSE.webp) · [潮汐领航员](../assets/heroes/PF1_HERO_SURF.webp) · [漏刻守望者](../assets/heroes/PF1_HERO_CLOCK.webp)

参考图按顺序为 [rising](../assets/cards/rising.png)。

```text
Input: supplied sheet of tiny portraits is for identities only. Use row 3 columns 2,3,4 then row 4 column 1. Only FOUR squares in your output. From forest greens to Prussian blues, silver and gold.
TOP LEFT. Moonlit forest ambush. The female black panther with green eyes, emerald veil and jeweled gold circlet is crouched, her lean feline body taut on an enormous branch high in the deep forest, looking DOWN at us, one paw held forward, gold-trimmed veil trailing behind. Together with her ally a spotted mist leopard springing from the ferns below her, she is hunting a shadow in the green fog. Layered depth, silent suspense.
TOP RIGHT. At a dark lake under a vast lunar eclipse, the adult silver-haired female astronomer with the ruby crescent diadem and midnight robe kneels on one knee at the shore. She plucks a glowing red crescent from the reflection of the moon in the jet-black water with one finger. The ripples scatter a flock of pale blue bats. Deep indigo and moon-red light on her face, intimate profile.
BOTTOM LEFT. The athletic dark-skinned adult tidal navigator with long flying dreadlocks threaded with seashells, wearing a flowing turquoise coat, balancing on the back of a giant manta ray as it rides almost vertically up the curling wall of a great whirlpool. He steers with an outflung hand, knees bent. Dramatic tilted horizon. White spray, aquamarine and navy.
BOTTOM RIGHT. Inside a candlelit clock tower overlooking the night sea, the old white-mustachioed keeper of time, blue monocle, dark blue hood, leans far forward over the inner rim of a vast brass clock face. He turns a long clock hand backwards as golden stardust rushes UP through a floating hourglass. His small mechanical brass owl takes flight beside him. Old master chiaroscuro on brass and velvet, close over-the-clock perspective.
```

### [云巅唤雷师](../assets/heroes/PF1_HERO_TEMPEST.webp) · [巡海星鲸](../assets/heroes/PF1_HERO_WHALE.webp)

参考图按顺序为 [rising](../assets/cards/rising.png)。

```text
Use case: illustration-story. Create ONE premium wide landscape 2:1 atlas of narrative hero splash paintings for Prismfront, an original fantasy card game. EXACTLY TWO columns and ONE row of independent equal square paintings meeting edge to edge at the exact 50% vertical midline. No padding, letters, captions, numbering, frames, lines, logos, UI, card borders or signatures. No crossover between squares. Preserve the reference heroes' species, faces, ages, colors and distinctive regalia. Completely recompose from scratch. Pull the camera BACK: each is an actual unfolding scene, powerful full or three-quarter figures in motion, legs and gestures, with dramatically different camera angles and silhouettes. No posed busts. Make the hero visually dominant, face legible, keep essential action within inner 90% of each square. Match the references' museum-quality classical oil painting on linen, sculptural anatomy, tactile bristle strokes, luminous deep dark masses, vivid rim light and precious impasto glints. Strong storytelling and clear shapes at a small scale. No anime, CGI, gore or photorealism.
Input: supplied sheet is a character reference ONLY. Select the final row's second and third characters: the dark-haired female storm mage and the star whale. Render TWO squares side by side, with the division on the exact vertical centerline.
LEFT SQUARE. Seen from above, a dark-haired storm mage from row 4, column 2, wearing a long billowing dark blue gown with a silver brooch as in the portrait, is suspended in midair between floating islands in a violet thunderstorm. Head down in fierce concentration, tempest-tossed hair, she sweeps one open hand sharply downward, hurling an immense forked white lightning bolt that connects three small shadow wraiths across the broken bridge below her. The shadows dissolve at the point of impact. Strong diagonal, ghostly rain and violet light outline her face. Show the whole figure dynamically foreshortened.
RIGHT SQUARE. Seen from water level. The immense deep blue humpback whale from row 4, column 3 with glittering silver constellation markings along its flanks breaches, twisting its entire body high into the moonlit sky over a tiny ship. Its great tail sweeps the sea backwards into a reverse-breaking arch of pearly turquoise water, a little white dolphin leaps through the archway beneath it. Clear silhouette of the magnificent full whale, long pectoral fins, starry deep blue sky and shimmering white spray. Sublime and joyful.
```

巡海星鲸从双图中单独取出后，用下面的提示词修正了多余的鳍，成品缩放到与云巅唤雷师相同的尺寸。

```text
Use case: precise-object-edit. Image 1 is the square original fantasy oil painting to retouch. Remove just the anomalous third flipper sticking out of the whale's BACK toward the moon (the uppermost one in the top left quarter, at 43% across and 22% down). Fill that area seamlessly with the continuation of the dark starry sky and the smooth arched blue back with delicate silver constellation markings. The majestic humpback should have exactly TWO long white pectoral flippers left, both extending DOWN from its chest beneath the eye, plus the existing split tail at the lower left. Keep all other elements, whale pose and proportions, white belly, moon, silver stars, leaping dolphin, wave, ship, vivid indigo palette, classical brushwork, full-bleed square framing unchanged. No text or borders.
```
