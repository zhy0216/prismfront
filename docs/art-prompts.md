# 棱镜前线 · 古典油画插画

[画风对比页](../plan-docs/card-styles.html)中的 E 组「古典油画」是全套插画的参考。苔背巨鹿、燎火汗王、引光术、霜镜先知直接取自该页内嵌的 `--oil` 图集，原始提示词见[试稿的共同描述和 E 段](../plan-docs/card-styles-prompts.md)。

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
