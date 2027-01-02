# 棱镜前线 · 古典油画插画

[画风对比页](../plan-docs/card-styles.html)中的 E 组「古典油画」是全套插画的参考。苔背巨鹿、燎火汗王、引光术、霜镜先知直接取自该页内嵌的 `--oil` 图集，原始提示词见[试稿的共同描述和 E 段](../plan-docs/card-styles-prompts.md)。

本文保留历次绘制的提示词和当时的牌名，包括已移除的英雄与专属卡。现行名单见[英雄与专属卡](英雄与专属卡.md)。后续改名及转为法术的卡牌仍使用同一 ID 和图集位置，详见[逐卡改动](三色定位与卡组调整.md#逐卡改动)。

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

### [浮空城上空](../assets/citadel-sky.webp)

用内置 imagegen 清除原画中的水晶、金环和光束。从 1671 × 941 的结果中裁出左上角为 (752, 0) 的 919 × 480 区域，缩放到 920 × 480 并以 WebP 质量 96 保存。游戏和官网把这片天空叠在 1672 × 941 原画的右上角，在穹顶和塔尖处过渡回原画。

[共用着色器](../ui/Prism.gdshaderinc)在三维空间里计算视线和八棱双锥的交点，追踪折射与内反射，并按深度绘制两道金环。鼠标控制水晶的姿态、入射光方向和三束彩光的展开角度。

```text
Use case: precise-object-edit. Image 1 is the existing wide game menu background to retouch for our original game Prismfront. This is a CLEAN PLATE for a 3D object and beams to be composited in-engine. Preserve the exact 16:9 aspect ratio and entire image. Change ONLY the sky in the upper right. Remove the floating diamond crystal completely, both gold orbital rings and beads, ALL the long straight light shafts (both the diagonal white beam incoming from top middle and the red, green and blue outgoing streaks). Fill those areas with continuous subdued painterly slate blue, charcoal and warm gray storm cloud textures, matching the adjacent original sky. Leave quiet mid-dark open sky over the city so the new 3D crystal will read clearly. Retain the small sunlit opening in clouds near the top center above the stone arch but NO rays from it. Absolutely no trace of a crystal, geometric shapes, circles, straight lines, sparkle or rainbow. Do not alter anything else. Match precisely the placement, detail and scale of the floating city and golden domes, its towers, waterfalls, mountain ridges, birds, clouds, sunlit column, ivy and the very dark quiet left half. Match the existing Old Master oil-on-linen brushwork, chiaroscuro, exact light levels and colors. No text or UI, no new objects, no cropping, no reframing.
```

### [暮色战场](../assets/arena.png)

```text
Use case: stylized-concept. One panoramic 16:9 widescreen, full-bleed museum-quality classical fantasy oil painting on linen for the original game Prismfront. Old master chiaroscuro, the grandeur of a nineteenth-century Romantic landscape, luminous dark masses, pearly shafts of raking light, subtle visible natural bristle strokes, scumbled mist and broken impasto highlights on warm ground. Noble, deeply atmospheric and haunting, grounded believable architecture. Midnight Prussian blue, warm ochres and raw umber, antique gold, muted vermilion. A real handmade canvas from edge to edge. No digital VFX, no modern objects, text, lettering, signatures, cards, diagram, HUD, UI, border or framing. A magnificent abandoned battlefield of the fallen empire at dusk, view from a broken marble terrace across a valley of ruined aqueducts, distant domes and jagged mountains half submerged in steel blue mist. A broken sky with a golden rift through dark stormclouds sends one oblique beam from upper left into the mist across the distant valley. Place the glowing amber horizon at ONE THIRD down from the top. Tiny half-buried stone spires and an immense shattered ring rise beyond dark hills in the distance. At the extreme LEFT edge only, a monumental weathered column and a long torn vermilion war standard hanging down into view with warm gold embroidery of a simple empty diamond; at the extreme RIGHT edge a matching beautiful ultramarine blue banner beside a ruined pillar. Both banners hang within the outermost ten percent, catching a muted glimmer of light on silk. A small fire in a bronze brazier on each far side at mid height casts ochre highlights on broken stone. The central space is a continuous open landscape of atmospheric distance, quite dark, broad simple forms, no figure. In the lower half, a dark empty flat ancient stone terrace with a worn circular inlay in deep twilight shadow. Allow overlays to remain legible; keep the top sky very dark and the foreground in shadow. No characters, no game board grid. The painting itself is the entire scene.
```

### [观星台战场](../assets/observatory.webp)

对战、部署和回放共用这张俯视图。轮抽选将、备战和同屏交接沿用暮色战场。内置 imagegen 输出 1672 × 941 像素原图，以质量 95 编码为 WebP。[战场着色器](../ui/Observatory.gdshader)把罗盘的中心对准第 5 格与交战线的交点，保留两侧石栏的比例。青晶和熔金裂隙的亮度缓慢变化。

```text
Use case: stylized-concept
Asset type: a single finished full-bleed environmental background painting for Prismfront, an original high fantasy strategy card battlefield. Wide horizontal 16:9, 2048 x 1152. Ground only.
Primary request: A ruined celestial observatory in a moonlit mountain temple, seen from DIRECTLY OVERHEAD as a richly tactile 3D game environment. The entire frame is filled by the level surface of an immense ancient blue slate terrace. No horizon. In the broad central expanse, enormous dark smooth midnight-blue slabs, subtle worn chisel texture and barely visible hairline cracks. A large, very subtle weathered brass astronomical compass rose of beautifully interlocking circular hairline arcs and an eight-pointed geometric prism star is INLAID flush into the stone, centered horizontally with its pivot a little ABOVE image center (38 percent down from top). Wide delicate concentric engraved rings. All of the inner 84 percent of the image is quiet, dark and low contrast, a calm writing surface of stone with a barely legible antique pattern.
All the rich miniature scenery is concentrated at the EXTREME left and right edges and corners. Narrow sculpted broken stone parapets with dimensional bronze Art Deco trim, dark moss and trailing ivy casting shadows, a few fallen ochre maple leaves. Slender luminous aquamarine quartz crystals sprout from the rock at the lower left and upper right edges, with soft teal light spilling across stone. Thin rivulets of warm molten amber and copper in little cracks at the upper left and lower right edges. Tiny glimpses of a chasm in the corners. This frame of tactile detail must hug the outside 7% of each side. The edge decoration is organic, asymmetric, sculptural. No fancy picture border.
Art direction: a premium painterly fantasy game environment, convincingly solid realistic beveled shapes with hand painted color, lost edges, old-master chiaroscuro, raking moonlight, dark peacock, Prussian blue and indigo with weathered gold reflections and restrained points of turquoise. Strong ambient occlusion, fine confident brushwork, rich materials. Orthographic, perfectly flat camera straight down, horizontal symmetry of the underlying architecture. Empty and inviting. Absolutely NO cards, no slots, no grid, no interface, no characters, no typography, no letters, no symbols resembling text, no numbers, no branding, no watermark, no logo.
```

### [星盘底座](../assets/astrolabe-socket.webp)

用内置 imagegen 单独生成带透明通道的底座，缩至 256 × 256 像素，保存为无损 WebP。[立体棱镜和双环](../ui/Astrolabe.cs)由 Godot 实时渲染，两端共用一个正交相机视口。[材质](../ui/Astrolabe.gdshader)根据切面朝向和视角计算高光。鼠标移动时，棱镜和铜环跟随倾转。部署期间或左侧有多名英雄待命时，底座缩小并改用菱形镶嵌，给撤回区、头像和名字留出位置。

```text
Use case: stylized-concept
Asset type: one isolated circular pedestal for a tiny 3D astrolabe in the original high fantasy strategy game Prismfront. Transparent background, square image. This is a single physical prop seen from directly overhead, perfectly centered, orthographic top-down.
Primary request: a beautifully crafted antique brass and midnight blue slate SOCKET for a hovering crystal. Like an empty mechanical compass case from a lost celestial observatory. Strong readable round silhouette with four short bold spear shaped finials pointing north, east, south and west. Only the narrow outside rim is ornate. The large circular hole at the center is filled with deep, almost black matte blue stone, absolutely empty and uninterrupted, occupying 75 percent of the diameter. A very thin gold line surrounds this dark center. The sturdy beveled layered carved rim is dark tarnished bronze, luminous brass and blue-black carved stone. Eight thick chunky segmented panels, a few tiny gold studs and simple triangular engraving, rich shadows in between, hand painted chipped edges, raking warm light from upper left and cool reflected teal bounce along lower right. Bold medieval fantasy shapes, refined symmetry. Same craft as an old master fantasy oil painting, solid tactile 3D forms. Designed for legibility at 100 pixels. Isolate the entire object against TRANSPARENT background. Object fills the square canvas with a tiny bit of transparent padding on all four sides.
No crystal, no central device, no symbol or writing or dial hands, no numbers, no glow, no particles, no surroundings, no perspective ellipse, no external cast shadow, no backdrop, no interface, no watermark.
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

### R21 · R22 · R23 · R24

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

内置 imagegen 生成的 8 张图集各有 4 行 4 列。每张图集使用下面的共同提示词，加上各自的场景描述。下方按行保留原始构图顺序，停用的格位不参与取样。游戏用 [CardLibrary](../ui/CardLibrary.cs) 取样，官网用同一张英雄图集的 WebP 副本。

```text
Create one square high-resolution card-art atlas for Prismfront, an original fantasy game. EXACT 4 columns by 4 rows, SIXTEEN SEPARATE equal square oil paintings edge to edge. Edges touch precisely at 25%, 50%, 75% of the canvas, perfectly aligned rectangular lattice, zero gutters. No lettering, numbering, frames, text, captions, borders, signatures or UI. Every square has just one bold subject, dramatic close crop, centered focal point readable at thumbnail size, no overlap. Museum-quality classical oil paintings on linen. Old master chiaroscuro, deep near-black grounds, rich warm side-light from upper left, sculptural believable anatomy, expressive and dignified. Luminous dark shadows, impasto glints at the focus, elegant broad brushstrokes. Each is a different composition. No cartoon or 3D CGI. In reading order, left to right:
```

### [rising](../assets/cards/rising.png)

HERO_TIGER · HERO_RIDER · HERO_BULL · HERO_KITE · HERO_LIONESS · HERO_HERBALIST · — · HERO_SHELL · HERO_STAG · HERO_PANTHER · HERO_ECLIPSE · HERO_SURF · HERO_CLOCK · HERO_TEMPEST · HERO_WHALE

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

G36 · G37 · G38 · — · — · — · G50 · G51 · G52 · G57 · G58 · G59 · G64 · G65 · G66

```text
Sixteen creatures and allies of a woodland court. Moss green and honey gold, rain-dark ancient forest. Each is a different close portrait.
Row 1: white rabbit carrying herbs; black bear with a fern crown; smiling young adult female apothecary in leaf hood; elegant kingfisher in flight.
Row 2: long-legged small egret amid reeds; emerald green dragonfly in sunbeam; forest pangolin rolled into a ball; giant stone-faced moss golem.
Row 3: emerald armored scarab beetle; adorable living sprig of oak with tiny eyes; copper red squirrel cradling an acorn; owl with pink cherry blossom crown.
Row 4: spotted mist leopard; wary black badger; lithe masked elven scout under leaf canopy; pale emerald frog.
```

### [orchard](../assets/cards/orchard.png)

G39 · G40 · G41 · — · — · — · G53 · G54 · G55 · G60 · G61 · G62 · G67 · G68 · G69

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

R42 · R49 · R56 · R63 · R70 · G42 · — · G56 · G63 · G70 · B42 · B49 · B56 · B63 · B70

```text
Sixteen distinct magical SPELL illustrations. Isolated iconic objects or simple dramatic landscapes.
Row 1 in fiery oxblood and bronze: amber tiger's eye; horseshoe glowing orange with sparks; maroon flag with gilded horns; single crimson feather on fire.
Row 2: rising golden sun through crimson clouds; in deep woodland emerald green, healing spring well; floating leaf gliding across a forest pond; shield of living green vines.
Row 3: on dark green a golden seed in an open hand; black panther's glowing green eyes in mist; in midnight blue a moonlit pool with a ruby teardrop falling into it; high ocean wave bending left in moonlight.
Row 4 in deep navy blue and silver: brass pocket watch; lightning strikes a tower; silver whale tail rising out of sea; antique compass.
```

## 英雄场景插画

英雄卡面统一使用按英雄卡牌 ID 命名的[场景插画](../assets/heroes)，包括图鉴和编辑器的选人卡、出战阵容、战场单位、拖动预览与详情。[半身头像](../assets/cards)只用于主菜单的牌组缩略图、编辑器右栏、泉水、对手首发和行动记录等小图标。

每张卡突出一个动作，背景用大块明暗衬托轮廓。将插画缩到 95 × 95 像素并排检查，确保能看清赤隼统领放飞赤隼、月林唤狼者与白狼一同长啸、苔谷药师把一滴琥珀膏倒在包扎过的虎爪上等动作。

内置 imagegen 按以下八组生成插画。每组的第一张参考图取自[头像图集](../assets/cards)，按小标题的顺序从左到右逐行排列，每个头像从原格四边内缩 3 像素后缩放到 320 × 320。前七组为四宫格，最后一组为横向双图。成图按格切分，四边各去掉 4 像素，以质量 94 编码为 WebP。前七组每幅 619 × 619 像素，最后一组每幅 879 × 879 像素。

前七组共同开头如下。

```text
Use case: stylized-concept. One square 2×2 atlas, four independent square fantasy illustrations touching edge to edge at the exact horizontal and vertical midlines. Zero margins, zero gutters. Each square is a new painted action scene for a small game card. Image 1 is ONLY a casting sheet. Keep the heroes in their respective quadrants and preserve their identities, ages, faces and colors. Invent entirely new poses.
Art direction: striking simplicity, lush hand-painted gouache fantasy key art. Design for instant clarity at 90 pixels. One large heroic silhouette, one decisive storytelling gesture, one luminous accent. A close dynamic view including arms and movement, never a static headshot. Face large and easy to recognize. Powerful shape language, believable mature proportions, sculpted planes of color, broad confident brush shapes. Fine edges reserved for the eyes. Deep unified shadows, beautifully lit faces. Let 35% of each square breathe as smooth, quiet negative space in a contrasting value behind the hero. Background just a soft atmospheric color wash with one broad sweep of light. Rich restrained colors. No busy textures or little flecks anywhere. No scenery clutter, extras, patterns, particles, sparks, filigree, scattered leaves, strand-by-strand hairs, halos of debris, noise, heavy outlines, chibi, text, lettering, frames, logos, dividers or UI.
```

从第二组开始，将第一组的四宫格原画缩放到 640 × 640 作为第二张参考图，在共同开头之后追加以下风格说明。最后一组单独列出完整提示词。

```text
Image 2 is ONLY the target painting style, level of simplicity and finish. No characters from image 2. Paint the following heroes of image 1, in the same clear, uncluttered style as image 2. Use a different strong gesture and silhouette in each scene.
```

### [燎火汗王](../assets/heroes/PF1_HERO_RED.webp) · [翠冠贤者](../assets/heroes/PF1_HERO_GREEN.webp) · [折光导师](../assets/heroes/PF1_HERO_BLUE.webp) · [赤痕虎侯](../assets/heroes/PF1_HERO_TIGER.webp)

头像取自 [ember](../assets/cards/ember.png)、[grove](../assets/cards/grove.png)、[tide](../assets/cards/tide.png) 和 [rising](../assets/cards/rising.png) 的左上角。

```text
TOP LEFT — From just above a big simple red drum rim at the bottom, a golden-crowned lion king with a deep red mane roars in profile to the right mid drumbeat, a single large padded mallet in his raised paw. Sweeping crimson mane against pale warm apricot light.
TOP RIGHT — Young green-haired elven sage, one white blossom in her hair and a golden amber circlet, leans far down from the upper left, smiling gently as she cradles one luminous little living sapling with two leaves and big dark eyes in her cupped hands. A warm intimate connection. Deep smooth emerald behind, soft gold light from the sprout.
BOTTOM LEFT — Silver-haired short-bearded mentor, thin gold circlet. Twisting backward in a swirl of dark ultramarine cloak, sending a single large radiant triangular glass prism out from his open palm. A bold diagonal shaft of icy light in a cool blue sky. Concentrated glance over his shoulder toward the prism.
BOTTOM RIGHT — Orange tiger lord, diagonal red scar across eye, golden chin armor. Lunging straight out of shadow toward us in a pounce, an enormous forepaw thrust into the lower left foreground with a red oath ribbon streaming from the wrist. Face clearly visible above it. Dark wine-red background.
```

### 赤隼统领 · 熔城督军 · [破军犀王](../assets/heroes/PF1_HERO_BREACH.webp) · 焚日祭司

头像取自 [khanate](../assets/cards/khanate.png) 的四格。

```text
TOP LEFT — A windblown young adult woman with dark braids, cheek scar and winged gold headband leans forward to launch a single scarlet falcon from her outstretched glove. Her gaze follows it. Sweeping rust-red wing and red mantle on clean pale peach sky.
TOP RIGHT — A broad stout elder dwarf in a battlement crown, two gold cuffs around a split black beard and a deep red cloak. He thrusts a clenched fist overhead calling the charge, mouth open. One great ivory mammoth tusk curves up behind him, suggesting his mount. Low angle, pale amber backlight.
BOTTOM LEFT — From just above ground level a bipedal gray rhinoceros king with one gold hoop earring, simple bronze collar and red mantle charges with head low, a massive shoulder twisting forward, ivory horn pointing hard to the right. Blazing orange horizon fading to burnt sienna.
BOTTOM RIGHT — Bald dark-skinned sun priestess with a red mark from lip to chin, flowing crimson robe, pivots with eyes closed in profile and holds aloft a single radiant golden disk of sunlight between her hands in front of her. Soft light on her face, deep burgundy shade behind.
```

### [翠刃斗魁](../assets/heroes/PF1_HERO_DUEL.webp) · [荆棘女爵](../assets/heroes/PF1_HERO_BRIAR.webp) · [月林唤狼者](../assets/heroes/PF1_HERO_MOON.webp) · [长春花母](../assets/heroes/PF1_HERO_SPRING.webp)

头像取自 [council](../assets/cards/council.png) 的四格。

```text
TOP LEFT — The black panther warrior with a gold laurel, emerald and plain gold shoulder armor in a low forward sprint to the right, powerful feline face lowered, green cloak sweeping behind him. Strong horizontal speed. Misty light jade field behind.
TOP RIGHT — The mature dark-haired thorn duchess with green armor, black thorn crown and ruby brooch, twists toward the viewer and thrusts her open hand up to summon a single thick, curving thorn briar from the bottom corner as her shield. Forest green shadow with warm afternoon light behind her.
BOTTOM LEFT — A rugged mature elven man with silver hair and beard, crescent circlet and white fur mantle throws back his head to howl in unison with a single white wolf close beside him, their two profiles lifted toward upper left, different heights, interlocked silhouette. Deep blue-green moonlight.
BOTTOM RIGHT — A smiling wrinkled elderly dryad with white upswept hair and a white magnolia turns in a joyful dance. Her long green sleeve describes a sweeping S from the foreground to her outstretched hand, one large white bloom opens in midair above it. Pale golden sunlight through lime mist.
```

### [星图馆长](../assets/heroes/PF1_HERO_STAR.webp) · [虚空裁官](../assets/heroes/PF1_HERO_VOID.webp) · [镜海使者](../assets/heroes/PF1_HERO_MIRROR.webp) · [霜潮女王](../assets/heroes/PF1_HERO_FROST.webp)

头像取自 [academy](../assets/cards/academy.png) 的四格。

```text
TOP LEFT — A brown-skinned adult scholar with dark piled curls, round brass glasses, navy coat, peering in wonder through a large tilted brass orbital ring. With a fingertip she spins one bright golden eight-pointed star in its center. Warm gold on her cheeks against smooth deep blue.
TOP RIGHT — The faceless judge with a pointed silver mask with black dot on brow, indigo hood and robe, looms over us from above. Extends one gloved hand down as if sealing our fate. A single luminous silver ring floats perfectly horizontal under his palm in the foreground, eerie ice blue light behind his dark cloak.
BOTTOM LEFT — Blue-skinned young adult male with swept black hair, long fin ears, narrow silver diadem, twists into an oblique swimming dive, reaching out to touch a single triangular mirror shard, suspended underwater. One broad shaft of pale light through an aquamarine gradient. Focus on face and gesture.
BOTTOM RIGHT — Silver-haired mature ice queen in a spiked crystal crown and navy fur-lined mantle mid-cast, throwing a single giant luminous six-pointed ice star from her hand toward the left. Stern profile, a single sweep of flying white hair, deep indigo night behind.
```

### [逐风少主](../assets/heroes/PF1_HERO_RIDER.webp) · [铜角可汗](../assets/heroes/PF1_HERO_BULL.webp) · 赤翎鹫王 · [曙光狮后](../assets/heroes/PF1_HERO_LIONESS.webp)

头像取自 [rising](../assets/cards/rising.png) 按行读取的第 2 至 5 格。

```text
TOP LEFT — Young adult centaur prince with horse ears, black hair, thin brass circlet and a streaming red scarf at full gallop, looking back over his shoulder as he lets fly one bright ring of gold from his hand. Low diagonal composition, pale windy peach sky. Show where his athletic human torso joins his black stallion body.
TOP RIGHT — Massive dark bison king in a brass crown and plain golden armor. Head lowered, curved horns thrust forward. His huge shoulder braces behind the raised edge of a gleaming curved copper shield in the foreground. Low defensive pose, powerful silhouette against dark ember red.
BOTTOM LEFT — White-headed vulture king with hooked beak, red feather ruff and a single gold clasp. Plummets diagonally downward, wings swept back in a tight dive, talons carving one golden crescent of light across the deep crimson below. Striking shape from above.
BOTTOM RIGHT — A golden lioness queen with a slim golden crown and ruby earring bursts forward through golden dawn light, her long scarlet cape sweeping up to one side, one paw reaching high overhead in victory. Face turned up and left, seen from below. Clear peach sunrise behind.
```

### [苔谷药师](../assets/heroes/PF1_HERO_HERBALIST.webp) · [玄甲长老](../assets/heroes/PF1_HERO_SHELL.webp) · [花角鹿王](../assets/heroes/PF1_HERO_STAG.webp)

头像取自 [rising](../assets/cards/rising.png) 按行读取的第 6、8、9 格。

```text
TOP LEFT — A wise and kind elderly woman in a moss green hood with gray braid bends low, carefully pouring a drop of brilliant golden medicine from an amber vial onto the bandaged orange forearm of a tiger with black stripes entering from below. Just the paw of her patient. Quiet close-up in deep forest shadow, warm reflected light on her smile.
BOTTOM LEFT — A giant elderly tortoise with a mossy craggy shell and amber eye, planting one huge forefoot before us. The rim of the shell lights with a single arc of emerald magic. Intimate low angle, pale mint mist, colossal yet benevolent.
BOTTOM RIGHT — The regal golden stag with flowering antlers and deep green velvet cloak bows his head down in profile to touch his nose to two little luminous golden acorns nestled together on moss. Antlers framing the upper edge. One large white blossom. Warm amber against calm dark green.
```

### 青雾豹姬 · [蚀月星使](../assets/heroes/PF1_HERO_ECLIPSE.webp) · 潮汐领航员 · [漏刻守望者](../assets/heroes/PF1_HERO_CLOCK.webp)

头像取自 [rising](../assets/cards/rising.png) 按行读取的第 10 至 13 格。

```text
TOP LEFT — A female black panther with piercing green eyes beneath a flowing emerald hood with a simple gold diadem and a single jade gemstone. Seen from below, creeping silently down a diagonal tree limb toward us, one black forepaw outstretched, her veil billowing sideways. Pale jade fog.
TOP RIGHT — A young adult silver-haired astronomer in midnight blue with a ruby crescent circlet, leans down in profile over still water. She lifts a single large brilliant crimson crescent moon out of the surface on one fingertip. Its red light reflected on her face in the deep navy night.
BOTTOM LEFT — A dark-skinned athletic adult tide navigator with flying dreadlocks, shell earrings and a fine white wave stripe on his cheek, twisting in a blue coat, arms out for balance while riding the single smooth arc of a curling turquoise wave. Fast low diagonal silhouette against pale seafoam light. No spray.
BOTTOM RIGHT — An old man in a deep blue hood, curled white moustache, white beard, bright blue monocle, turns a tilted big brass hourglass upside down between his hands so its luminous gold sand runs upwards. Intent gaze focused on the hourglass, warm light against deep sapphire shadow.
```

### [云巅唤雷师](../assets/heroes/PF1_HERO_TEMPEST.webp) · 巡海星鲸

头像取自 [rising](../assets/cards/rising.png) 按行读取的第 14、15 格。

```text
Use case: stylized-concept. One wide landscape 2:1 atlas, exactly TWO independent square fantasy illustrations side by side, touching at the exact vertical midline. One row only. Zero margins, zero gutters. Each square is a new painted action scene for a small game card. Image 1 is ONLY a casting sheet. Keep the heroes in their respective left and right squares and preserve their identities, ages, faces and colors. Invent entirely new poses.
Art direction: striking simplicity, lush hand-painted gouache fantasy key art. Design for instant clarity at 90 pixels. One large heroic silhouette, one decisive storytelling gesture, one luminous accent. A close dynamic view full of movement, never a static headshot. Face large and easy to recognize. Powerful shape language, believable mature proportions, sculpted planes of color, broad confident brush shapes. Fine edges reserved for the eyes. Deep unified shadows, beautifully lit faces. Let 35% of each square breathe as smooth, quiet negative space in a contrasting value behind the hero. Background just a soft atmospheric color wash with one broad sweep of light. Rich restrained colors. No busy textures or little flecks anywhere. No scenery clutter, extras, patterns, particles, sparks, filigree, scattered leaves, strand-by-strand hairs, halos of debris, noise, heavy outlines, chibi, text, lettering, frames, logos, dividers or UI.
Image 2 is ONLY the target painting style, level of simplicity and finish. No characters from image 2. Paint the following heroes of image 1, in the same clear, uncluttered style as image 2. Use a different strong gesture and silhouette in each scene.
Output only TWO square paintings in a single horizontal row as in image 1. Image 2 is for style alone.
LEFT — An adult female storm mage with olive skin, dark flying hair, silver earrings and brooch, navy cloak. Seen from above, she sweeps one open hand sharply downward and hurls a single huge white zigzag of lightning down across the foreground. Intense downturned face, violet and indigo clouds in the distance. A strong diagonal, sharp clean bolt with no little branches.
RIGHT — A magnificent blue humpback whale arcs out of the sea toward the upper right in a joyful twisting breach. A small simple constellation of four glowing gold stars along the flank. Wide ivory pleated throat, smooth curved back, a single long pectoral fin on the visible side reaching downward. The dark whale fills the square against luminous pale turquoise sky, above one sweeping wave. Bold and serene, no other creatures, no splashes.
```

### 施法手势修正

将以下卡面单独取出，用内置 imagegen 修正手势，缩回各自的原尺寸。共同开头如下。

```text
Use case: precise-object-edit. Image 1 is a finished original square fantasy game painting needing a small anatomical correction. Retouch ONLY the specified hand. This is a close-up in a collectible card game. Paint an anatomically correct natural hand with exactly FIVE clearly readable digits: four distinct fingers AND a thumb, believable organic knuckles, clean silhouette, naturally relaxed variation in finger angles and lengths. Preserve the subject's identity, face, gesture, signature magic, exactly the same framing, light and colors and the broad, beautifully simple gouache brushwork. No extra effects, details, lettering or borders.
```

[PF1_HERO_TEMPEST](../assets/heroes/PF1_HERO_TEMPEST.webp)

```text
Correct the large splayed casting hand in the lower-left foreground (around 38%,66%). Add the missing little finger on its left edge and keep the thumb at the right. Back of the hand facing us. The white lightning bolt still leaps from the index fingertip. Do not touch the small distant hand at upper right.
```

[PF1_HERO_FROST](../assets/heroes/PF1_HERO_FROST.webp)

```text
Correct the ice queen's bare casting hand in the foreground reaching diagonally upward toward the ice star. The hand is currently missing a finger. Redraw it with an open palm and a graceful fan of four fully formed fingers reaching toward the glowing star at upper left, plus one distinct thumb. Make a beautiful spell-casting gesture.
```

[PF1_HERO_RIDER](../assets/heroes/PF1_HERO_RIDER.webp)

```text
The prince has just released the glowing ring. Redraw his whole outstretched bare hand beyond the gold wristbands on the upper right, fingers pointing right, opening elegantly as he throws. Separate the index, middle, ring and little fingers, plus thumb. The flying ring is unchanged. Keep the same torso, stallion body, long red scarf and face.
```

[PF1_HERO_MIRROR](../assets/heroes/PF1_HERO_MIRROR.webp)

```text
Correct the blue merman's outstretched blue hand as he reaches forward toward the triangular glass shard. The side facing us is the back of the hand. One extended index finger just about to touch the glass, the other three fingers gently curled underneath, thumb on the far side. Clear, graceful gesture. Keep the same blue skin color.
```

## 九位英雄换将

后续版本见[小尺寸重绘](#小尺寸重绘)和[霜泉灵女的霜精灵造型](#霜泉灵女的霜精灵造型)。初版卡面和场景使用内置 imagegen 生成。每组按左上、右上、左下、右下排列。头像参考提交 `b60a34c` 中的 `assets/cards/khanate.png`，再以新头像图集为参考生成同组的场景。以下为各组初版的完整提示词。

- 头像在 [游戏图集](../assets/cards) 中保留原卡所在的格子，原图集中的其他格子保持不变。新衍生小兵在 [echoes.png](../assets/cards/echoes.png) 中从左到右为残影、树卫。绯契使用 [pact.png](../assets/cards/pact.png) 第四行第三格。
- 九幅[英雄场景](../assets/heroes)按卡牌 ID 保存为 WebP，每边内缩 4 像素取景。衍生小兵和法术只使用头像图集中的画面。
- 官网图鉴按相同位置取景。霜泉灵女和翠冠驭灵者的横幅见[官网美术](官网美术.md#九位英雄换将)。

### 绯影猎姬、霜泉灵女、赤焰舞者、不灭先锋

卡面

```text
Use case: stylized-concept. Create one production-ready FOUR-ICON card art atlas for the original game Prismfront. Image 1 is a style and grid reference only. Replace every subject. SQUARE canvas, full bleed, exactly 2 by 2 seamless grid of four separate square oil paintings, meeting exactly at 50 percent horizontally and vertically. No gutters, margins, grid lines, frames, letters, words, watermarks or panels overlapping each other. Four cohesive bust portraits filling the frame of each square, face or point of focus at 50% across and 42% down each square. Each must read as a recognizable icon at very small sizes. Different action and silhouette in each. Museum-quality classical fantasy paintings in oils on linen, luminous real naturalism, distinctly painted by hand with confident brushwork, deep colored tenebrist backgrounds, raking light from above left, sparse flecks of impasto at the point of focus. Mythic and noble, historical fabrics and weathered jewelry, sculptural faces and expressive eyes. Absolutely no anime, no 3D render, no modern clothing, no photograph. Wholly original designs for a new world, unrelated to any franchise. No copied faces or subjects. The four tiles in reading order:
UPPER LEFT. Vermilion Shadow. An agile adult woman of the desert lion clan, near profile turning towards us, sharply alert hazel eyes, deep brown skin. Her distinctive half-mask of carved dark red lacquer across the eyes looks like a stalking lioness with gracefully raised feline ears, gold filigree whiskers on cheekbones; black rope braids blown across a scarlet silk high collar against oxblood night.
UPPER RIGHT. The Well of Winter. A tranquil mature south Asian woman conjurer, soft expression and bright silvery eyes. Rich dark teal hair in an intricate high plaited bun, delicate circlet of silver kingfisher feathers, large suspended teardrop ice jewel beside her ear, high neck ultramarine silk embroidered with silver rain, soft turquoise light of a glacial spring rising from below, deep navy shadows.
LOWER LEFT. Ember dancer. A jubilant adult fire dancer with glowing warm brown skin, short tight black curls and asymmetric wide fan headdress of molten gold phoenix feathers hotter at the tips, bold gold ear cuffs, ceremonial layered ruby fabric fully clothed. A ribbon of flame curls around her shoulder, her face raised to the rising light. Carmine background.
LOWER RIGHT. Undying Vanguard. A mighty adult ram-headed humanoid with great weathered curling horns, resolute black face of a ram with fine glowing cracks like an extinguished coal coming back to life, tattered red and bronze cloak over scorched black lamellar, orange firelight behind, against deep red.
```

场景

```text
Use case: stylized-concept. Produce a square card game atlas of FOUR NEW narrative action SCENE paintings in the exact same order as the four hero portraits in reference image 1. Their faces, clothing, jewelry, species and colors must clearly be the same original characters as in the portraits. Repaint with entirely new poses and environments. Do not merely reproduce the portrait poses. EXACT 2 by 2 grid. Edges meet at the exact 50% centerlines. Each is a separate square full-bleed card illustration with rich visible traditional fantasy oil brushwork, powerful visual clarity, classical natural human and animal anatomy, dramatic chiaroscuro and epic cinematic lighting from a physical light source. Vibrant, magical, in motion, emotionally charged. Finely painted, no photobashing or CGI. Each hero dominates their tile, dynamic waist or chest up, clear face near upper center, color-coded environment with atmospheric depth. Close enough to read at playing card size. Absolute prohibition on letters, text, symbols resembling writing, costumes from existing IP, watermarks, signatures, frames, card UI, borders, overlap, gaps or gutters. Original mythic world.
UPPER LEFT: The woman with the lacquered crimson lioness half-mask vaults low across rooftop tiles towards the viewer, focused, her long black braids and scarlet cloak whipping out, sun rays projected through a line of vermilion arches, wavering shadows and a trail of red silk in her wake.
UPPER RIGHT: The serene woman with the kingfisher circlet and dark teal bun stands at a frozen spring where her extended hand coaxes an ascending spiral of melting frost and shining blue crystal drops into the sky. Flowing ultramarine sleeves with silver rain embroidery, icy cliffs, luminous wintry backlight.
LOWER LEFT: The joyful phoenix-feather-crowned adult woman dances in a sunlit carmine palace court, both hands gracefully conducting three clearly distinct flowing ribbons of fire, red fabric and gold, powerful warm rim light.
LOWER RIGHT: The strong black ram humanoid rises from a field of glowing coals, his eyes smolder like fire and an immense phoenix-shape in the ash billows up behind his broad shoulders and scorched bronze armor. A torn red banner in background.
```

### 翠冠驭灵者、雾林猎后、森林孕育者、树卫

卡面

```text
Use case: stylized-concept. Create one production-ready FOUR-ICON card art atlas for the original game Prismfront. Image 1 is a style and grid reference only. Replace every subject. SQUARE canvas, full bleed, exactly 2 by 2 seamless grid of four separate square oil paintings, meeting exactly at 50 percent horizontally and vertically. No gutters, margins, grid lines, frames, letters, words, watermarks or panels overlapping each other. Four cohesive bust portraits filling the frame of each square, face or point of focus at 50% across and 42% down each square. Each must read as a recognizable icon at very small sizes. Different action and silhouette in each. Museum-quality classical fantasy paintings in oils on linen, luminous real naturalism, distinctly painted by hand with confident brushwork, deep colored tenebrist backgrounds, raking light from above left, sparse flecks of impasto at the point of focus. Mythic and noble, historical fabrics and weathered jewelry, sculptural faces and expressive eyes. Absolutely no anime, no 3D render, no modern clothing, no photograph. Wholly original designs for a new world, unrelated to any franchise. No copied faces or subjects. The four tiles in reading order:
UPPER LEFT. The Pact keeper. A serene old tree spirit in human form with olive brown bark skin, long white beard entwined with moss and a crown of tightly folded fiddlehead ferns; a tiny yellow moth of light alights on his raised forefinger near his knowing smile, shadowy emerald forest ground.
UPPER RIGHT. Mist huntress. Powerful adult female black panther humanoid with expressive feline face, watchful pale green eyes, heavy gold moon-shaped ear ring, green velvet hood lined with white mist and patterned leather mantle. Low prowling three-quarter view, fog in green mountains behind.
LOWER LEFT. Keeper of the saplings. A wise ancient white elk stag in profile with a sculptural branching green-oak crown grown from immense antlers, small luminous golden acorns nestled among the leaves, ivory white mane and ornate green collar, warm morning light against forest green.
LOWER RIGHT. Oak Sentinel. A stout small living tree golem standing guard, its dark knotted figure formed of curved interlocking oak roots and layers of bark like a shell, a face with two small golden eyes glowing from the oak, leafy shoots, sprouting moss on its high shoulders. Silhouette like a standing tree trunk, tender but determined. Leaf green background.
```

场景

```text
Use case: stylized-concept. A high resolution SQUARE game atlas of FOUR separate original narrative fantasy oil paintings for the four respective portraits in reference image 1 in the very same square order. Repaint their poses dynamically in a magical world. Keep each identity, facial structure and jewelry true to its reference. EXACT 2 by 2 grid, four independent full-bleed SQUARE paintings meeting at exactly 50% centerlines. No margins, gutters, gridlines, shared elements, text, numbers, watermarks, UI or frames. Painterly realism, classical atmospheric master oils on canvas, luminous impasto accents, sculptural chiaroscuro. Magical, epic yet readable and personal, high contrast. Each distinct heroic face is near the top center of their square, filling each square in a dynamic waist-up composition. No anime or CGI. The original characters:
UPPER LEFT: The kind old moss-bearded pact keeper sheltering a newborn luminous moth of vivid yellow light as a timid russet fox presses in and nuzzles him in a dark emerald forest. Golden threads entwine them both.
UPPER RIGHT: The black panther huntress in dark green embroidered mantle and a crescent-shaped earring, leaping out of the pale emerald fog in the treetops, commanding a smaller spotted leopard down at the left corner to charge. Huge wet leaves brush past.
LOWER LEFT: The powerful ancient stag with white mane and oaken branch antlers lowers his mighty head to breathe warm golden light onto a luminous green sprout pushing through the old roots of the forest; dappled sun rays slant from above.
LOWER RIGHT: A compact, bulky living oak tree sentinel with overlapping bark scales, leafy shoots, and golden eyes, springing up out of lush moss on massive intertwined oak roots in a defensive stance sheltering a flower underneath.
```

### 镜界行者、天穹蓄雷者、残影、绯契

卡面

```text
Use case: stylized-concept. Create one production-ready FOUR-ICON card art atlas for the original game Prismfront. Image 1 is a style and grid reference only. Replace every subject. SQUARE canvas, full bleed, exactly 2 by 2 seamless grid of four separate square oil paintings, meeting exactly at 50 percent horizontally and vertically. No gutters, margins, grid lines, frames, letters, words, watermarks or panels overlapping each other. Four cohesive bust portraits filling the frame of each square, face or point of focus at 50% across and 42% down each square. Each must read as a recognizable icon at very small sizes. Different action and silhouette in each. Museum-quality classical fantasy paintings in oils on linen, luminous real naturalism, distinctly painted by hand with confident brushwork, deep colored tenebrist backgrounds, raking light from above left, sparse flecks of impasto at the point of focus. Mythic and noble, historical fabrics and weathered jewelry, sculptural faces and expressive eyes. Absolutely no anime, no 3D render, no modern clothing, no photograph. Wholly original designs for a new world, unrelated to any franchise. No copied faces or subjects. The four tiles in reading order:
UPPER LEFT. Walker of mirrors. A lean male sorcerer in his prime with weathered olive skin, long flowing silver hair tied up high with an indigo ribbon, one eye covered by a faceted triangular mirror monocle. Stern gaze, silver and lapis scholar's robes, hints of mirror shards glinting behind him in cobalt darkness.
UPPER RIGHT. The Tempest keeper. A majestic storm petrel bird-headed humanoid sorcerer with dark blue feathers, white swept-back crest, tiny silver star chain, deep purple clouds, brass orrery high collar, a narrow arc of white lightning runs between two floating pieces of azurite close to its face. Indigo ground.
LOWER LEFT. Afterimage. A vanishing ethereal silhouette: a translucent, faceted, pale-blue glass doppelganger of the silver-haired mirror sorcerer above, in profile facing the other way, almost a human-shaped sheet of crystal with no visible facial details. Edge glowing light blue against deep navy, dissolving into fragments on one side.
LOWER RIGHT. Crimson vow, a spell. In the center a highly iconic blood ruby lioness-shaped masquerade half-mask with gold inlay, wrapped in one gracefully looping scarlet silk ribbon, catching a sharp sunbeam against black cherry darkness. No person. Magical and radiant.
```

场景

```text
Use case: stylized-concept. A new SQUARE atlas, four separate full bleed fantasy scene illustrations in a precise 2 by 2 square grid, edges meet at the exact 50% vertical and horizontal centerlines. Identical characters as image 1, in the same order and matching colors, but repaint as dynamic narrative action scenes. Keep each face, species and unique jewelry faithful to the reference. EACH hero fills the square, in a dynamic waist-up or chest-up composition, with the face in upper center and main effect in lower half of individual square. Traditional fantasy oils on canvas, visible painterly strokes, glowing light, sculptural clarity. Classically painted with a sense of drama and a powerful focal point, epic, premium game illustration. No text, brands, letters, signatures, borders, UI, margins or gutters anywhere. No anime or CGI.
UPPER LEFT: The intense silver-haired man with triangular mirror monocle steps through a tilted rippling portal in a vaulted midnight blue observatory, long indigo silks streaming across the foreground, a luminous blue translucent afterimage of himself echoing behind him. Turquoise light.
UPPER RIGHT: The stormy bird-headed scholar with a blue feathered face and white crest and brass orrery gorget conducting a giant fork of lightning across exactly three glowing blue orbs suspended in the gale. A furious blue-violet thunderstorm against a dark sea.
LOWER LEFT: Ghostly icy blue translucent faceless specter with rippling ghost hair, dissolving into glass mirror shards in a midnight blue chamber of mirrors.
LOWER RIGHT: A red ribbon and a red golden lioness mask, floating in a beam of brilliant crimson light above the dark tiled roofs of an ancient fortress.
```

## 小尺寸重绘

用内置 imagegen 分别重绘九位英雄的头像和场景，另改了残影、树卫和绯契。以选牌和战场中的实际大小检查轮廓。人脸、手势和代表技能的一道光优先，背景、披风和头发用大块明暗区分。去掉漂浮光点、散落冰屑、火星、密集刺绣和金属碎纹。

第一张图为换将初版的四宫格原画，对应提交 `88b234a`。第二张图为[原有场景的笔触与明暗参考](../assets/heroes/PF1_HERO_DUEL.webp)。每次使用共同提示词，换行后接一组描述。原画顺序均为左上、右上、左下、右下。

- 卡面取自重绘后的头像组，按原坐标打包到 [PNG 图集](../assets/cards)中的 `academy`、`grove`、`khanate`、`tide`、`rising`、`pact` 和 `echoes`。官网需要的五张图集另存为同名 WebP。
- [英雄场景](../assets/heroes)从场景组每格四边各内缩 4 像素，按原卡牌 ID 保存为 619 × 619 的 WebP。场景组中额外画出的衍生小兵和法术不打包。
- 官网横幅的重绘提示词见[官网美术](官网美术.md#横幅简化)。

### 重绘共同提示词

```text
Use case: identity-preserve. Image 1 is the four-square edit target from our own game Prismfront. Image 2 is only a reference for the desired simplicity, dramatic lighting and classical painted surface. Do NOT copy its subject. Hand-repaint the four original characters of Image 1 with the same facial identities, skin tones, expressions, poses, species, direction, palette, positions and distinctive silhouettes, while removing the visual clutter. The most important change is a very large reduction in detail. These will be printed at only 90 pixels across. Group colors and values so they read instantly from a distance. In each tile use a single, strong sweep of raking light on the face, rich deep shadows as broad continuous shapes, a few beautifully placed, wide soft-edged brush strokes, smooth luminous paint and simple contours. Keep natural anatomy and expressive eyes in realistic classical oil portraiture, with care and precision only at the faces. Make light and shadow feel sculpted, not flat. Rich in tone, extremely quiet in texture. Group hair into solid flowing locks. Clothes are plain velvet or silk with a few large folds. Simplify all ornament to a single broad shape. Unbroken areas of quiet color must occupy most of each picture.
REMOVE all stippling, speckling, sparks, dots, floating lights, embers, droplets, confetti, debris, grain, flecks, glints, flying petals, filigree, embroidery, scratches, tiny leaves, fussy detail, broken brush textures, stray hair strands, and repeated patterns everywhere. No sharpening halos, HDR noise or blur filter. Never a photograph, cartoon, 3D render, anime or flat graphic.
Keep exactly the input SQUARE 2 by 2 atlas, four independent full-bleed square paintings touching at the exact middle of each axis. Straight edges with no divider, no gutter, no border, no letters, text, frames, logos, signatures or UI. No part of one picture crosses into another.
```

### [绯影猎姬](../assets/heroes/PF1_HERO_LIONESS.webp) · [霜泉灵女](../assets/heroes/PF1_HERO_FROST.webp) · 赤焰舞者 · [不灭先锋](../assets/heroes/PF1_HERO_RIDER.webp)

头像

```text
These are 4 tight bust portraits. Keep the close crop of Image 1. Soft and absolutely plain dark colored backgrounds. Keep the eyes and faces the focal points.
UPPER LEFT. Deep brown-skinned woman in three-quarter turn in the crimson cat-eared half-mask. Keep her smart hazel eyes, a simple gold edge on the mask, a large neat sweep of black braids, and pure plain scarlet cloak. Deep wine ground.
UPPER RIGHT. Tranquil mature South Asian woman with silvery eyes, swept-up dark teal bun, simplified silver feather band and just one drop of ice as an earring. Smooth cobalt high collar, no patterns, navy teal ground.
LOWER LEFT. Joyous brown-skinned fire dancer with cropped black curls, plain gold earring, deep ruby silk, a simple broad fan of three or four flame-gold feathers rising from her brow. One soft warm arc of light at the shoulder, deep carmine ground.
LOWER RIGHT. Resolute black ram-headed man with warm eyes, bold monumental pair of curved horns lit on one edge, plain red mantle held by a simple bronze round clasp, dark wine ground. Keep a single smooth line of warmth on the cheek.
```

场景

```text
These are four dynamic narrative scenes. Keep the physical gestures, perspective and magic, and remove almost all environment detail. Bring the heads and upper bodies closer so their faces anchor each picture.
TOP LEFT. The dark-skinned woman with the crimson feline eye mask and very dark swept braids crouches in a swift low leap towards us. Emphasize the crimson mask and the foreshortened hand braced on a single smooth dark ledge. Her plain scarlet cloak sweeps back. Replace the entire busy city with one deep wine shadow and one warm soft diagonal wedge of light, a single distant suggestion of an arch. No tiles.
TOP RIGHT. The South Asian woman with her dark teal bun, silver feather band and a single large blue drop earring raises her open palm. Plain cobalt robes. One broad, fluid, luminous translucent ice-blue ribbon curls gracefully up to her palm. A quiet teal glacial gradient, soft distant mountain silhouette. No crystals or splashes.
BOTTOM LEFT. The joyful brown-skinned dancer with cropped curls and broad molten gold feather fan tilts her face up, one arm high, one low. Deep plain carmine fabric. One flowing simple golden flame ribbon loops in an S across the scene, clearly separated from her face and arms. A soft warm atmospheric red court in shadow. No architecture or confetti.
BOTTOM RIGHT. The dark ram-headed warrior with large curled horns and an unbroken plain scarlet mantle extends his hand as he rises. Single broad bronze breastplate. Behind him one majestic orange phoenix in flight made of a single sweep of fire against deep red smoke. No scales, little tongues of fire or ground detail.
```

### [翠冠驭灵者](../assets/heroes/PF1_HERO_GREEN.webp) · 雾林猎后 · [森林孕育者](../assets/heroes/PF1_HERO_STAG.webp) · [树卫](../assets/cards/echoes.png)

头像

```text
These are four powerful close cropped bust portraits against dark deep forest green grounds. Keep only the large defining shapes and the focal faces in the light. No visible environment. No foliage textures, no flowers or flecks.
UPPER LEFT. Kindly old woodland spirit, wise aged face smiling at one golden butterfly on his raised finger, flowing white beard painted in large locks, a simple crown of three rolled fern fronds and plain deep green cloak.
UPPER RIGHT. The black panther woman with a single simple gold crescent earring, pale green eyes, plain moss green hood and one forepaw braced on a dark ledge. A diagonal wash of mist in the distance. No quiver.
LOWER LEFT. Noble white stag in profile against deep quiet forest green, upward gaze, warm ivory flowing mane. Keep the large dark antlers beautifully legible and almost bare with one sprig of oak and one golden acorn. Plain deep green cloak with one simple round gold clasp.
LOWER RIGHT. Protective tree guardian formed of just a few large sculptural, interlocking wooden planes. Characterful heroic wood face, subtle amber eyes, wooden hands clasp a plain staff. A single sprig with two bold fresh leaves emerging at the shoulder.
```

场景

```text
These are four dynamic narrative scenes. Keep only the important storytelling gestures, characters and light. Enlarge their upper bodies slightly. Use luminous forest greens with soft golden light and distant silhouettes of tree trunks in mist. Environments are beautifully sparse, mostly moody color fields. No streams of magic, fern textures, acorns, flecks or busy foliage anywhere.
TOP LEFT. The kind old woodland man with long silver beard, crown of a few rolled green ferns, moss green plain cloak. He gently embraces the rust colored fox, and one large golden butterfly glows in his cupped palm. Soft amber light touches his smiling face, closed eyes and the fox's muzzle. No flowers.
TOP RIGHT. The sleek dark female panther hunter with plain green hood and simple gold crescent earring leaps to the right with one large black paw outstretched. Green fabric billows behind her. Beneath her a single smaller ocher hunting cat leaps in the same direction, softly in shadow, barely any markings on it. Smooth pale green mist in the distance.
BOTTOM LEFT. The noble cream white stag with plain deep green cloak and large clean branching antlers lowers its head over a single glowing seedling with two broad leaves. Soft golden light on the face. One plain gold medallion, bare antlers. Clear negative space.
BOTTOM RIGHT. A colossal tree guardian protecting a single pale flower below with a huge wooden hand. Head and body formed from a few very large smooth interlocking planes of wood and moss, amber eyes. One soft shaft of gold light.
```

### [镜界行者](../assets/heroes/PF1_HERO_BLUE.webp) · [天穹蓄雷者](../assets/heroes/PF1_HERO_TEMPEST.webp) · [残影](../assets/cards/echoes.png) · [绯契](../assets/cards/pact.png)

头像

```text
Four tight icons. Keep the exact crop and focal point of each tile with simple dark negative space around it.
UPPER LEFT. The tanned silver-haired man with a simple triangular glass eyepatch, a high ponytail tied with one blue ribbon, blue mantle with one simple bronze clasp. Painterly warm sunlight on his face. Solid midnight blue ground, no shards.
UPPER RIGHT. Indigo raven mystic with a long white feather crest rising from his head in two solid bands. Alert gaze, plain purple cloak with one architectural collar of smooth gold. Only two blue stones with one clean bolt of lightning connecting them. Simple atmospheric indigo background.
LOWER LEFT. A transparent blue glass mirage of the mage in profile turning to the left. Keep his high ponytail. Make him a radiant clean silhouette with a few large broad translucent glacier planes, lit along one edge by soft cyan light on a dark navy ground. Unbroken, no shards or cracks.
LOWER RIGHT. Inanimate, symmetrical crimson feline half mask with gold edging and sharp ears. Empty black eye openings. Smooth red lacquer with one large jewel in the center. A sweeping single scarlet band of plain silk on a deep wine ground. No person behind the mask.
```

场景

```text
These are four narrative paintings. Strong unbroken mid-tones, graceful diagonals, bare deep blue and purple atmospheric backgrounds, large gestures, beautiful quiet shadows. Enlarge the two heroes' faces slightly.
TOP LEFT. Our warm brown-skinned wizard with silver hair swept into a high ponytail, one triangular glass eyepatch and a plain flowing cobalt coat reaches forward. Keep the arch of the mirror, a single simple sweep of cool cyan glass on the right, with his dim transparent head in profile reflected behind it. Eliminate all background objects and architecture. No small shards.
TOP RIGHT. The indigo raven mystic with the smooth white windswept crest, a single broad plain gold collar and purple mantle. Keep three blue orbs held in two talons. Connect the three orbs by ONE clean angular band of white-violet lightning with no branching. Deep violet stormy sky painted in broad quiet planes. No waves, trinkets or background lightning.
BOTTOM LEFT. His ethereal icy-blue reflection in left-facing profile, ponytail and arm extended. A smooth translucent ice sculpture in luminous large facets against a simple midnight ground. No shards or mirrors.
BOTTOM RIGHT. A single floating ruby cat-eared half mask, two empty black eye openings, smooth red lacquer with a simple gold edge and broad plain scarlet ribbon against deep wine red shadows. Remove the city.
```

### 镜界行者与天穹蓄雷者的场景修正

将上一组场景作为唯一输入图，修正手势、镜中眼罩和闪电走向。

```text
Use case: precise-object-edit. Image 1 is the artwork to correct. Retain the exact same SQUARE 2x2 composition, subject positions, dramatic lighting, colors and broad, simple painterly oil style in each quadrant. Preserve the beautiful large quiet shapes and all identities. Only correct two things in the TOP row.
UPPER LEFT ONLY: the white-haired man's outstretched hand needs a natural, anatomically correct shape, with exactly FIVE clear separate human digits (thumb and four fingers) all visible, all inside his own quadrant, including the tip of his pinky. Pose his right hand open, gently fanning in perspective, a little higher so it is wholly in frame. His luminous mirror reflection should bear his same simple triangular eyepatch.
UPPER RIGHT ONLY: The three blue orbs between the raven's talons should be connected in the same order by a clean, natural, white-violet lightning bolt with just two or three zigzags between each pair, with a gentle luminous glow. NO straight connector lines, NO arrows or arrowheads. No branches, dots or sparks. Keep the raven as-is.
Do not change the lower two paintings. No added detail. No noise, scattered specks, filigree, sparks, embroidery, small decorations, stars, markings, paper texture, borders, words, type or signatures. Keep the four pictures completely separate, meeting precisely at 50 percent, full bleed.
```

## 赤焰舞者与蓝色专属卡

这组插图由内置 imagegen 生成。赤焰舞者沿用原来的卷发、金羽冠和扇形耳环，改穿群青色舞衣。让钴蓝占据大色块，橙金色火光勾出手势和施法目标。四张法术分别描绘为友军加冕、引火突袭、近身烙印和击碎黑日。

### 英雄场景

参考图依次为赤焰舞者原画和当时的霜泉灵女场景，均可在提交 `a33a9b6` 的 `assets/heroes` 中找到。当时的场景用于英雄大卡、详情和官网。

```text
Use case: identity-preserve. Single square full-bleed hero illustration for Prismfront, our original fantasy card game. Repaint image 1, Ember Dancer, as the blue faction's fire sorceress in a new action scene. Image 2 only for the game’s classical oil brushwork and cool blues, do not borrow her features. Keep the very same adult woman from image 1, with deep warm brown skin, short black curls, joyful confident expression, fan-shaped gold earrings, gold cuffs and a sweeping asymmetric crest of golden phoenix feathers. Now in windblown rich lapis blue silk with a high gold collar and an indigo sash. Make her magical and unmistakable.
A dancer in the act of spellcasting. She twists toward us with a smile of fierce delight, commanding a single, large, exquisitely legible phoenix MADE OF FIRE that bursts from her palm. Her foreshortened arm sweeps across the lower foreground toward the right. The bird's molten gold head, curved beak, one great upswept wing and white-hot feather tips emerge from a flowing ribbon of flame in a graceful spiral. Light the face and fingers with that same source. A vivid blue twilight sky above half-seen monumental arches in the distance. Deep sapphire blue must predominate with a single blazing vermilion and gold accent. Give it the breathtaking magic of a myth.
Bold, dynamic, waist-up composition, head near upper center-left, big clear luminous face and bird silhouetted separately. Traditional old-master fantasy oil painting, tactile broad brush marks, sculptural realism, strong warm-cool chiaroscuro, soft edges in shadows and restrained impasto highlights. Match the references' uncluttered design at small scale. Natural shoulders and beautiful anatomically correct hands. No clutter, confetti, excessive sparks, digital glow FX, filigree noise, text, runes, signatures, borders, panels, card frame or UI. No CGI or anime. One square painting.
```

### 头像与专属卡

两张 2 × 2 图集的输入依次为新版英雄场景、[镜海使者的图集](../assets/cards/reflections.png)。头像组再加入 `41f1042` 中的 `assets/cards/caldera.png` 作为第三张参考图。按下表把生成的方图放回各自的图集，保留其余格子。官网头像从更新后的 [khanate](../web/site/images/khanate.webp) 右下角取景。

| 图组 | 左上 | 右上 | 左下 | 右下 |
| --- | --- | --- | --- | --- |
| 头像和小兵 | [赤焰舞者](../assets/cards/khanate.png) 右下 | R23 火羽渡鸦 左下 | [R34 赤阳灵狐](../assets/cards/sunrise.png) 左上 | R24 日轮司炬 右下 |
| 法术 | R08 赤日加冕 左上 | R09 烈日突袭 右上 | [R25 焚心烙印](../assets/cards/oath.png) 左上 | [R35 碎日](../assets/cards/sunrise.png) 右上 |

每组使用以下共同开头，换行后接对应的画面描述。

```text
Use case: stylized-concept. Repaint Image 2 as a NEW card art atlas for our original game Prismfront. Image 1 is our own new Ember Dancer character and color reference. She is a radiant adult woman with warm dark brown skin, short black curls, a distinctive swept fan of golden phoenix feathers on one side, large gold fan earrings, gold cuffs and flowing ultramarine blue silk. Preserve her exact identity across the set. Image 2 provides the traditional painting style, crop, values and precise grid, replace ALL subjects with the ones below.
Produce ONE square canvas with EXACTLY 2 by 2 equal square, independent, full bleed oil paintings, adjoining precisely at the 50% centerlines. Absolutely NO gutters, margins, separators, shared elements, crossing over, frames, lettering, calligraphy, signatures or UI. These paintings must read clearly when each is separately displayed 100 pixels wide. Keep key faces inside the central 75%, keep top left corners quiet. Paint four very distinct, unmistakable silhouettes. Lush classical high fantasy oils on linen, raking light on sculptural, anatomically believable forms, rich layers of painterly pigment, selective impasto, confident lost edges into large quiet masses of shadow. Each painting is unmistakably BLUE, jewel-toned lapis, cobalt and midnight-blue darkness, with ONE striking accent of luminous vermilion-gold fire casting warm reflections. A legendary world seen by firelight. No visual clutter, no tiny sparks everywhere, ornate noise, anime, photography, 3D gloss or digital effects.
```

#### 头像和小兵

```text
Four close-up ICON portraits. Image 3 provides only the raven and the torch keeper identities from its bottom two paintings. Use the same creatures in new poses and BLUE colors. No red backgrounds or red clothes.
UPPER LEFT — Ember Dancer. An intimate, heroic close-up of ONLY the woman in image 1. Face very large, centered, eyes 43% down, turned three quarters toward us with a fierce joyful smile and direct gleaming gaze, gold feather crest sweeping out to the left, lit by one flame curling from her blue-draped shoulder along the right edge. Midnight-blue ground. No hands or bird.
UPPER RIGHT — Cinder Raven. A single majestic blue-black raven swooping down, eye like a drop of molten amber, massive hooked glossy black beak, wing thrown up behind it. The ends of its blue wing feathers are turning into golden fire in a single bold diagonal. Moonlit blue clouds.
LOWER LEFT — Sunfire Fox. A vivid, sharp-eyed red fox familiar with a white muzzle, curled in an elegant C around a great curling tail made of flame. It glances back over its shoulder, large triangular ears, one little lapis jewel at its throat. Strong clear outline against cool indigo stone.
LOWER RIGHT — Sun Keeper. A dignified bronze-skinned, black-bearded older male acolyte in deep ultramarine and gold cowl with determined downcast eyes. He cradles a single broad bronze brazier in the shape of a sun below his face. A tall flame lights his features from below. Through the open arch behind him a sapphire sky. Tight bust portrait.
```

#### 四张法术

```text
All four are different narrative action spells. The SAME Ember Dancer of image 1 appears in a radically different pose in EACH painting. No literal bird. Each scene needs only a few broad shapes, with a dramatic gesture and a single dominant magical manifestation. Evoke real, kinetic confrontations. Clear expressive faces, hands, natural anatomy. Four compositions in reading order:
UPPER LEFT — Solar Coronation. A quiet, luminous side view. The blue-robed Ember Dancer on the right raises a hand to crown a kneeling young adult allied knight in silver on the left with a hovering, blazing circlet of golden rays. Their faces and the fiery crown form a close triangle. Indigo sanctuary.
UPPER RIGHT — Solar Assault. Rushing towards the RIGHT through a blue storm, the blue-clad Ember Dancer in profile, gold feathers streaming behind, sweeps an arm forward. Her long twisting bright flame courses along a charging allied knight’s raised sword as he lunges diagonally out of the foreground. Emphasize motion and the sword's bright diagonal. Strong blue shadows.
LOWER LEFT — Solar Brand. Intense close-quarters duel. The fierce Ember Dancer in blue at the LEFT slams her glowing open palm against the chest of an opposing black iron knight on the RIGHT, leaving one searing red-orange solar mark on the dark breastplate. He reels back from the impact. Clear silhouettes and dramatic ember light on their two faces against a dark sapphire background.
LOWER RIGHT — Shatter the Sun. Wide mystical view from BEHIND the Ember Dancer. Her swept golden feather crest and billowing blue sash unmistakable in the lower middle. She raises both arms in a dancer's gesture to break a huge eclipsed black sun into a FEW monumental angular pieces along blazing golden cracks, in a deep blue sky above two distant spires. Bold black disk, bright corona, sublime scale.
```

## 霜泉灵女的霜精灵造型

[英雄场景](../assets/heroes/PF1_HERO_FROST.webp)和[头像图集](../assets/cards/academy.png)右下角都用铜红短发、长尖耳、淡紫肤色和眼下的一笔冰蓝来辨认她。场景里的泉水在掌边化成一条冰鱼，头像则转向玩家，露出双眼。沿用 `PF1_HERO_FROST` 和原技能。另见[官网横幅](官网美术.md#霜精灵横幅)。

### 冰泉与游鱼

用内置 imagegen 重绘。两张参考图依次是提交 `64231a8` 的霜泉灵女和星图馆长场景。初稿还用作头像和官网横幅的人物参考。

```text
Use case: stylized-concept. Recast the hero of image 1 for our own game Prismfront. Use its deep blue colors, magical spring and traditional painterly realism. Image 2 with the astronomer is the exact reference for oil brushwork, chiaroscuro and intimate framing. Replace the queen entirely with an unmistakably nonhuman winter elf. ONE full bleed SQUARE painting, no text.

A striking adult female frost elf, the spirit who calls life back into the frozen spring. Her exposed, dramatically elongated and sharply pointed elven ear sweeps diagonally up toward the RIGHT, pale luminous lilac against midnight blue. A single plain thin gold hoop at its base. Pearlescent pale lavender skin with violet shadow, high angular cheekbones, keen luminous glacial turquoise irises, long sweeping dark eyebrows. A single pale turquoise tapering stroke painted vertically below her near eye. A striking silhouette of SHORT, tousled, swept-back burnished copper-red hair, lifted in windswept russet locks above her forehead, short at the nape, nothing covering her ear. No headgear. Deep ultramarine mantle with broad sculptural folds, slim antique gold edging. She dips her chin and leans forward, a knowing, almost playful half-smile, turned three-quarters toward the left. The gaze is alive with magic.

The elf is guiding ONE marvelous translucent ice-blue fish made entirely of luminous spring water. It leaps UP from the pool, curving towards her face. Its flowing tail is one elegant continuous ribbon of pale blue water rising out of dark concentric ripples. Clearly readable graceful fish profile and sweeping fins, simplified like blown glass, silvery light from within. She holds one graceful lavender hand palm up just beneath it, as if buoying it upward. Natural hand anatomy, five fingers. Beautifully lit face high in the center-right, face large in frame, fish to her left at cheek level. Close waist-up full-bleed composition, a clear visual dialogue between her eyes and the little spirit. Dark glacial cavern in broad blue shadow with one shaft of pearl daylight. Intense reflected blue light plays on her cheekbones, ear and fingertips, a note of warm light on the copper. Rich cobalt and deep indigo dominate.

Old master fantasy oil on linen. Strong raking light, sculpted believable anatomy, tactile confident brush strokes and deep luminous paint, edges melting into grouped shadows. Strong simple silhouettes legible at 95 pixels, restraint in everything except the expressions and magic. No silver or long hair, braid, crown, headband, fur, floating jewel, fin ears, scales on skin, sparkles, confetti, extra fish, flying debris, decorative noise, typography, frames, panels, logo, or UI. No CGI, anime, photograph or digital effects.
```

以初稿为输入，修正手势。成图缩至 619 × 619，以质量 94 编码为 WebP。游戏图鉴、战场、官网英雄详情和[专属卡手册](英雄与专属卡.pdf#page=3)都使用这幅场景。

```text
Use case: precise-object-edit. Image 1 is our finished square oil painting. Make exactly ONE local correction to the hand at lower left under the fish. Four fingertips are currently showing including the thumb. Repaint her graceful open lavender palm with FIVE clearly visible and separate digits, one thumb on the right and FOUR naturally splayed slender fingers reaching up toward the left, distinct from each other with small gaps between the fingertips. Anatomically correct, relaxed, elegant. Same wrist and light. Keep absolutely everything else unchanged, especially the face, pointed ear, expression, position of the head and fish, painterly brushwork, values, glacial light, dark shadows, rich colors, plain cloak and exact crop. No new elements, text or borders. One square.
```

### 霜精灵头像

用场景初稿单独绘制近景，缩至 627 × 627，替换 `academy.png` 的右下角，再同步[官网头像图集](../web/site/images/academy.webp)。

```text
Use case: identity-preserve. Reframe our own square fantasy oil painting as one tight, striking icon portrait for the bottom right cell of a card game portrait atlas. Output only ONE square head and shoulders painting, full-bleed, no grid. The exact same adult female frost elf and the same brushwork as in the input. Now she turns slightly toward the viewer, both turquoise eyes visible, calm and shrewd, with that hint of a mischievous half-smile. Three quarter view still turned a little to the left. Keep her face VERY LARGE, centered, with the eyes at 44 percent down, head from just above the top edge to chin at 80 percent. Her dramatic long straight pointed elven ear sweeps up to the right, clearly silhouetted against plain midnight blue. Keep the point of the ear inside the picture. Maintain the windblown SHORT burnished copper-red hair, plain thin gold hoop on her near ear, elegant pale lavender skin, dark arched brows, icy turquoise irises, a single tapering turquoise stroke under her near eye, dark ultramarine upturned velvet collar edged with gold. No fish, hand or water. No jewelry other than that hoop, no crown or headgear.
Exactly match the classical oil on linen, beautiful luminous skin, dramatic raking pearly light across her cheekbones from the left, vivid reflections of ice blue, warm light on the copper hair, tactile brushwork and deep broad pools of chiaroscuro in the reference image. Precious clear large forms for a tiny game icon. No text, frame, multiple scenes, symbols, signatures, sparkles, flecks, noise, CGI, photography or anime.
```

## 五位英雄重绘 · 棘冠亡后与衔春白鹿

用内置 imagegen 为每位英雄绘制一组 2∶1 双联画。第一张输入是提交 `55e1eea` 中该英雄原有的场景图，第二张是[蚀月星使](../assets/heroes/PF1_HERO_ECLIPSE.webp)，仅供笔触与明暗参考。每次在共同提示词后换行，追加对应英雄的描述。

原图宽 1774、高 887 像素。左右各取一格，每边内缩 4 像素。左格缩到 619 × 619，以质量 94 编码为 WebP，供战场、选人、图鉴和施法特写使用。右格按原位置写回[议会图集](../assets/cards/council.png)上排的斗魁、亡后和[新秀图集](../assets/cards/rising.png)的可汗、猎姬、白鹿三格，官网同步使用这两张图集的 WebP 副本。

### 双联画共同提示词

```text
Use case: stylized-concept. Repaint the supplied artwork into a production-ready WIDE 2:1 landscape two-tile game art atlas for Prismfront. First input = old character painting to redesign; second input only a reference for simplified brushwork and lighting. Deliver ONE HORIZONTAL DIPTYCH, exactly two separate equal SQUARE oil paintings side by side, each fills its half to all four edges. A clean invisible cut exactly at 50% width. No lines, gaps, panels overlapping, borders, typography, letters, signatures, frames, card UI, symbols or watermark. Same unique hero in BOTH squares, recognizable likeness and same costume but TWO DIFFERENT camera angles and poses.
LEFT square = dramatic narrative action scene, dynamic close waist or chest up. Face large, in upper central third of its square, key action at mid-height. Bottom 24 percent of this square must be unimportant quiet shapes because game text will cover it. RIGHT square = tight iconic bust portrait of this same character, head and shoulders, eyes near center, face much larger than in left, no hands, quiet dark background.
Classical painted fantasy oils, elegant and lifelike with dramatic chiaroscuro, painterly broad shapes, luminous faces with sculpted light, one expressive accent of magic or light. Deep rich shadows and simple negative space; detail only on face and focus. All readable as a tiny 90 pixel painting. No clutter, extra characters, specks, flying particles, sparks, intricate surface decoration, thin filigree, CGI, anime, comic, photography.
```

### [棘冠亡后](../assets/heroes/PF1_HERO_BRIAR.webp)

```text
THORNCROWN REVENANT. Radically change the human duchess into the undead queen of a dark green ancient forest. A proud haunting female revenant, unmistakable clean ivory skull face with sculpted cheekbones, a closed jaw, pinpoints of luminous jade light deep in her eye sockets. No flesh or skin, no gore. Elegant long pale silver hair falling from a beautiful high jagged crown of black thorn branches with one blood-red jewel in front. Very dark emerald funeral mantle with one ruby brooch. Regal, fearsome, mournful, painted with classical restraint. LEFT: imposing FRONTAL almost symmetric composition, her chin lowered, fixing us with a commanding stare. A barrier of two massive sweeping dark woody thorn branches with a few giant pale hooked thorns curves up on either side and crosses in an X in front of her breastplate like a shield. Frame the face, no thorns covering face. Luminous deep malachite fog behind her shoulders and near-black canopy, NO sunlight or raised hands. RIGHT: a tightly cropped regal skull portrait in three-quarter turn looking left with exactly the same distinctive dark crown, red jewel, luminous eyes, pale silver hair and green. Olive green-black backdrop.
```

### [衔春白鹿](../assets/heroes/PF1_HERO_STAG.webp)

```text
SPRINGBEARER STAG, noble white forest spirit. Retain the same graceful ivory white deer with branching amber-gold antlers, golden eyes, deep moss green cloak with a simple round bronze clasp. LEFT: entirely new dynamic close side view. Bounding joyfully to the LEFT through soft spring green mist, head held HIGH, his long white mane and deep green cape stream behind to the right. He gently carries a single small, luminous gold-green sapling stem between his lips like a dove carrying an olive twig. Exactly two big, freshly unfurling BRIGHT yellow green leaves to the LEFT of his nose at MIDDLE HEIGHT of the image. The warm glow of the leaves lights his muzzle. A magical moment of new life. Keep both the whole sprig and face in the upper two thirds, nothing on ground, no soil. Dark pine green behind the sprig, pale morning light behind antlers, distant woodland like abstract vertical brush strokes. RIGHT: tight three-quarter close portrait of the same gracious white stag now looking toward viewer, glowing amber eyes and strong branching antlers against shadowy emerald green. A little fresh leaf at base of one antler. No sprig in his mouth on right. No human form.
```

### [翠刃斗魁](../assets/heroes/PF1_HERO_DUEL.webp)

```text
The BLACK PANTHER sword master of the forest. Keep his recognizable mature black leopard head, fierce clear yellow-green eyes, simple gold laurel wreath, moss-green cloak and broad antique gold pauldron. LEFT: a disciplined dueling lesson, proud upright torso turned three quarters to the LEFT, head turned back toward us, steady, alert. He holds a single elegant long glowing JADE GREEN SWORD in a deliberate defensive parry. Its simple gold guard and dark hilt in his armored gloved hand are on viewer's right at chest height and the blade runs in a shallow diagonal across his chest pointing left. Keep the sword entirely below the eyes, one bright long jade blade and clear natural grip. Misty sunlit bamboo grove in muted yellow-green vertical shapes. NO punching, running or lunging right. RIGHT: a close noble black panther portrait in clean left profile, luminous side light picks out his straight muzzle, intent yellow-green eye, the gold laurel at his brow and green cloak. Quiet dark olive background. No sword on right.
```

### [铜角可汗](../assets/heroes/PF1_HERO_BULL.webp)

```text
BRONZEHORN KHAN. Replace the entire bull with a powerful living elder FIRE DWARF fortification lord of the volcanic steppe. Both squares show a clearly humanoid rugged dwarf with broad ruddy face, huge expressive brows, striking light amber eyes, a big angular nose, an imposing fiery orange-red forked beard in two thick braids bound with plain brass rings, and open-faced black iron helmet bearing two gigantic, polished, upward sweeping COPPER BULL HORNS. Wide strong readable silhouette. Red cloak and simple dark armor. Bright directional light fully illuminates his face brighter than metal. LEFT: low camera, dwarf twists with a defiant battle cry toward viewer's left, bracing his weight behind a pitted dark hammered copper tower shield planted into stone battlements, a plain angular raised boss on the shield. Shield low in the bottom third, no glare; the magnificent brightly lit FACE AND HORNS dominate, completely above shield. Broad silhouette of a fortress rampart against hot glowing red ochre sky. No weapons. RIGHT: tight face portrait, proud, calm heroic dwarf looking slightly up and to the right. Enormous copper horns extending from helmet, carmine mantle, glowing cheekbones and two forked red braids. Deep oxblood background. NO animal heads, NO bull muzzle.
```

### [绯影猎姬](../assets/heroes/PF1_HERO_LIONESS.webp)

```text
Vermilion Shadow, a cunning adult dark brown-skinned human woman assassin with intact identity from the first image, distinctive sleek glossy scarlet cat-eared eye mask with tiny gold rim, keen amber eyes visible, round gold earring, black braids gathered high, crimson scarf and charcoal armor. LEFT: a breathtaking stealth ambush in moonlight, close-up from behind, face turned sharply back over her left shoulder toward viewer's left. Her high black braided ponytail streams to the right. A single curved silver dagger catching moonlight is raised in reverse grip just beside her shoulder on left, clear of her eyes. Her scarlet silk scarf whips across the lower third. Large pale glowing FULL MOON offset behind her dark braids and red mask, soft nocturnal indigo violet sky with distant dark silhouettes of turret roofs low down. Strong cool rim light separating mask from background, warm cheek. Red is the largest cloth color. No running, no crouching, no outstretched hand. RIGHT: a bold near-frontal tight close-up of the exact same woman in brightly lit red feline masquerade half-mask, intent gaze at the viewer, black braids, crimson scarf, warm side light against a dark muted wine purple background. No dagger or moon on right.
```

### 镜海使者的两幅分身立绘

使用内置 imagegen，以 [镜海使者原画](../assets/heroes/PF1_HERO_MIRROR.webp) 作为两幅图的角色与画风参考。

#### [晓镜](../assets/heroes/PF1_HERO_MIRROR_DAWN.webp)

Make one square, full bleed fantasy trading card illustration in the exact elegant painterly realism of the supplied Mirrorsea Envoy reference. This is a new portrait of his magical double, a single solid corporeal adult man. Keep him unmistakably the exact same individual: same strong elegant cheekbones, clean-shaven jaw, thick dark brows, pale silver eyes, blue-grey skin with delicate gold-fleck scales, purple fin ears, thick flowing black curls, slender pale metal circlet set with diamond-shaped points, midnight blue cloak fastened at the shoulder with a circular spiral brooch. Retain the submerged water setting, polished prismatic mirror crystal and sweeping underwater light. Prioritize his face, eyes, circlet and ear fins, visible and recognizable at tiny icon size. Head and upper torso filling frame, center face around 50% horizontal and 40% vertical. Rich layered brushwork, convincing anatomy, chiaroscuro, clear silhouette, sophisticated restrained high fantasy oil painting as in reference. No typography, border, logos, extra persons, reflected faces or duplicate figures. Variant 1, Dawn reflection. In a fresh 3/4 view turned toward the LEFT, he twists over his shoulder, his curls streaming right. Alert calm determined gaze down and left. A single triangular mirror shard floats upright at lower left over his partially visible open palm, casting a fine rainbow caustic along his jaw. Luminous turquoise sea and brilliant warm golden sun shafts from the upper left. A thin halo of bubbles and specks of light dissolves around the trailing cloak edge.

#### [暮镜](../assets/heroes/PF1_HERO_MIRROR_DUSK.webp)

Make one square, full bleed fantasy trading card illustration in the exact elegant painterly realism of the supplied Mirrorsea Envoy reference. This is a new portrait of his magical double, a single solid corporeal adult man. Keep him unmistakably the exact same individual: same strong elegant cheekbones, clean-shaven jaw, thick dark brows, pale silver eyes, blue-grey skin with delicate gold-fleck scales, purple fin ears, thick flowing black curls, slender pale metal circlet set with diamond-shaped points, midnight blue cloak fastened at the shoulder with a circular spiral brooch. Retain the submerged water setting, polished prismatic mirror crystal and sweeping underwater light. Prioritize his face, eyes, circlet and ear fins, visible and recognizable at tiny icon size. Head and upper torso filling frame, center face around 50% horizontal and 40% vertical. Rich layered brushwork, convincing anatomy, chiaroscuro, clear silhouette, sophisticated restrained high fantasy oil painting as in reference. No typography, border, logos, extra persons, reflected faces or duplicate figures. Variant 2, Abyss reflection. A distinct, nearly FRONT-facing composition, raising his chin slightly with a level intense gaze straight toward the viewer, hair billowing upward like dark ink in water. Both fin ears and the crown silhouette clearly visible. An arc of three floating faceted angular mirror shards in the lower foreground frames his shoulders, away from the face. A shallow ripple distorts the very bottom of his cloak only. Deep indigo and violet sea, brilliant cold silvery moonbeam from directly overhead, glints of cyan along the crown. No hands in this composition.

## 英雄参与的专属法术

从每位英雄的 7 种专属卡中各挑出两张法术重绘，覆盖 22 位英雄，共 44 张。插画沿用所属英雄立绘中的相貌、服饰和配色，用动作表现法术效果。例如，苔谷药师和采药兔一起调制琥珀膏，镜界行者借回流术穿过镜面，留下残影。

用内置 imagegen 为每位英雄生成一组左右相接的方形插画。下方按左、右顺序列出卡号和牌名，省略 `PF1_` 前缀。每组以标题中的英雄立绘为第一张参考图，其他参考图依次列在标题下。共同提示词后换行追加各组描述。

双联画原图为 1774 × 887 像素，按中线分开后，每幅四边各裁去 8 像素。单独重绘的方图保留完整画幅。按 [CardLibrary.Atlas](../ui/CardLibrary.cs) 的原有位置缩放并写入 [PNG 图集](../assets/cards)，沿用游戏内缩 4 像素的取样范围，同步更新[图鉴 PDF](英雄与专属卡.pdf)。

### 双联画共同提示词

```text
Use case: identity-preserve. Repaint the provided Prismfront hero artwork as a WIDE 2:1 horizontal spell-art atlas. Deliver ONE edge-to-edge diptych of TWO independent equal SQUARE oil paintings touching at exactly half width. No gutter, margins, borders, separators, typography, labels, watermarks, frames or game UI. The input is the exact identity, clothing, anatomy, palette and brushwork reference for the hero in BOTH paintings. Keep that hero instantly recognizable while inventing TWO entirely new staged actions and camera angles. Never copy the pose from the reference.
These are spell illustrations. A bold tangible action or prop, the hero visibly causing it, and a strong, simple silhouette readable at 95 pixels in EACH square. One unmistakable focal gesture at mid-height. Keep key faces and action inside the central 78 percent, away from the upper left corner of EACH square. Classical fantasy oil on linen, rich chiaroscuro, lifelike forms, directional light, restrained luminous color, visible confident brushwork in shadows, selective sharp highlights. Quiet broad backgrounds, no visual clutter, sparks, glitter, graphic effects, lettering, CGI or anime.
```

### [燎火汗王](../assets/heroes/PF1_HERO_RED.webp) · [R07 烈火架势](../assets/cards/vanguard.png) / [R27 疾风号角](../assets/cards/cavalry.png)

```text
Same mature golden lion khan with deep vermilion mane, little spiked gold diadem and red cloak with a round gold clasp. No drum or mallet in either picture.
LEFT square, Fire Stance. Frontal, head slightly bowed toward us, calm and ferocious. He braces himself behind two massive furry leonine forearms crossing in a guard before his chest, one sculptural upper arc of white-hot golden flame racing along the crossed arms and curling up around the shoulders like a lion's fiery mane. Bright reflection in the eyes. Dramatic near-black oxblood sky.
RIGHT square, Gale Horn. Low angle, he turns into strong LEFT profile on the right of the square and blows into the narrow end of ONE enormous curved ivory and gilded brass war horn held at his lips, the wide open bell sweeping upward to the left. A single cobalt silk tassel tied close to the bell and his crimson mane stream away in the wind. A shaft of golden morning light across the horn, distant massed lances in red steppe mist below. Make the beautiful horn a dominant, legible crescent.
```

### [破军犀王](../assets/heroes/PF1_HERO_BREACH.webp) · [R15 灼心烈光](../assets/cards/stampede.png) / [R33 裂地震波](../assets/cards/breach.png)

```text
The hero is the identical hulking rhinoceros warlord with two ivory nasal horns, weathered grey skin, big gold ear hoop, broad chased gold collar, sun clasp and crimson cape. Emphasize his power and weight.
LEFT square, Scorching Heartlight. Over the shoulder of a dark, anonymous armored foe at lower right, we see the rhino king in imposing three-quarter view on the left, head lifted, his round sunburst chest clasp flaring as bright as the sun. A shaft of blazing gold from it strikes an incandescent round mark in the dark forged steel of the foe's breastplate. Blinding warm light on the big ivory horn, black-red smoke behind him. No wounds.
RIGHT square, Earthshock. Worm's-eye view at ground level. The rhino king has dropped to one knee and just hammered the split basalt road with ONE enormous bare stone-grey fist, foreshortened center foreground. A single jagged river of orange lava cleaves the dark pavement open towards us. Head lowered above fist glaring forward, horn in silhouette, cloak billowing up like a scarlet sail. A pale blue fork of distant lightning in a cool storm sky, low jagged volcanic horizon. No sunbeam.
```

### [赤痕虎侯](../assets/heroes/PF1_HERO_TIGER.webp) · [R39 裂爪](../assets/cards/pact.png) / [R41 庆功酒](../assets/cards/pact.png)

```text
Keep this exact battle-scarred orange and black tiger prince, distinct diagonal scar across his right eye, white brows, short round ears, gold gorget and crimson silk. No lion. Strong brushwork, limited red, black, muted copper and creamy gold.
LEFT square, Rending Claw. Oblique side view. The tiger sweeps his powerful striped paw down and left across a blackened steel shield right in the foreground, carving THREE long parallel, incandescent claw marks diagonally across it. His intent snarling face in the middle distance, amber eye under the scar catches the amber light. A dark ruby banner arcs behind. No blood, bodies or gore. The three raking streaks are the strongest visual.
RIGHT square, Victorious Toast. A quiet human moment after the battle. His expression soft, proud. In three-quarter view turned left, tiger raises a broad beaten golden bowl of glowing amber wine to toast his men by firelight; his great striped paw supports the cup from below. A single gentle wave of luminous wine at the rim. His face lit from below by the resplendent cup; hazy tent opening and a few distant standards in the dusk behind, rich wine red cloth and inky plum shadows. No claws or slashes.
```

### [不灭先锋](../assets/heroes/PF1_HERO_RIDER.webp) · [R47 以身破城](../assets/cards/pact.png) / [R48 飞渡](../assets/cards/pact.png)

```text
The immortal vanguard is a majestic dark charcoal ram-headed warrior with two huge curled horns, golden eyes, bound beard, brass armor and red cloak, just like the supplied hero.
LEFT square, Dust Gale. An intimate chest-up profile on the left looking right, crouching into the gale, windswept cape, he sweeps one powerful open hand across the foreground toward the RIGHT. From the sweep two broad luminous ochre crests of flying sand like an ocean wave race right past black rock spires. Strongly lit edge of the spiral ram horn and golden eye, deep red storm sky. Red cape, dense ochre dune. No horse.
RIGHT square, Flying Crossing. Further back: dramatic side silhouette of the same armored ram warrior riding a flaming chestnut warhorse, LEAPING TO THE LEFT across an open chasm between two dark rocky cliffs. Catch the gap in midair. Forelegs folded and lifted, horse's head lowered, hind legs extended, rider leaning low over its neck, his curled horns very distinct against the sky. Horse and rider fill most of the square. Long red cloak streams back to the right like the fiery tail of a phoenix. Bright peach sunset, distant purple mesas. No wings or literal bird.
```

### [铜角可汗](../assets/heroes/PF1_HERO_BULL.webp) · [R54 角力](../assets/cards/pact.png) / [R56 铜角大纛](../assets/cards/omens.png)

```text
The bronze-horned khan is this same stocky HUMAN-faced fire dwarf with a huge orange double braided beard bound in gold, iron helm with TWO upward sweeping polished copper horns, heavy black armor, crimson cape.
LEFT square, Trial of Strength. A superb close, tense side view: the dwarf on left braces with all his might behind a hammered round copper shield jammed against a charging dark brown bison's lowered horned head on the right. Rivals push one another. Edge of the tilted shield catches a bright molten line between the two faces. His clenched teeth and red beard lit by low sunset. Hazy oxblood dust, earthy and muscular, simple bold shapes. No blood.
RIGHT square, Standard of the Bronze Horn. On a stone rampart the dwarf turns, rallying the army behind him. Dramatic lower camera. He is smaller, in the lower right of this square, his red beard and horned helmet luminous as he raises a tall flagpole with a sense of triumph. An immense, wind-filled wine-red silk war flag sweeps across most of this square overhead, with a large iconic emblem of two crossed golden trumpets in its center. A few spearheads low down against storm blue dawn, cold sky and a strong golden side light. No shield or animal.
```

### [绯影猎姬](../assets/heroes/PF1_HERO_LIONESS.webp) · [R67 跃日](../assets/cards/pact.png) / [R69 绯契](../assets/cards/pact.png)

```text
Keep the exact same adult dark brown-skinned human huntress with a sleek red feline half-mask edged gold over amber eyes, round gold earrings, long thick black braids gathered high, charcoal armor and an iconic scarlet scarf. Real human anatomy.
LEFT square, Leap Across the Sun. A wider agile action in profile. She is in mid-leap toward the LEFT from one rooftop to another, huge low disc of glowing amber sun silhouetting her athletic form. Side view. One knee tucked, braids and crimson scarf fly out behind to the right. Her trailing hand pulls a taut golden grappling line from off the right edge as she leaps. Dramatic golden rim on her mask, few warm rooftops against the vermilion sunrise. She fills most of the square.
RIGHT square, Crimson Pact. An extreme close dramatic duel in the cool blue hour. Her unmistakable masked face LARGE on the left stares down the single dark anonymous steel-helmed rival on the right. Blades locked between them in the foreground, curved silver dagger parrying his straight sword, one clear starlike glint where they meet. One strand of magical crimson silk winds around both crossed blades tying them together. Strongly red-lit mask against muted deep violet night; cold silver rim on the opposing helmet. No wounds or gore.
```

### [翠冠驭灵者](../assets/heroes/PF1_HERO_GREEN.webp) · [G18 连枝祷词](../assets/cards/oath.png) / [G27 连枝战舞](../assets/cards/sunrise.png)

同时参考[BUD 灵芽](../assets/cards/solstice.png)。

```text
Image 1 is the hero in both tiles: the same strong older elven ranger with grey-streaked dark curls and beard, pointed ears, little antlers, oak leaf crown, gold torc, dark green cloak. Image 2 is the small spirit bud for the LEFT square only. Deep forest green, warm muted gold, moss, dramatic shafts of honey sunlight.
LEFT square, Prayer of Entwined Boughs. Intimate close side view. The elf leans down from the right, his forehead almost touching a newly summoned single glowing bud spirit rising on two slender intertwining saplings from the moss in the center-left. The bud has the tiny joyful green face, leaf cradle, pale pink petal hood of image 2 and looks up at him. Gentle golden pool of light where they meet, cathedral-dark grove. A reverent gaze, a new life. No fox.
RIGHT square, Branch War Dance. In a bright misty grove the same elf turns rapidly in a sweeping dance, one arm casting outward, green cloak flaring behind, forceful eyes. A spectral fox of solid golden sunlight bounds across the foreground in unison with him, swept forward by an arc of woven oak leaves and ONE bold red ribbon winding about the pair like a protective sash. Golden fox and hero faces equally clear, joyful momentum. No flower or bud.
```

### [翠刃斗魁](../assets/heroes/PF1_HERO_DUEL.webp) · [G11 林间决斗](../assets/cards/bloom.png) / [G29 月泉洗剑](../assets/cards/briars.png)

同时参考[G19 逐猎剑豹](../assets/cards/oath.png)。

```text
Image 1 shows the hero in both squares: black panther sword master, gold laurel, golden pauldrons, yellow-green eyes, green cape, jade blade. Image 2 is his SPOTTED golden leopard pupil, only in the LEFT painting. Keep the black and spotted felines distinct.
LEFT square, Duel in the Grove. In the foreground a SPOTTED leopard swordsman on the left clashes with a plain, anonymous steel-helmed knight on the right. Their bright steel blades cross with one glint to form a bold X. In the space ABOVE THE X between them the BLACK panther master, golden wreath very clear, stands as the judge, watching intently. Only three figures; two in profile, judge faces us. Strong triangular grouping of their heads, bold simple silhouettes, sunlit misty bamboo behind. The black panther is NOT fighting and has no sword in hand here.
RIGHT square, Moonwell Sword Bath. The same black panther alone kneels by a dark forest spring in elegant near-profile, gaze downward, his gold-armored forearm holding his long pale translucent jade blade diagonally down across the composition, washing its edge in turquoise water. Where blade touches the water, a brilliant SILVER CRESCENT MOON reflection ripples in shining concentric rings. Strong rim light and reflected turquoise light on the black cat, dark malachite ferns. Quiet and sacred. One sword only.
```

### [棘冠亡后](../assets/heroes/PF1_HERO_BRIAR.webp) · [G22 引战藤蔓](../assets/cards/thicket.png) / [G31 荆棘花冠](../assets/cards/briars.png)

同时参考[G06 荆棘卫士](../assets/cards/wilds.png)。

```text
Image 1 is the female revenant queen in both tiles: ivory skull with glowing jade eyes, long silver hair, jagged black thorn crown with a single ruby, dark emerald funeral cloak and ruby brooch. Elegant, mournful, regal, no gore. Image 2 is her olive-skinned male thorn guard, who appears on the RIGHT only.
LEFT square, Provoking Vines. Powerful angled low view. The queen turns sharply in three-quarter view to the right, hair fanning left. With a commanding sweep of one black gauntlet she summons a massive hooked thorn vine which loops toward the viewer like a shield around one brilliant amber drop of sap. Giant hooked ivory thorns radiating OUTWARD into the light. Foreground vine, amber heart, queen behind it, jade light and deep green shadows. Keep her face clear, avoid the X of the original.
RIGHT square, Crown of Briar Roses. Close ceremonial scene in rich dark olive and warm sunlight. The same skeletal queen on the left leans over and bestows a LOW circular wreath of living thorny golden twigs, brilliant red roses and one red ribbon on her bowed olive-skinned warrior on the right from image 2. Her slim dark-gloved fingers supporting one side of it. The red flowers on the wreath, lit from high right, are at mid-height and most prominent. Her own black crown still on her head. No shield or amber.
```

### [月林唤狼者](../assets/heroes/PF1_HERO_MOON.webp) · [G17 群狼呼唤](../assets/cards/rally.png) / [G33 月林守望](../assets/cards/verdure.png)

同时参考[WOLF 月林幼狼](../assets/cards/moonwood.png)。

```text
Image 1 is the wolfcaller hero for both: the weathered elder elf with long silver hair and close white beard, pointed ears, delicate crescent headband, ivory fur cape over dark emerald. No adult wolf. Image 2 shows the exact kind of wolf pup required in the LEFT square.
LEFT square, Call of the Pack. Dynamic frontal scene. TWO young silver-grey wolf pups from the second image bound side by side straight toward us out of a deep moss-green moonlit wood, ears up, amber eyes and oversized young paws clear in the foreground; first pup slightly ahead. In the central space above and behind them the silver-haired elf stands, mouth calling, wind in his cloak, left arm flung out in command. Beautiful triangle of three faces, slanting shafts of pale gold light against dark pines. Exactly two pups.
RIGHT square, Moonwood Vigil. A silent night watch. The same elder elf alone in large three-quarter back view at lower right beneath an immense pearl white full moon, head turned enough that his crescent circlet, aquiline profile and white beard catch the light. One luminous arch of rippling green-blue aurora sweeps out from his upraised arm and curves protectively over the dark forest of pines and tiny encampment below. Reflect a vivid emerald light on his fur. Make the moon and this sheltering arc very strong and simple. No wolves.
```

### [长春花母](../assets/heroes/PF1_HERO_SPRING.webp) · [G12 回春祷言](../assets/cards/frost.png) / [G25 春潮漫野](../assets/cards/solstice.png)

同时参考[G23 饮露灵鹿](../assets/cards/thicket.png)。

```text
Image 1 is the very same adult elven flower mother in both paintings, flowing wavy champagne silver hair, long pointed ears, creamy magnolia lilies with blush pink centers framing her face, emerald gown trimmed with gold. Image 2 is her fawn on the LEFT only. Evoke the gentleness of a classical pastoral painting.
LEFT square, Restoring Prayer. An intimate healing. She bows in profile, eyes closed in prayer, fingertips resting on the forehead of the one dappled brown fawn from image 2. Its nose lifted to her. A warm white magnolia blooms under her fingers between them, lighting their faces. Deep shadowed green grove, a raking soft light. Strong contrast with the tiny flower, make both faces large and tender.
RIGHT square, Springtide. Change the angle and scale: a wider low angle view, a joyous sunlit landscape swirling around a dancer. She strides upright toward us in the middle distance, both arms outstretched, hair and skirts caught in a spring wind. From her motion a single swelling, curling WAVE OF WHITE WILDFLOWERS and luminous green grass sweeps forward through the field around her. Bold crest of large cream and gold blooms in the foreground, soft distant arching trees, pearly warm backlight through mist. No animals.
```

### [苔谷药师](../assets/heroes/PF1_HERO_HERBALIST.webp) · [G40 琥珀膏](../assets/cards/orchard.png) / [G41 枯木开花](../assets/cards/orchard.png)

同时参考[G36 采药兔](../assets/cards/woodland.png)。

```text
Image 1 is the herbalist for BOTH: a mature woman with freckles, copper braid and a bold streak of white hair, dark moss-green hood, modest linen tunic, bronze leaf brooch. Image 2 is the gatherer rabbit for LEFT only. Keep the texture of a hand painted still life.
LEFT square, Amber Balm. Close interior, a small woodland apothecary. In the foreground, a single prominent round glass jar of brilliantly luminous translucent amber salve. Seen at table height. Her concentrated face behind it, lit warmly from below, as she stirs the thick golden ointment with a simple wooden paddle. A little white rabbit from image 2 peeks over the counter, offering her a sprig of fragrant lavender. Amber glass and a long hanging honeyed drop in focus. Quiet rich green and brown shadows. No tiger or bandages.
RIGHT square, New Life in Dead Wood. Outside, beautiful green shafts of light in forest mist. From the edge at right, the hooded herbalist leans intently toward an ancient, black, cracked dead tree; her gentle hand resting on the rugged bark causes one enormous radiant GOLDEN YELLOW LILY and two fresh green leaves to unfold out of the fissure between them. Her face in profile, a glint of amazement in her eyes, one stray silver lock. Flower faces us, most luminous at the center. No bottle or rabbit.
```

### [玄甲长老](../assets/heroes/PF1_HERO_SHELL.webp) · [G55 龟息](../assets/cards/orchard.png) / [G56 藤甲阵](../assets/cards/omens.png)

同时参考[G50 青鳞穿山甲](../assets/cards/woodland.png)。

```text
Image 1 is the ancient giant tortoise of both squares: weathered ochre stone scales, wise amber eyes, overgrown mossy shell with a jade-green luminous seam. Image 2 is a little pangolin companion for the LEFT only. No human features, no hands, no clothing.
LEFT square, Tortoise Breath. A tender close-up, side view. The ancient tortoise lowers his craggy massive face toward the tiny sleeping bronze pangolin curled in a ball on the moss before him. His eyes serenely closed. A soft ribbon of luminous pale green healing breath streams from his nostrils down AROUND the sleeping animal in a single protective curl. Dark-emerald glade, warm reflected light on the plated scales, a single fern. Make the luminous exhalation clear.
RIGHT square, Vine Phalanx. Low frontal view, farther back, the tortoise advances toward us, wise amber eyes open with determination, both stone legs planted. Powerful woven ivy vines spring up over the central plates of his great shell to form a second wall of living armor, a thick interlocking weave of large vines, each with prominent emerald leaves and a flash of golden light at a joint. A wall of smaller allied round wooden shields recedes behind either side into a misty, golden dawn. Monumental, solid and resolute. No breath or pangolin.
```

### [衔春白鹿](../assets/heroes/PF1_HERO_STAG.webp) · [G61 双生橡果](../assets/cards/orchard.png) / [G62 玉枝](../assets/cards/orchard.png)

同时参考[BUD 灵芽](../assets/cards/solstice.png)。

```text
Image 1 is the springbearer stag, in BOTH paintings: ivory white deer with flowing mane, amber eyes, branching golden antlers, deep green cloak, round bronze clasp. Image 2 shows the green spirit buds, not human babies. The hero has hooves and no hands. Preserve bold simple shapes.
LEFT square, Twin Acorns. Looking down at a mossy bank. The great white stag bends his head from the upper right to touch his glowing nose to TWO large ripe acorns lying side by side in the central foreground. Each acorn splits and a tiny leaf-green spirit like image 2, wearing a little pink petal cap, peers out of the cracked shell. Clearly two round brown acorns with textured caps and two little joyful faces. Gold light on the moss, deep shadowed woods beyond. A single moment of wonder. No other animal.
RIGHT square, Jade Bough. A different upright proud view from below. With his head turned in profile to the right, the white stag lifts his amber antlers. One branch of the antlers sprouts an arch of glowing translucent pale jade leaves and white blossoms. From its tip one radiant drop of golden dew falls to the open emerald leaves of a single smiling flower bud from image 2 reaching up like a young tree at center right, becoming stronger. Light pours through the luminous jade bough onto them. Misty blue-green forest and bright morning rim light. No acorns or nuts.
```

### [镜界行者](../assets/heroes/PF1_HERO_BLUE.webp) · [B08 逆向牵引](../assets/cards/frost.png) / [B16 回流术](../assets/cards/solstice.png)

同时参考[ECHO 残影](../assets/cards/echoes.png)。

```text
Image 1 is the actual mirrorwalker in BOTH paintings, mature tan clean-shaven man with silver-white ponytail tied with a wide royal blue ribbon, cobalt cloak, round gold brooch, inverted triangular silver mirror eyepatch over HIS RIGHT eye (viewer left when facing us). Image 2 is his translucent echo for RIGHT square only. Night blue academy, deep blue silk, icy silver and cool light.
LEFT square, Reverse Pull. Vigorous foreshortening. On the left the hero leans and pulls hard toward the left, head turned to the right in three-quarter view, visible silver eyepatch. He grips a single taut ribbon of pale blue light with a gold armored fist and hauls a dark armored enemy off balance in from the right. Vivid bright diagonal cutting across the dark blue foreground. Emphasize physical effort, his long white hair whipped by the force. No ghost, no portal.
RIGHT square, Return Current. A spinning rush of water forms an upright silver-edged mirror portal. The real blue-cloaked hero is slipping backward and away through it to the left, seen from behind in three quarter profile, face still visible, while a luminous translucent blue echo of the same man from image 2 emerges from him and surges FORWARD to the right, one arm extended. The two faces point in opposite directions, a sweeping S of cobalt and pearly sea foam linking the two bodies. Bold moonlit highlights against indigo. Exactly two figures. No gold fist.
```

### [星图馆长](../assets/heroes/PF1_HERO_STAR.webp) · [B10 星海潮汐](../assets/cards/frost.png) / [B18 星图指引](../assets/cards/archive.png)

同时参考[B28 星晷鸮](../assets/cards/orrery.png)。

```text
Image 1: keep the adult woman astronomer, dark curls, round golden wire-rimmed spectacles, navy velvet beret with gilt eight-point star, pleated ivory ruff, midnight blue robes and gold chain in both. Image 2: her barn owl companion, on the RIGHT only. Sensuous pearl, ultramarine, midnight blue and antique brass. No legible writing or symbols on the paper.
LEFT square, Astral Tides. Dynamic and magical. She leans over an enormous open folio in a dark observatory, turning her face up in astonishment as a cresting wave of glowing blue water sweeps up from the pages, carrying exactly TWO luminous faceted blue-white diamond-shaped mana crystals. Make the two distinct gems large and central. Her glasses catch the electric blue of the tide, wind lifts her curls, ruff edged by cold light. No bird or instruments.
RIGHT square, Guide of the Star Chart. A quieter warm golden light. In close profile on the right, she looks through an elaborate but readable upright round brass astrolabe with a single eight-point gold star shining at the center, which she aligns with a steady finger. The owl from image 2 with a white heart-shaped face perches at left on the rim. A shaft of candle-gold light illuminates bird, ring, eyes. Rich near-black indigo ground. No book, waves or diamonds.
```

### [虚空裁官](../assets/heroes/PF1_HERO_VOID.webp) · [B03 静默洞见](../assets/cards/tide.png) / [B21 封咒环](../assets/cards/archive.png)

同时参考[B30 缄言黑猫](../assets/cards/undertow.png)。

```text
Image 1: both tiles show this exact enigmatic void judge. Maintain the pointed featureless silver full face mask with narrow black slits, black dot on forehead, gold-edged navy hood, pearl chains, dark violet gloves. No visible human skin. Image 2 is the black cat companion for LEFT only. Rich chiaroscuro, ink blue and plum shadows.
LEFT square, Hushed Insight. An iconic close sinister scene, judge looks us straight in the eye, holding one gloved index finger upright over the mouth of the metal mask, shushing us. His black cat from image 2 perched by his shoulder slightly lower and to the right, luminous amber eyes, bright red seal on blue cowl. A pale shaft of violet light splits the mask, dark background. Exactly one hand, a single finger at his lips. No magic rings.
RIGHT square, Ring of Silence. Wider view from the side. Judge in the upper right, sweeping midnight cloak, casting downward with an outstretched arm. Scene seen slightly from above. A single vast brilliant silver ring of light falls horizontally around the heads of THREE small, distinctly separate enemy robed silhouettes standing side by side beneath it on a foggy causeway. Stormy lilac light. Dramatic simple ellipse of light seen in perspective is dominant, lit edge on mask and shoulders. No cat or shushing.
```

### [镜海使者](../assets/heroes/PF1_HERO_MIRROR.webp) · [B15 镜海双相](../assets/cards/rally.png) / [B33 碎镜潮](../assets/cards/undertow.png)

同时参考[晓镜](../assets/heroes/PF1_HERO_MIRROR_DAWN.webp)、[暮镜](../assets/heroes/PF1_HERO_MIRROR_DUSK.webp)。

```text
Image 1 is the Mirrorsea Envoy; images 2 and 3 are his identical Dawn and Dusk doubles. Keep the exact mature face, blue-grey scaled skin, long purple fin ears, floating black curls, silver diamond circlet, indigo cloak and spiral brooch on all likenesses. Two distinct moments.
LEFT square, Twin Aspects. An intimate two-profile composition underwater in which the real man and his Dawn duplicate face EACH OTHER across the bright, slanting, cracked edge of a thin mirror. Both are equally large. The real envoy on left with eyes open remains solid. The double on right with eyes closed and chin raised dissolves from the BACK of his head and shoulder into four broad pieces of silver mirror releasing a wave of light. Clear faces close together, one turquoise-lit, one sunlit, tragic and beautiful. No injuries or gore. No hands, no third face.
RIGHT square, Shattertide. Fierce wide-angle marine storm, different from left. A single towering cobalt ocean wave curls over, ramming and breaking a large upright round silver mirror in the foreground, a few huge bright prismatic shards propelled forward with the white foam. Behind the crest in the middle distance the very solid envoy surges toward the viewer, facing front, an outflung arm commanding the wave. Make him clearly recognizable, head about a quarter of the square. Echo his form in two little flanking mirror shards. Brief flash of crimson sunset in the deep blue storm, bright pearl foam. Keep his eyes below the top quarter. No other bodies.
```

### [霜泉灵女](../assets/heroes/PF1_HERO_FROST.webp) · [B09 霜镜风暴](../assets/cards/frost.png) / [B24 霜环术](../assets/cards/winter.png)

```text
Keep the frost spring elf in both panels: adult woman with short windblown copper red hair, icy turquoise eyes, lavender skin, turquoise teardrop stripe on cheek, extremely long pointed ears, small plain gold hoop, cobalt high collar with gold edge. Preserve her sharp, mischievous expression. NO long hair, white hair, crown or hood.
LEFT square, Frost Mirror Storm. Dynamic CLOSE frontal three-quarter view. Head turned slightly left, elemental force on her face, her cloak whips around her. With one decisive sweep she sends a powerful blizzard of snow and broad razor-edged mirrored ice sheets flying out toward the viewer; one large shard reflects her turquoise eye and a flash of copper hair. Strong diagonals, huge shapes, cold silver light across her face. Navy blizzard and icy white wind. No ring or fish.
RIGHT square, Ring of Frost. Wider elevated view over a dark alpine pool. She is in the foreground at right turned LEFT in profile casting down with one hand. One large magical fish of translucent luminous turquoise water like the one in the reference dives into a broad almost complete ellipse of ice, curling its flowing tail to freeze the circular wake into a jagged wall of frost. Within this gleaming elliptical prison are THREE little silhouetted enemy warriors on the dark ice. Keep her face, fish, and the ellipse clearly readable, bright cyan against deep blue, still and ominous. No mirrors or snowstorm.
```

### [蚀月星使](../assets/heroes/PF1_HERO_ECLIPSE.webp) · [B39 星陨雨](../assets/cards/tempest.png) / [B41 血月倒影](../assets/cards/tempest.png)

```text
Both pictures must unmistakably show the same adult moon herald, tumbling silver-lilac curls, large plain gold hoops, red jeweled crescent on the brow, royal blue silk robes with gold star embroidery. Luminous crimson, dark sapphire and cool violets.
LEFT square, Falling Stars. Seen looking upwards past her shoulder, standing out on a high promontory, body turned away, face in sharp side profile high on the right, windswept waves of pearl hair. She sweeps her arm down across the sky, drawing a shower of three huge fiery star-meteors with long converging vermilion tails down at an angle toward a distant dark valley. One particularly brilliant eight-point meteor near her fingertips. Cold indigo storm clouds. No moon except the ornament.
RIGHT square, Blood Moon Reflection. Still and uncanny very close scene, higher viewpoint. A vast unbroken circular reflection of the red full moon floats in a dark glassy lake. In the upper middle of the painting, the same sorceress leans toward us, bends down and touches the luminous scarlet disc with a single fingertip, setting off bright concentric red ripples. Her calm, almost severe face seen front-on, her curls tinged with red light from beneath. Let the reflection dominate the center of the lower half, water all around. One luminous moon only in the water. No meteors, blood, or gore.
```

### [漏刻守望者](../assets/heroes/PF1_HERO_CLOCK.webp) · [B54 散页](../assets/cards/tempest.png) / [B55 双烛](../assets/cards/tempest.png)

```text
Both depictions of the same wise elderly keeper of time, long white beard and upswept white mustache, brass monocle with a round sapphire lens worn over HIS RIGHT eye, blue hood edged with gold. Evoke the mystery of his stone clock tower, distant brass gear in shadow. Do not include the hourglass.
LEFT square, Scattered Leaves. A striking tilted action shot from a low angle: he opens a great battered book bound in blue leather, and a gale of glowing ivory pages rushes out toward the viewer like sweeping blades, bright gilt edges, a clear fan of page silhouettes. Torn leaves from a book, no plants. One hand on the binding, his illuminated face looking up with commanding intent in three-quarter profile, his beard and robe blown back by the force. Dramatic warm golden light and dark cobalt, almost black. No writing or letters.
RIGHT square, Twin Candles. Stillness. A close almost symmetrical midnight vigil. His large face lowered, looking straight at us, intent and silent, blue lens catching the light. In the foreground he holds up a brass double candleholder with exactly TWO ivory tapers of different heights, each with a large eerie sapphire blue flame at mid-height. Their cool light shines up on his white beard, a single curl of mist between the flames. No paper, warm glow, or other flames.
```

### [天穹蓄雷者](../assets/heroes/PF1_HERO_TEMPEST.webp) · [B59 连环闪电](../assets/cards/seers.png) / [B62 群岛雷暴](../assets/cards/tempest.png)

```text
Keep the same imposing dark sapphire raven-headed storm mage with a vivid long windblown white crest, black bird beak, thick smooth gold collar, royal purple cloak and dark avian talons. The raven is an actual bird-headed hero, no human face. Two very different compositions.
LEFT square, Chain Lightning. Intense dramatic close-up in three-quarter view head on left looking down and to the right, mantle blowing across his chest, raven leaning into the cast. One outstretched claw sends a single brilliant jagged arc of violet-white electricity skipping in a clear zigzag from one iron spearhead to the next across THREE enemy spears in the foreground; clear silhouettes, one continuous line of energy. Strong cold reflection on his beak. Near-black indigo void. Do not use magic spheres.
RIGHT square, Thunderstorm over the Isles. Grand and wider seascape. Seen from behind him on a crag, distinctive white crest streamed to the right, gold collar and purple cloak brilliantly rimlit, his beak in profile and arm uplifted conducting a vast cyclonic thunderstorm. Place his strong readable figure on the lower RIGHT, occupying about one third of this square. Beyond his outstretched talons, a curtain of four branching white lightning bolts crashes down from a great bank of blue clouds simultaneously onto scattered dark islands, one tiny watchtower and the foaming sea. Luminous cobalt and cold silver. Landscape takes center stage. No spearheads.
```

### 单独重绘「龟息」

G55 采用下方单幅构图，突出玄甲长老庇护穿山甲的动作。参考图依次为[玄甲长老](../assets/heroes/PF1_HERO_SHELL.webp)、[G50 青鳞穿山甲](../assets/cards/woodland.png)。G56 仍用双联画右图。

```text
Use case: identity-preserve. Make ONE new square full-bleed fantasy spell painting for Prismfront. The first supplied image is the exact hero and oil painting style reference. Preserve this identity, materials and palette, invent a new narrative composition. Classical hand painted oil, deep chiaroscuro and beautiful raking light. Painterly mass and atmospheric silhouettes, designed to be striking at 95 pixels, focus at mid height and clear of top left corner, few details, no digital VFX, borders, text, UI, logos or signature.
Sacred trance, in the still, emerald forest pool. Keep the same huge ancient tortoise with a gentle face, warm stone scales, amber eyes closed peacefully, mossy shell. A very intimate close side view: the aged tortoise inclines his head from right to left, sheltering the tiny slumbering bronze pangolin curled into a ball from image 2 on a bed of moss beneath his chin. One luminous, almost transparent hemisphere of golden-green light with a few subtle tortoiseshell hexagons like the scutes of his own shell surrounds the resting pangolin, a protective breathing space. Its light catches the underside of the elder's jaw. Their reflection in perfectly still water interrupted by two gently widening circular jade ripples suggesting a slow breath. Deep quiet emerald background, soft light shafts. Strongly distinguishable golden curled pangolin and the glowing dome near the center of the image, tortoise's half-lidded face above it. Keep snout dry, mouth closed and nostrils plain and dark. No streams from nose or mouth, no visible breath, flames, no vines or soldiers.
```

### 适配手牌标记

以下九张法术单独调整构图，让英雄的面部与主要动作避开费用、援色和快速施法标记。第一张参考图为本人的英雄立绘，第二张为上方双联画中对应的方图。共同提示词后换行追加各牌描述。

```text
Use case: identity-preserve. One square, full-bleed Prismfront fantasy painting. Image 1 is our hero identity reference. Image 2 is our existing spell illustration to recompose. Preserve image 2's action, setting, palette and cast, its classical oil painting style and gorgeous raking light; re-stage to fit the game. IMPORTANT: the current face in image 2 is hidden by an interface. Move every face distinctly LOWER. Allow much more environment overhead. The top quarter of the painting must be subdued continuous background. The key eyes should be 40 percent of the way down the canvas, inside the central band, leave room above the head and keep any key action clear of the bottom fifth. Strong clear silhouettes at thumbnail size. Do not draw the interface, markings, margins, lettering, signature, panels or border.
```

#### R33 裂地震波 · 破军犀王

```text
Recompose this same huge anthropomorphic rhinoceros warlord, charging down on one knee as he punches the basalt with his mighty fist. Keep his double ivory horn, weathered grey hide, golden hoop, crimson cape and striking foreshortening. Lower his full face towards center so his fierce eye line is 42% down and his immense knuckles impact the ground at 68% down. There, a jagged orange magma fissure bursts open in the dark rock towards the viewer, the hot splash of sparks prominently visible before the lower edge. The second hand braces his knee. One character only. More storm clouds and distant blue lightning above the cape.
```

#### R54 角力 · 铜角可汗

```text
Retain a close-up of this single weathered fire dwarf on the left, bracing his hammered bronze shield at center against the horn of one charging bison on the right. Move the dwarf slightly down and in toward center so we can still identify his copper-horned helmet. Bring stronger warm light onto his scowling human face, the bright orange braided beard and the shield rim. The dwarf's eyes need to land roughly 38% across, 45% down. Dramatic clash with the shield visible near the center, the bull's eye catching a crisp glint on the other side. Windblown red cloak and deep russet storm clouds overhead, volcanic backdrop, very clear silhouette. No third character or weapon.
```

#### G27 连枝战舞 · 翠冠驭灵者

```text
Keep the war dance, scarlet ribbon, oak leaves and bounding golden fox, but now the bearded antlered elven hero is on the RIGHT HALF of the square, lunging low to the left, arm reaching forward down the painting. His eyes are just ABOVE the horizontal midline, golden light on his entire face. A huge graceful protective arc of vivid red silk and oak leaves against dark forest canopy arches high OVER his head, taking the place occupied by his face before. Fox glides across the foreground toward the left, keep its glowing head at mid-left, below his outstretched arm. One single fox, no extra hands. A strong readable diagonal.
```

#### G29 月泉洗剑 · 翠刃斗魁

```text
The gold-laureled black panther master now bends closer to the water to rinse his jade sword in the moonwell. Move his whole head downward so that his bright yellow-green eye and his face with pale rim light are closer to the CENTER of the square. A beautiful bright silver crescent moon in mist beyond the ferns in the UPPER RIGHT. One jade sword in one natural grip at left. The blade is at a shallower diagonal and goes from left to center right. The tip only JUST touches the spring at about two thirds height near the HORIZONTAL CENTER, sending glowing jade rings outward. Lead the viewer from his eye to the glowing bright blade to the ripples. No extra weapons, hide the spare hand.
```

#### G31 荆棘花冠 · 棘冠亡后

```text
The single ivory-skulled queen in dark green with flowing white hair stands left of center, holding a thorny wreath with distinct crimson roses over a bowed male guard on the right. Her spectral green eyes should be clear, large, about 42% down the image and a third across. Her own dark twig crown with its ruby must be fully in the frame below the shadowy overhead canopy. Aim the angled sunbeam through dusty green air toward the scarlet rose on the thorn wreath just under center, and keep both faces distinct. Two characters only. Preserve the realistic proportions, rich cloth and old master brushwork.
```

#### G40 琥珀膏 · 苔谷药师

```text
A warm forest apothecary interior with shelves and leafy branches overhead. Show the herbalist in the same hood and streaked auburn braid, her freckled face clearly INSIDE the image around 65% across, her eyes 40% down, looking lovingly toward the little white rabbit. She folds glowing thick golden ointment from a wooden stirring spatula into the broad low round jar at 55% across and 70% down. Keep the amber swirl clearly visible. The single white rabbit at left brings a fragrant lavender sprig in its mouth. Retain both figures, the interactions and golden-brown lamplight on fingers. Natural anatomy with no extra hands.
```

#### B16 回流术 · 镜界行者

```text
The silver-haired mature man in cobalt with a royal blue ribbon, from image 1, recoils through an upright mirror vortex at left and leaves exactly ONE luminous translucent blue afterimage of himself reaching out to the right. Two large distinct faces, back to back, fully inside the picture. Bring the real man's face inward at 35% across and 43% down, profile looking left. His echo's profile at 64% across and 40% down facing right, stretching a natural five-fingered hand into the air. A graceful silver-blue curling current bridges the two, a layered indigo sea and dark blue sky behind. No other figures. Preserve warmth of human skin against ice blue spectral light.
```

#### B39 星陨雨 · 蚀月星使

```text
Bring this lone sorceress IN from the right corner, keeping her recognizable silver curls illuminated by the meteors, her warm skin and crimson crescent diadem, star brooch, hoop earring and wind-whipped indigo robes. Fully frame her regal profile looking to the right with dark sky beyond her face; her eye at 65% across, 38% down, so her proud face reads clearly. She casts three searing vermilion stars over her shoulder with a graceful downstroke of a single hand, anatomically correct. Stagger the flaming starfalls on the left over a mountain valley, red trails arcing above the stars in muted violet storm clouds. Single, dynamic half-length figure.
```

#### B54 散页 · 漏刻守望者

```text
The single blue-hooded clock keeper opens one immense midnight blue volume. A torrent of bright ivory pages spirals up and away to the right past his raised hand. Move the elderly wizard's entire face down and a little INWARD, keep his bright round blue monocle just left of center, at 40% across and 40% down, clearly in view. Bright expressive brows and flowing white beard dramatically lit by the book. Keep his gesture, weathered hands with accurate anatomy, the open book prominently lit at 65% height, the distant shadowed brass clockwork in the upper background and deep indigo shadows. Blank paper without writing or markings.
```

## 破军犀王的攻城法术

以[破军犀王立绘](../assets/heroes/PF1_HERO_BREACH.webp)为角色和画风参考，用内置 imagegen 分别生成两张 1254 × 1254 方图。每次在共同提示词后追加对应的场景描述。完整画幅缩至 627 × 627，写入原图集位置，并同步更新[图鉴首页](英雄与专属卡.pdf#page=1)。

### 共同提示词

```text
Use the supplied hero portrait strictly as character model and painterly art direction. Create ONE new, full-bleed, square fantasy trading card illustration. Same individual as the reference: a colossally heavy bipedal anthropomorphic rhinoceros king with deeply wrinkled warm grey hide, a great single curved ivory nasal horn and a much smaller second horn behind it, dark amber eyes, one heavy engraved gold hoop on his ear, broad ancient chased gold gorget with a round sunburst clasp and voluminous deep vermilion cloak. Keep this precise rhinoceros face, humanlike shoulders and solid mass. Classic hand-painted fantasy oil on panel, precise sculptural brushwork, dramatic chiaroscuro, rich saturated oxblood reds, copper, old gold, deep shadows, warm atmospheric perspective. Strong simple silhouettes legible at small sizes; face, horn and primary action inside central 80% for card cropping. A single unified composition. No borders, layout, UI, lettering, watermark or typography anywhere. No bovine side horns, no tusks, no helmet on the rhino, no animal mane, no extra horns, no blood or gore.
```

### [R32 万军破城](../assets/cards/breach.png) · 左下

```text
SIEGEBREAKER ASSAULT. From inside the fortress looking out, at the instant the gates explode inward around him: the rhinoceros king leads an army and smashes through a towering double gate of iron-bound oak between two weathered stone towers. Medium-wide heroic action view from below, three-quarter frontal, his head lowered in fierce, controlled determination, horn thrust toward the viewer, massive bare grey shoulder forward as the battering ram. His head and shoulders dominate the center. Broad scarlet cloak streams back. His feet are planted with crushing momentum. Two huge broken halves of the iron-banded gate and a few artfully placed timber splinters fly toward the viewer framing both sides at the edges, jagged dark stone arch above; clear daylight pours through the jagged breach. Behind him a disciplined legion of much smaller armored allies charging in through the opening with long spears and fluttering triangular red standards, beneath a brilliant luminous pale golden sunrise and dusty sky. Distinct foreground, hero, distant army, with the strongest contrast on the rhino's face. Monumental weight and teamwork. No magic rings, no lightning, no fist pounding the ground, no roaring.
```

### [R13 破军怒吼](../assets/cards/stampede.png) · 右上

```text
SHATTERING ROAR. A kinetic, tightly cropped bust in strong LEFT-facing profile, chin raised, the rhino king planted on the RIGHT side of the square, mouth wide open roaring a deafening war cry across an entire enemy line. The upcurved ivory horn, glowing eye, wide-open blunt herbivore muzzle and golden hoop are strikingly clear, centered and large. A PAIR of immense translucent crescent pressure waves of pale luminous gold, arcing like ripples through windblown red dust, expands from his open mouth across the LEFT half of the picture. In the bottom left foreground, a few small backlit enemy helmets and battered blue-black round shields with spreading gold hairline cracks, pushed back by the sound. Above them distant rows of bent spears in dusty red haze. His deep red cape tears away in the wind to the right. Near-black plum and charcoal storm clouds behind the bright sweeping crescents, brilliant amber rim light outlining his ivory horn and rugged face. Give the weight of a supernatural roar through curved wind and rippling dust, never fire breath or a laser, no concentric graphic target rings. No castle, no gate, no weapons in his hands, no canine fangs.
```

## 铜角可汗的盾牌法术

以[铜角可汗立绘](../assets/heroes/PF1_HERO_BULL.webp)为角色和画风参考，使用内置 imagegen 分别生成两张方图。每次在共同提示词后追加对应场景。保留完整画幅，缩放至 [outliers 图集](../assets/cards/outliers.png)的原格位，另用原图更新[图鉴第四页](英雄与专属卡.pdf#page=4)。

### 共同提示词

```text
Use the uploaded hero portrait as the exact character model and painterly reference for ONE new full bleed square fantasy card painting, no typography, no borders, no lettering, no labels or watermark. He is the Bronzehorn Khan, a stocky powerful dwarf king with broad weathered features, great red brows, long copper-red moustache, TWO thick russet beard braids with golden cuffs, iron helm with two huge sweeping upcurved polished bronze horns, scarlet wind-blown cloak, blackened plate edged in bronze and a large battered round copper shield with a raised diamond boss. His face is human, helmet horns metallic. Classic fantasy oil painting with strong silhouettes, bold areas of color, warm directional highlights, deep shadows, tactile brushwork and dramatic perspective. Center the action inside the middle 80% for legibility as a small thumbnail.
```

### R50 熔铜盾击 · 第二行第三格

```text
MOLTEN SHIELD BASH. Dynamic close up from the side, a strong diagonal from upper left to lower right. On the LEFT the Khan leans forward in a ferocious charge, in right-facing profile, his fierce face, beard and horns clear. He is slamming his heavy round shield sideways into a single opposing steel helmet on the RIGHT. The glowing orange-hot copper rim strikes with an explosive fan of sparks at center-right, liquid gold flying in a bright arc against a deep smoky cool blue-black backdrop. His round convex shield is tilted toward us across the lower center, foreshortened so we see the front, with its three-dimensional gleaming diamond boss and a concentric band of incandescent hammered copper. The opponent is seen from the back, cropped by the right edge, knocked away. Kinetic and physical, no extra arms, no sword, no gore.
```

### R52 万夫莫开 · 第三行第一格

```text
ONE AGAINST A THOUSAND. A centered, frontal low-angle view from across a mountain fortress bridge. The Khan alone stands fast with legs braced under a luminous pale gold storm sky. He rises behind a massive, upright circular burnished dark bronze shield aimed straight at us, its golden boss in relief and a ridge of long imposing forged bronze spikes blazing with light around the edge. His head, eyes, two beard braids and two beautiful bronze helmet horns large and sharply readable above it; his scarlet cloak blows dramatically to the right. Three distinct dark enemy spear shafts thrust from the edges of the foreground inward toward the shield from both sides, their steel heads visibly splintering against the glowing spiked rim, amber pressure ripples and flying splinters shoot back along their paths, conveying retaliation. Shoulder-high ruined parapets frame him. Monumental and defiant, symmetrical iconic composition, against the light, no other faces or figures, no text.
```

## 绯影猎姬的快攻法术

### [R65 先发制人](../assets/cards/outliers.png) · 第四行第二格

以[绯影猎姬立绘](../assets/heroes/PF1_HERO_LIONESS.webp)为角色和画风参考，用内置 imagegen 生成 1254 × 1254 方图。保留完整画幅，缩至 314 × 314 写入原格位，另用原图更新[图鉴第四页](英雄与专属卡.pdf#page=4)。

```text
Use case: stylized-concept. Create ONE full-bleed square fantasy spell card painting for Prismfront, "Strike First". Use the supplied image strictly for the identity of the huntress and the painted art style. The exact same adult woman with warm dark brown skin, vivid crimson metal feline half-mask with two sharp ear points and fine gold trim framing intense amber eyes, heavy windblown black braids, round gold earrings, scarlet cloak and dark fitted leather. Paint a NEW moment, with a completely new pose and composition.

The fraction of a second she wins a duel on speed alone. Kinetic chest-up action close-up, the masked huntress explodes from LEFT to RIGHT in a low forward dash. Her striking, resolute three-quarter profile looking RIGHT, eyes razor focused on her opponent, face large and fully in frame just left of center, eye at 42% height. Heavy braids and rich red cloak streaming straight back to the left. With ONE naturally gripped short curved silver dagger she has already swept a brilliant fast rising diagonal across the center, her knife's tip just about to reach the dark visor of a surprised armored opponent. Only the slim cropped edge of this one opponent's blue-black steel helmet at the extreme right in shadow, his sword still being drawn at the lower edge, much too late. One elegant luminous arcing streak of hot pale gold follows her blade from lower left to center right like the swift stroke of a brush. No blade clash, no contact, no wound, no blood. Important: keep the huntress's face, the dagger and its bright edge clear and unobstructed, all within the central 75% of the square. Simple unmistakable silhouette at postage stamp size.

An instant of gorgeous warm golden dawn on distant rooftops against a smoky indigo sky, dramatic light gilding her cheek and scarlet mask. Old master fantasy oil on panel with tactile brushwork, strong chiaroscuro and spare impasto highlights. Saturated oxblood and vermilion, deep blue shadows, honey light. Full square image, no text, no letters, no watermark, no frame or UI, no flags, no ribbons around weapons, no moon, no duplicate blades or extra limbs.
```

### G71 · G72 · G73

`vitality.png` 由内置 imagegen 生成。左上为古树之心，右上为棘血战旗，左下为繁花共生。右下角的种荚未分配给卡牌。

```text
Use case: stylized-concept. Create ONE new square full-bleed game art atlas for Prismfront, EXACT 2x2 grid of separate square fantasy oil paintings with edges touching exactly at the 50% centerlines. Each painting has a different subject. NO gutter, margins, grid lines, borders, frames, UI, lettering, text, watermarks, labels or signatures anywhere.
Art direction: Museum-quality old master fantasy still life oil on linen, quiet and dramatic, unmistakably painted, chiaroscuro with powerful contemporary brush economy. Deep near-black forest-green backgrounds and warm honey gold highlights. One shaft of pearly light rakes from upper left. Broad luminous dark masses, sensual pigment and spare impasto at the point of focus. Strong iconic silhouette, one subject fills each square, clear centered focal points for postage stamp use. Restrained magic. No people, no digital VFX, no busy details.
UPPER LEFT: Heart of the Elder Tree. Extreme close-up of the trunk of a mighty ancient oak. Thick sculptural roots curl around a single large egg-like jewel of rich golden amber glowing from within the living wood. A tender green oak sprout unfurls at its top. Majestic, warm, vital.
UPPER RIGHT: Bloodthorn Banner. A torn crimson battle standard on a diagonal spear in a shadowy emerald forest. One massive black hooked thorn vine coils around it with piercing gold tips. A simple pale gold wild rose emblem on the billowing cloth. Defiant and bold.
LOWER LEFT: Kindred Bloom. Three luminous ivory peonies with small warm gold centers on a single arching green-gold branch. One large, fully open blossom at center, two smaller flowers on either side, linked by the same sunlit stem, jade leaves, deep dark pine ground. Brilliant cascading afternoon sunlight.
LOWER RIGHT: A single unopened moss-green seed pod hanging from a golden twig in shadow, muted green moss ground.
```

## [B11 逐光信使](../assets/cards/reflections.png) · 左上

用内置 imagegen 重绘，第一张参考图是原版逐光信使，第二张是[镜海龙驹](../assets/cards/undertow.png)（左下）。保留金印信封，让海面折光凝成的燕子衔信飞起。将 1254 × 1254 原画缩至 627 × 627 写回原格位，并同步更新[图鉴第三页](英雄与专属卡.pdf#page=3)。

```text
Use case: stylized-concept. Repaint image 1 as ONE new full-bleed SQUARE oil painting for the same fantasy card, Lightfoot Courier. Replace the entire human messenger with a swift, ethereal spirit of light in the shape of a swallow. Keep the distinctive cream envelope with a round antique gold seal, the midnight blue palette and the old-master paint handling. Image 2 is a reference only for the Mirror Sea faction's deep blue light, painterly surfaces and fantasy creatures.

Close, dynamic view. A single luminous swallow banks upwards to the right just above a dark mirror sea, chasing a slant of pearly light. It is made of refracted moonlight and translucent seawater. A sleek cobalt head with one bright dark eye in profile, a pearl-white breast, two elegant swept wings with long translucent silver-blue flight feathers, their edges dissolving into curling strokes of light. Its long forked tail streams away to the lower left like the crest of a breaking wave. In its short beak it firmly grips the upper corner of ONE small folded ivory envelope, its triangular flap and warm gold seal facing us, silhouetted clearly against dark blue. Make the connection between beak and paper unmistakable. An intimate, arresting silhouette, full of grace and speed. Head just right of center at 40% height, letter just below, both within the central two thirds. Fill the square with the bird, wings sweeping towards the edges. Simple deep indigo atmospheric ground, a few broad strokes of dark rippling sea below.

Classical fantasy oil on linen, tactile brush marks, luminous glazes, dramatic chiaroscuro, spare impasto on the feathers and seal. Restrained and magical, legible even as a tiny thumbnail. No human figures, no other creatures, no clothing, no floating symbols, no glitter, no digital effects or neon, no text, no frame, no watermark, no UI, no collage.
```

## 英雄技能图标

[技能图集](../assets/skills.webp)由内置 imagegen 分三次生成。先参考[英雄原画](../assets/heroes)生成绿色组，再把绿色组放在红、蓝两组参考图的首位，统一用光、笔触和主体比例。图中只画技能本身，边框、魔力和冷却轮数由[战斗界面](../ui/HeroSkills.cs)绘制。

沿分界线切开原图，每格去掉四周 3 像素，居中裁成正方形，缩至 160 × 160。按红、绿、蓝的顺序纵向拼成 4 列 11 行的 WebP。每行两位英雄，每位英雄先被动、后主动。五位只有一种技能的英雄各预留一格，方便在卡牌编辑器中添加另一种技能。游戏按 [HeroSkill.AtlasHeroes](../ui/CardLibrary.cs) 定位，取样再内缩 4 像素，避免缩小时混入邻格颜色。

### 共同提示词

将下文各组的参考图说明、网格、色调和逐行内容分别填入 `references`、`layout`、`palette` 和 `subjects`。参考图文件名省略 `PF1_HERO_` 和 `.webp`。

```text
Use case: stylized-concept, painted game UI texture.
{references}
LAYOUT IS CRITICAL. {layout} Every cell a perfect square and EXACTLY the same size, axis aligned and touching edge to edge. Fill the entire image. No outside margin, no gutters between cells, no strokes around cells, no frames, no bevel, no rounded corners, no text, digits, symbols of typography, labels, captions, or watermarks. Each little painting has its OWN full-bleed dark, richly colored atmospheric background up to the boundary. Nothing crosses into an adjacent painting.
Match the reference game’s illustrative fantasy oil painting. Rich, confident visible brush shapes, luminous magical light sculpting tactile material. Each ability like an expensive hand-painted miniature spell icon. ONE tightly art-directed collection. Deep jewel shadows against a clear luminous silhouette, brightest glint near the upper left or center. A powerful dynamic gesture and a single iconic subject LARGE enough to immediately identify at only 28 pixels. Bold, simple and graphic in value grouping but fully painted, with dimensional forms. No flat clip art or vector silhouettes, no graphic outlines, no abstract logos, no photographic elements, no 3D renders. Avoid clutter, busy filigree, small particles, excessive sparkles or uniform circles. No full bodies or scenes. FILL about 80 percent of each square with the subject. Keep the most important details off the edges and the bottom right corner, a game counter will sit there later. Do not draw any counters.
{palette}
Use this exact sequence, LEFT TO RIGHT within each horizontal row:
{subjects}
Strictly preserve this grid and icon count. Give each distinct subject equal space and importance. Nothing else.
```

绿色组的 `references`

```text
Create a SINGLE production-ready fantasy ABILITY ICON ATLAS by reinterpreting the supplied original hero paintings as miniature skill art. The input art is the reference for brushwork, lighting, colors, lore and objects only. All cells have completely new compositions. Paint the asset, edge to edge. No mockup or interface around it.
```

红、蓝两组的 `references`

```text
Create a SINGLE production-ready fantasy ABILITY ICON ATLAS by reinterpreting the supplied original hero paintings as miniature skill art. Image 1 is the FINISHED sister sheet of forest skills in this game. Closely match that first image's art direction, painterly brushwork, deep contrast, subject scale, crisp readability and edge-to-edge square grid construction. Replace ALL of its subjects and colors with the new theme below, with NO remaining forest or green motifs. Subsequent reference images are the original portraits of this faction: use them for the specific objects, materials, identity and color palette. All cells have completely new compositions. Paint the asset, edge to edge. No mockup or interface around it.
```

绿色与蓝色组的 `layout`

```text
1:1 SQUARE IMAGE. Exactly FOUR COLUMNS and FOUR ROWS of 16 DIFFERENT square icons. Exact cuts at 25%, 50%, 75% of canvas width AND height.
```

红色组的 `layout`

```text
LANDSCAPE 4:3 RECTANGLE, exactly FOUR COLUMNS and THREE ROWS of 12 DIFFERENT square spell icons. Exact vertical cuts at 25%, 50%, 75% of canvas width, and horizontal cuts at one third and two thirds of canvas height. Do NOT add a fourth row.
```

### 绿色技能

参考图依次为 `GREEN`、`BRIAR`、`MOON`、`SHELL`、`STAG`。

同根、归林、授艺、架势 / 棘刺、荆棘甲、月铠、狼嚎 / 繁花、甘露、结痂、敷药 / 甲阵、覆甲、生生不息、扎根

```text
The forest heroes. Cohesive emerald and deep jade shadows, warm bronze or pale gold highlights. Contrast each motif's accent color against that green palette. Preserve individual color differences across the sheet, one shared painter.

ROW 1: (1) Two golden living tree roots twisting together in a bright branching knot beneath two green leaves. (2) A luminous amber spirit fox head in profile, one sweeping emerald vine curling toward it, inspired by the fox in image 1. (3) A green leather fist gripping the gold hilt of a single bright jade sword angled upward. (4) Two great bright curved jade blades crossing in a defensive X, bright gold clash spark at their crossing.
ROW 2: (1) A dramatically magnified sweep of hooked ivory thorns on a crimson briar vine with one ruby red dew drop, sharply pointed silhouette against the jade. (2) A solid dark green pointed breastplate edged in ivory thorns, a brilliant ruby set at its center, inspired by the thorn queen. (3) A shining silver crescent moon cradled by two silver armor plates shaped like a wolf's ears on deep pine teal. (4) A white wolf's head in profile howling upwards, moonlight shining from above against a cool dark teal forest.
ROW 3: (1) A big open coral-pink peony glowing from its golden center, emerald foliage behind. (2) A huge luminous aqua dewdrop hovering above a cupped fresh green leaf with a splash of life-giving gold light. (3) A forearm wrapped in broad warm ivory bandages, a medicinal leaf tucked under the wrap, glowing green healing light. (4) A single round stoppered glass potion bottle, bright emerald elixir, amber gold trim and a mint leaf on its side.
ROW 4: (1) Three interlocked golden hexagonal shield scales in a tight triangular cluster, viewed front on, vivid green light in the seams. (2) A single domed moss-green tortoise shell with big green plated scutes and warm bronze rim, seen in three-quarter view, energy flowing over it. (3) A single bright golden seed opening with two strong luminous spring-green sprouting leaves, inspired by the stag's sprig. (4) A massive living oak tree guardian face, glowing amber eyes and gnarled trunk with two heavy roots plunging into the earth, bright leaf crown.
```

### 红色技能

参考图依次为绿色技能原图集、`RED`、`BREACH`、`RIDER`、`LIONESS`。

战意、催锋、冲阵、合围 / 怒痕、预留、复燃、预留 / 震城、固守、猎首、暗影步

```text
The blazing army. Cohesive deep wine, crimson and burnt umber shadows, brass and pale amber highlights. Majestic, fiery kinetic energy and expression. Contrast steel, ivory and glowing honey against deep blood red, with dark violet shadows for the huntress. Do not put flames on everything. Unique silhouettes, textures and accents, all one shared painter.

ROW 1: (1) The lion king's roaring golden lion head in three-quarter profile, bright ivory fangs, three simple crown spikes, huge windblown scarlet mane. (2) His single striking wooden mallet slamming down on a red war drum with a gleaming gold rim, a bright shockwave sweeping out. (3) Charging rhinoceros head seen nearly side-on with a massive upswept bright ivory horn and gold ear ring, crimson cape rushing back. (4) Three unmistakable large silver spearheads converging INWARDS from different directions on one bright clash of light, ribbons of crimson whipping behind.
ROW 2: (1) Three diagonal blazing claw gashes raked across very dark tiger fur, orange and crimson scars glowing like heated metal, strong simple stripes. (2) A giant outstretched pouncing orange tiger paw, black stripes and huge ivory claws, close up foreshortened. (3) A single glorious golden fire phoenix bursting upward from glowing embers, wings raised wide, searing light on its face, inspired by the ram portrait. (4) A proud obsidian ram head in profile with a giant curl of gold-bronze horn, red cape, burning sparks behind.
ROW 3: (1) A heavy square medieval stone watchtower with castellated battlements, splitting in two from a powerful explosion of brilliant gold fire in its center, tumbling masonry. (2) A single front-facing iron tower shield with two sweeping bull horns made of burnished bronze and a diamond-shaped gold boss, backlit in scarlet. (3) A close-up of the huntress's lacquered scarlet cat mask with pointed ears, golden edging and piercing bright amber eyes on deep midnight purple shadows, no other face. (4) A single flashing curved silver dagger with a golden hilt lunging diagonally across the painting, long streak of a scarlet cloak swooshing after it, cool-purple shadows, from the huntress portrait.
```

### 蓝色技能

参考图依次为绿色技能原图集、`STAR`、`FROST`、`CLOCK`、`MIRROR`。

残影、折跃、星录、星辉 / 预留、裁决、预留、镜像 / 冰泉、霜封、月蚀、点星 / 报时、拨针、蓄雷、预留

```text
The arcane scholars. Cohesive deep indigo and sapphire shadows, silver, turquoise, violet and pale gold highlights. Contrast the accent color of each motif against that blue palette. Distinct silhouettes and colors, one shared painter.

ROW 1: (1) Two overlapping ghostly male profiles with streaming white hair and a small diamond of mirror glass over one eye, facing the same direction, the rear head dissolving into echoing trails of brilliant cyan. (2) A swirling upright elliptical portal of electric cyan light with one brilliant lance of light shooting through diagonally from its dark center. (3) An ancient open spellbook with gold binding and navy pages, a small bright constellation rising from its pages, no writing. (4) A radiant eight-pointed golden compass star, luminous gold core and long sharp rays on deep royal blue space, inspired by the scholar portrait.
ROW 2: (1) One sharp teardrop-shaped full silver judge's mask with glowing narrow eyes in a dark indigo hood, golden trim. (2) A massive vertical silver blade of judgment plunging point first through a bright horizontal glowing ring, cleaving the violet void with an explosion of violet light. (3) A single teardrop-shaped faceted aquamarine glass crystal catching a shard of rainbow light against deep blue water. (4) Two matching large diamond shaped shards of mirror glass side by side, angled symmetrically toward each other, each reflecting the same vivid turquoise cresting ocean wave, bright silver edges.
ROW 3: (1) A gracefully curving luminous ice-blue fish made of pure spring water leaping upwards from a rippling pool, long trailing fins, from the frost spirit portrait. (2) A huge jagged six-pointed snowflake made of chunky translucent white ice crystals, brilliant center, frosty turquoise mist. (3) A dark eclipsed moon edged with a burning scarlet-pink crescent of light across the lower rim, dramatic on very dark indigo blue. (4) A brilliant gold falling star with a sharp white blazing core and a streaking tail of violet and gold fire sweeping diagonally down from the upper right.
ROW 4: (1) An ornate glass hourglass in a gold bronze frame with streams of glittering bright gold sand, tilted dynamically on royal blue, inspired by the timekeeper. (2) A large gilded clock dial with two strong diagonal golden hands and a sapphire center, a single sweeping arc of light showing the hands turning fast. No numerals, no writing. (3) One bold thick jagged white lightning bolt charging between two blue spheres inside a violet storm. (4) A raven's dark powerful talons gripping a bright orb of trapped purple lightning, accented with a single white feather.
```

## 灰路烽火

四位英雄的头像、完整立绘、28 幅专属卡插画及两行技能图标用内置 imagegen 生成。画面沿用旧卡的古典油画笔触，石拱桥是贯穿四组画面的地标。桥上是红色汗庭的落日和军阵，桥下是绿色榕林笼罩的渡口，河水一路流到蓝色的沉城遗迹。

以下保留首版提示词和参考图的顺序。沉城占星师和「星幕低垂」的新版原画见[沉城占星师的北欧造型](#沉城占星师的北欧造型)。方形四宫格均按左上、右上、左下、右下排列。图集尺寸为 1254 × 1254，每格 627 × 627。卡牌裁切与索引见 [CardLibrary](../ui/CardLibrary.cs)。

### [四位英雄的头像](../assets/cards/wayfarers.png)

参考图依次为[council.png](../assets/cards/council.png)、[rising.png](../assets/cards/rising.png)。

```text
Use case: style-transfer. Repaint the first supplied 2x2 square game portrait sheet with FOUR NEW original character busts for the same game, preserve the edge-to-edge 2 by 2 square painting layout exactly. Image 2 supplies additional references for the red, green, and blue background hues and old-master finish ONLY. New faces and accessories in ALL four paintings. A single square 1536x1536 atlas of four perfectly square closeup portraits. Paint the edges exactly touching, the divisions precisely at 50% vertical and horizontal. NO gutters, frame, border, UI, typography, signatures, letters, or separators.
Preserve Prismfront's classical fantasy oil on linen, rich confident visible brushwork, warm sculptural planes against very deep shadow. A single raking light from above left catches a cheekbone, hair, burnished metal. Luxurious and dramatic yet restrained. Painterly soft edges in shadow, tiny impasto accents in light. Deep atmospheric near-black monochrome grounds matching each faction. No scenery here. Close crop from a slightly low angle, a heroic head filling most of its own square, eyes at upper third, easy to distinguish at tiny size. No digital glow, no anime, no photographic render.
UPPER LEFT: The Cinderwheel Lord. A broad proud older fantasy dwarf charioteer turning toward the right, deeply tanned craggy cheeks, a broad forked SNOW WHITE moustache swept back in the wind, short square white beard. Distinctive dark iron open-faced helmet with a bright burnished bronze wagon-wheel medallion on the forehead and a swept crimson horsehair crest. NO horns. Red scarf. Smoky oxblood background.
UPPER RIGHT: The War Drummer. Fierce regal adult East Asian steppe warrior woman, windblown jet black high ponytail, vermilion brushstroke on each cheek, small beaten-gold sun disc on a narrow scarlet headband, dangling crescent earrings and scarlet cloak over bronze scale armour. Turned three quarters toward the LEFT, one thick scarlet padded drum mallet over her shoulder. A deep burgundy sunset ground.
LOWER LEFT: The Banyan Ferryman. An anthropomorphic river otter captain with a wise dark eyed OTTER face, dense umber fur, cream muzzle, glistening whiskers. A conical woven reed hat decorated with one tiny yellow leaf, dark emerald cloak fastened by a golden leaf clasp, a wooden ferry pole on the side. Warm sunlight grazing the hat. Deep mossy green ground.
LOWER RIGHT: The Oracle of the Drowned City. Noble mature dark-skinned man, short salt-and-pepper curls, neat black goatee streaked silver. A horizontal lapis-blue silk blindfold covering both eyes embroidered with ONE golden eight pointed star at the center. Chin up, silver starlight on his cheek, sapphire robes, gold collar, deep nocturnal blue ground. The blindfold is his signature.
Only this grid of four magnificent new paintings. Preserve the ratio and square centers.
```

### 四位英雄的立绘原图

每格去掉四周 4 像素，导出为 619 × 619 的 WebP。按顺序分别为[烬轮战侯](../assets/heroes/PF1_HERO_CHARIOT.webp)、[赤原鼓姬](../assets/heroes/PF1_HERO_DRUMMER.webp)、[榕桥摆渡人](../assets/heroes/PF1_HERO_FERRY.webp)、[沉城占星师](../assets/heroes/PF1_HERO_ORACLE.webp)。下方提到的立绘原图就是这四幅画按原顺序拼成的四宫格。

参考图依次为[wayfarers.png](../assets/cards/wayfarers.png)、[PF1_HERO_BULL.webp](../assets/heroes/PF1_HERO_BULL.webp)、[PF1_HERO_LIONESS.webp](../assets/heroes/PF1_HERO_LIONESS.webp)、[PF1_HERO_STAG.webp](../assets/heroes/PF1_HERO_STAG.webp)、[PF1_HERO_ECLIPSE.webp](../assets/heroes/PF1_HERO_ECLIPSE.webp)。

```text
Use case: identity-preserve. Transform these four headshots in image 1 into four cinematic action portraits. Keep the four heroes' identities, faces, hats, costume colors, emblems, ears, ages AND their exact positions in the 2x2 square atlas. Make completely new poses and scenes for each. Images 2 through 5 are from this game and demonstrate EXACTLY the desired lighting, brushwork, action crop and backgrounds for a large hero illustration, use ONLY as style reference. Output one high-resolution 1:1 SQUARE 2 by 2 atlas of FOUR separate square full-bleed classical fantasy oil paintings. Paintings meet exactly on horizontal and vertical halfway lines, no divider lines, gutters, borders, margins, frames, UI, text, signatures or labels. Each painting fills its whole square.
Same rich oil on linen surface, old-master chiaroscuro, clear painterly shapes with a few crisp impasto highlights. Dark, saturated dramatic scenes. A heroic half-figure close enough to see the eyes, 3/4 action view. Center each face about 35% down its cell, make it BIG. Keep visual weight away from top left and bottom corners where game UI goes later. Compelling theatrical scenery painted in atmospheric layers behind each hero with a single unifying light. No CGI, no anime, no flat graphic symbols.
Upper left: same WHITE moustached dwarf with crimson plume and bronze wheel helmet, leaning aggressively forward as he hurtles along the Grey Road, one heavy gauntlet gripping the reins of his speeding antique war chariot. An enormous hot bronze spoked chariot wheel sweeping across the lower foreground. His long red scarf and moustache stream back in the wind. Smoky volcanic valley and great stone bridge with a beacon silhouetted against a fiery vermilion sky.
Upper right: same East Asian war drummer, scarlet cheek paint, gold sun headdress, black hair and red cape flying. She turns to strike an enormous red and gilt leather war drum filling the lower foreground with a short red padded mallet, other arm raised to sound the final beat. A procession of crimson banners across a high stone bridge behind her against a deep carmine and molten gold dusk sky.
Lower left: same anthropomorphic river OTTER boatman, wide straw hat with yellow leaf and emerald cloak, pushing hard against his long pole from a wooden river punt. From underneath a mossy stone arch of a bridge with trailing banyan vines, a shaft of golden sunlight pours across the otter and a patch of jade river in a deep green woodland.
Lower right: same mature dark-skinned male oracle, silver forelock, short beard and deep blue silk blindfold bearing its SINGLE gold eight-pointed star. Raising a hand to suspend a brilliant ice-white shooting star just above his palm. The long tracer lights his upturned face, windblown lapis robes with gold trim. Distant broken aqueduct arches and towers emerge from a drowned ancient city in an inky midnight blue sea beyond.
Only four luxurious action paintings in the EXACT square two by two layout.
```

### 专属卡共同提示词

每组将共同提示词与下方相应段落用换行符连接。

```text
Use case: style-transfer. Repaint the supplied square 2 by 2 oil painting atlas with four NEW subjects as the next four cards in the SAME fantasy strategy game. The 2x2 input card sheets give exact brushwork, shadows, background colors, palette and subject size. The last reference, the four new heroes of the Grey Road, supplies specific character and costume continuity only where indicated. REPLACE ALL old compositions. One very high resolution square game art texture consisting of EXACTLY FOUR different individual equally sized SQUARE paintings in a precise TWO BY TWO grid, FULL BLEED, meeting at exactly 50% horizontally and vertically. No margin, grids, borders, labels, text, watermarks, graphic design, icons, UI or typography of any kind. No elements cross over between images.
Art direction: Masterful representational fantasy oil paintings, lush visible strokes on linen, sculptural anatomy and tactile materials, broad luminous dark masses, a shaft of pearly light from the upper left with impasto accents at the focal point. Quiet grandeur, iconic silhouettes, restrained magic, forms turning into the shadow. Avoid photographic realism, avoid digital illustration gloss, vectors or 3D. Keep the four background colors in the established faction palettes: dark oxblood and burnished red for the steppe army, mossy forest greens for riverfolk, deep midnight sapphire blues for the sunken city. Hints of the great stone bridge only where apt. Tightly cropped. A strong and legible central gesture unique to each, subject large enough for a small hand of cards. Keep the main interest away from the corners especially the upper left. Paint to all four edges of each square.
In row order, four independent square oil paintings:
```

### [R71 开路隼 · R72 战车铁匠 · R73 撞门巨犀 · R74 清道令](../assets/cards/outriders.png)

参考图依次为[stampede.png](../assets/cards/stampede.png)、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
ALL FOUR RED, same firelit oxblood sky and bronze of the upper left chariot lord's clan.
TOP LEFT: Roadcleaver Falcon, a large black and rust hunting falcon banking with one wing arched high, sharp hooked beak, fierce bright golden eye, strips of red silk flutter from the bronze jesses on its talons, moving to the right through wind. Cream barred feathers. Dark carmine ground.
TOP RIGHT: Wheelwright, close portrait of an adult sturdy female dwarven ironsmith, cropped dark auburn braided hair, forehead darkened by soot. Fine smile of satisfaction. She holds a raised hammer and the incandescent bronze rim of a chariot wheel on the forge before her, lit from the glowing metal. Burgundy shadows.
BOTTOM LEFT: Gatebreaker, monstrous charging woolly rhinoceros in three quarter frontal view, a great steel battering ram sheath strapped about the horn with bronze rivets, torn crimson war cloth. Its armored head bursting through a shattered oaken gate, wood splinters in the blazing light, iron eyes.
BOTTOM RIGHT: Clear The Road. Show the same white moustached wheel-helmeted dwarf as in image 2, this time on foot swinging a grand red signal flag to one side, issuing a command to split two receding ranks of dark soldiers. A roadway opens between them in perspective, a sweeping arc of light and scarlet cloth. The commanding arm and gesture fill the foreground.
```

### [R75 淬火车轴 · R76 驰越雄关 · R77 滚雷索 · R78 响铃貂](../assets/cards/roadfire.png)

参考图依次为[stampede.png](../assets/cards/stampede.png)、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
ALL FOUR RED. Burnished copper, charcoal and deep crimson, dusk over the pass.
UPPER LEFT: Quench the Axle, extreme close-up of a heavy steel cylindrical axle and ornate bronze spoked chariot wheel hub as the smith pours a stream of water across the heated orange iron, painterly steam and droplets. The big round glowing hub is sharp, dominant.
UPPER RIGHT: Breach the Pass, dynamic three quarter view of two magnificent black horses with red braided tack galloping straight out of parted fortress gates towards us. They draw the red chariot of the plume-helmeted white moustached dwarf from upper left of the second reference, against a glorious wedge of sunset light. Focus on the rush of the pair of horses from the blinding gap.
LOWER LEFT: Thunder Lariat. Dynamic closeup. A mailed arm being yanked hard to the left by a taut coil of blazing braided copper chain wrapped around its dark armored wrist, bright yellow sparks crackling along metal, rich maroon cloak and background. Elegant clear hooked pulling gesture. No figures beyond the forearm.
LOWER RIGHT: Bell Marten. Slim chestnut-brown, cream-throated pine marten with two little golden bells on a loose red silk collar springs to the left toward the viewer, against a warm oxblood sky, a flowing crimson banner far behind. Whiskers catch highlights, round ears and sharp lively expression, paws outstretched with little claws. Classic animal portrait.
```

### [R79 执鼓近卫 · R80 赤幕战象 · R81 并肩 · R82 交旗](../assets/cards/warband.png)

参考图依次为[stampede.png](../assets/cards/stampede.png)、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
All four are of the steppe war drummer's unit, sumptuous deep oxblood cloth and burnished bronze, sparse brushy red clouds, sunset side light.
UPPER LEFT: Drum Guard. A powerful adult dark bearded steppe sentry with a single crimson plume on his pointed bronze helm, guarding a great leather army drum behind his left shoulder. Dominant large round wood and bronze shield edged with rivets in front of him. Looking warily to our right, a soldier's wary watchfulness.
UPPER RIGHT: Red Mantle Elephant. Massive armored Asian war elephant with raised curling trunk and long ivory tusks wearing a magnificent crimson gold-edged silk caparison sweeping over its back. Dull golden forehead armor with a sun medallion. Bellowing above silhouetted spears, rich warmth, light glints.
LOWER LEFT: Shoulder to Shoulder. THICK half-length back-to-back portrait, the same fierce Asian war drummer from the top right of the second image, black hair and sun headband, and the same white moustached dwarf from the top left, very close, shoulders pressed together, surveying their two opposing directions as one. Shared scarlet cloaks blown by a common wind. Focus on the two expressions in profile.
LOWER RIGHT: Crossed Standards. Two massive great forked red and pale gold swallowtail battle standards borne on long bronze poles crossing in a bold X at the heart of the image, rippling in opposite directions above the stone arch bridge and dark marching cavalry. Big heroic silhouette of waving fabric, sharp spear tips, diagonal chimney of golden sunlight behind them. No lettering, no insignia.
```

### [R83 落日鼓阵 · R84 无声令 · G74 灯蕊蛙 · G75 苇舟斥候](../assets/cards/sundown.png)

参考图依次为[stampede.png](../assets/cards/stampede.png)、[verdure.png](../assets/cards/verdure.png)、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
The TOP row is two RED faction spells, the BOTTOM row two GREEN riverfolk minions. Strong contrast between the rows. Image 1 for red and image 2 for green lighting, image 3 for character identity.
UPPER LEFT: Sunset Cadence. Close foreground view along THREE great copper-bound leather war drums in perspective. Two crimson padded mallets strike the foremost drumhead raising a burst of dust in the golden light of the setting sun. A line of silhouetted cavalry on a bridge in the distance. Smoldering red and gold. Bold and simple.
UPPER RIGHT: Silent Signal. Intimate dramatic oil portrait of the SAME black-haired East Asian woman drummer from the upper right of image 3, same gold sun on headband, red cheek paint, golden earrings and red cloak. Looking directly at the viewer, she presses her one raised index finger to pursed lips in a gesture for silence. Hair blows in a warm wind. Deep burgundy shadows, golden rim highlights.
LOWER LEFT: Lamplight Frog. Enchanting close-up of a brilliant jade tree frog with luminous amber eyes, pausing on a large wet lotus leaf with one small cup-shaped lamp flower blooming warm gold in front of its nose. Raindrops reflecting sunlight, rich dark green ground, textured moss and blurred water behind. The frog fills the square.
LOWER RIGHT: Reed Boat Scout. Small but formidable anthropomorphic water vole lookout with a white chin, round brown ears, pointed snout, wearing a green cowl of reeds and a red neckerchief, drawing a short wooden bow from the raised prow of a woven reed boat. Strong triangular silhouette, wet forest greens and honey shaft of sunshine on its eye and arrows, green river beneath the distant vine covered arch.
```

### [G76 榕须河卫 · G77 渡口驮龟 · G78 撑篙归岸 · G79 并舟](../assets/cards/ferrymen.png)

参考图依次为[verdure.png](../assets/cards/verdure.png)、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
These FOUR are all green cards, in one setting of a shadowed deep green woodland tributary of the same grey stone arch bridge, warm golden morning light shafts, amber highlights on dark wet foliage, varied camera and subject scale.
UPPER LEFT — Banyan river sentinel. Dramatic close three-quarter of an anthropomorphic giant, an ancient living banyan tree warrior with mossy ridged bark face, honey luminous eyes, huge hanging tangled root beard and a shield of twisted vines, standing stern guard over the river. Bold silhouette against sunlit spray.
UPPER RIGHT — Pack turtle of the ferry. An enormous kindly mossback river turtle, head raised and looking toward the viewer, wading purposefully through emerald waters with ropes of traveling bags and wicker baskets full of fresh herbs strapped on shell. Misty background arch.
LOWER LEFT — Push into the shallows. The SAME otter ferryman hero as lower left in final reference, recognizable straw conical hat, brown fur, green cloak, uses his long bamboo pole to push a narrow skiff away from a bank, looking back at the one small magical glowing green sapling left behind at water's edge in the foreground. Sunbeams and drifting green sparks.
LOWER RIGHT — Trading places. Dynamic overhead, two curved leaf-shaped wooden river skiffs with engraved rims, dark wood and green crescent leaf sails, dart past one another in opposite directions on luminous green deep water in the shade of the bridge. Two curling white wakes draw an S. Strong diagonal composition.
```

### [G80 榕荫渡口 · B71 引潮星鳐 · B72 观星隼 · B73 倒转星盘](../assets/cards/archway.png)

参考图依次为[verdure.png](../assets/cards/verdure.png)、[reflections.png](../assets/cards/reflections.png)、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
ONLY the first square is green, the other THREE are blue. The weathered stone arch bridge recurs at different distances to link the regions.
UPPER LEFT — Banyan Landing, the green card. An enormous old banyan's luminous mossy branches encircle a secluded wooden ferry landing over a dark winding emerald river; one leaf-sailed skiff moored to it, rope, tiny warm bronze lanterns glowing on wood posts. Golden sunlight filtering through canopy, stone arch bridge in the distance. A gentle jade aura cradles the sheltered boats.
UPPER RIGHT — Star ray, blue. Heroic foreshortened view of a huge dark blue magical manta ray leaping from the sapphire waters of a flooded city at midnight. Its wide glistening wings are speckled with shimmering constellations traced in gold and softly glowing blue, silvery wake. Worn stone arches silhouetted in far background.
LOWER LEFT — Stargazing hawk, blue. Regal close-up THREE QUARTERS of a magnificent living hawk in profile looking up, sleek midnight blue and silver feathers, detail of gold engraved celestial filigree mounted to a tiny gold collar, bright gold eye, beak sharply modeled. Moonlit ruins and a few warm stars behind, rich blue haze.
LOWER RIGHT — Reversed astrolabe, blue. A single large spinning ancient brass astrolabe, oblique view of interlocking rings, engraved gold crescent pointers and an incandescent white blue jewel in the center. Two opposing swirls of silvery tidal water stream out around it over drowned city arches in the dark blue night. Keep design sculptural and pictorial, no glyphs or legible symbols.
```

### [B74 断桥 · B75 碎星针 · B76 沉城回声 · B77 星幕低垂](../assets/cards/starfall.png)

参考图依次为[reflections.png](../assets/cards/reflections.png)、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
All FOUR are blue spells. Set in the same drowned ancient city as the bottom right hero, blue mist, fractured stone arches, sapphire shadows, silvery magic with touches of old gold. Use very different subject scales in each square.
UPPER LEFT — Broken Span. Massive partly collapsed stone arch bridge in the flooded city, seen from below and to one side. A great rolling wave smashing a breach in the central arch, tumbled chunks of broken masonry hanging mid-air, pale diagonal shafts of cold light over distant city, powerfully cinematic but legible.
UPPER RIGHT — Starlit needle. Extreme close-up of one glowing impossibly fine silver throwing needle with two tiny golden vane fins and a piercing bright tip streaking diagonally from upper right to lower left. It has just pierced a suspended blue gem into fragments. A single silver wake like a comet, iridescent glints, stars fading across a dark blue night sky. Distinct sharp gesture.
LOWER LEFT — Sunken Echo. One great spiraling upsurge of magic seawater launches a small armored fantasy infantryman in bronze helmet and dark red cloak bodily aloft away from the sea below, an expressive pose, arms spread in startled surprise. Powerful lifted silhouette against foam. Ancient ruins of stone arches flooded by ink blue midnight tides, rim lighting.
LOWER RIGHT — Curtain of Stars. The SAME dark brown skinned male oracle as bottom right of the final reference (distinctive blue blindfold with a golden star over the eyes, neatly trimmed dark and silver beard, gold-edged blue robes), seen in profile on the right side, one upturned hand gesturing, casting an intense diagonal shower of falling silver stars over moonlit drowned city roofs and the arches of an aqueduct at left. An epic spell, few distinct glowing lights each with long tapering trails.
```

### [灰路烽火技能图标](../assets/skills.webp)

沿分界线裁切，每格四边各去掉 3 像素，居中裁成正方形后缩至 160 × 160。新图标追加到原图的第 12 和 13 行，每位英雄的左格为被动，右格为主动。四个生效的图标依次是长驱、暮鼓、换防和悬星，其余四格预留。

参考图依次为[扩展前的技能图集](../assets/skills.webp)（前 11 行）、[四位英雄的立绘原图](#四位英雄的立绘原图)。

```text
Use case: stylized-concept, painted game UI texture. Create a small additional sheet of EXACTLY EIGHT icons with new subjects. Match the bright luminous painterly fantasy skill icons in first reference. The second reference supplies four new heroes and their costume motifs. Do not copy the grid size of either reference.
LAYOUT IS CRITICAL. One wide landscape canvas in aspect ratio 2:1, EXACTLY FOUR COLUMNS AND TWO ROWS. Each horizontal row has EXACTLY FOUR icons. First row all red. Second row green, green, blue, blue. Equal-sized square icons in a regular atlas. Every cell a perfect square and EXACTLY the same size, axis aligned and touching edge to edge. Fill the entire image. No outside margin, no gutters between cells, no strokes around cells, no frames, no bevel, no rounded corners, no text, digits, symbols of typography, labels, captions, or watermarks. Each little painting has its OWN full-bleed dark, richly colored atmospheric background up to the boundary. Nothing crosses into an adjacent painting.
Match the reference game’s illustrative fantasy oil painting. Rich, confident visible brush shapes, luminous magical light sculpting tactile material. Each ability like an expensive hand-painted miniature spell icon. ONE tightly art-directed collection. Deep jewel shadows against a clear luminous silhouette, brightest glint near the upper left or center. A powerful dynamic gesture and a single iconic subject LARGE enough to immediately identify at only 28 pixels. Bold, simple and graphic in value grouping but fully painted, with dimensional forms. No flat clip art or vector silhouettes, no graphic outlines, no abstract logos, no photographic elements, no 3D renders. Avoid clutter, busy filigree, small particles, excessive sparkles or uniform circles. No full bodies or scenes. FILL about 80 percent of each square with the subject. Keep the most important details off the edges and the bottom right corner, a game counter will sit there later. Do not draw any counters.
Use this exact sequence, LEFT TO RIGHT within each horizontal row:
TOP ROW. 4 red icons. Carmine to deep burgundy shadows, bright fiery gold accents.
1. One empty bronze charioteer's helmet in profile, distinctive great swept back bright red plume, cheek guards.
2. One blazing golden spoked chariot wheel speeding towards the right leaving a powerful fire trail, bold, dynamic.
3. Two thick red padded drum mallets striking a red hide war drum, golden sunset explosion on impact.
4. A golden-tipped standard with a tattered scarlet banner streaming dramatically out into the wind.
BOTTOM ROW. 2 green icons in emerald shadow with yellow-green light then 2 blue icons with deep midnight shadows and icy white accents.
1. Bright green leaf-shaped ferry skiff with one gold paddle, white foaming curling wake below on shadowed emerald water. Bold leaf boat silhouette.
2. One woven conical bamboo hat like the otter ferryman wears, with a bright green sprig, against dark green sunbeams.
3. A floating royal blue cloth blindfold with a golden star-shaped clasp, trailing blue silk flapping in the breeze against dark navy.
4. One large white-gold radiant four-pointed star falling diagonally toward a tiny broken stone arch below, three brilliant streaks across sapphire night.
Strictly preserve this grid and icon count. Give each distinct subject equal space and importance. Nothing else.
```

## 沉城占星师的北欧造型

用内置 imagegen 重绘[英雄立绘](../assets/heroes/PF1_HERO_ORACLE.webp)、[头像](../assets/cards/wayfarers.png)和[星幕低垂](../assets/cards/starfall.png)。三幅画都保留蓝绸眼罩和金色八芒星。银金色侧辫、束须、毛皮披肩和金线结纹是新造型的共同特征。立绘中的一颗悬星到了「星幕低垂」里化为整片星雨，落向极光下的峡湾和半沉的屋舍。

原版参考图取自提交 `a3640b8`。三张新原画均为 1254 × 1254。立绘缩至 619 × 619，以质量 96 编码为 WebP。头像和专属卡各缩至 627 × 627，写回各自图集右下格。同步更新[官网头像](../web/site/images/wayfarers.webp)和[插画图鉴第 7 页](英雄与专属卡.pdf#page=7)中的立绘与 B77。

### 英雄立绘

输入为原版 `PF1_HERO_ORACLE.webp`。

```text
Use case: style-transfer. One full-bleed SQUARE hero painting for the same fantasy card game. The supplied image is the edit target. Redesign the Oracle of the Drowned City into a distinctly Nordic star-seer. Keep this exact heroic low angle, upturned face on the left, sweep of his sleeve, one upturned hand on the right and one radiant falling star suspended just above the palm, the stone aqueduct in the flooded ruins, and the same dark blue and burnished gold oil-paint style.
Make him a mature Scandinavian man in his late forties, weathered fair face, strong cheekbones and a proud straight nose, quietly listening to the sky. Striking windswept long ash-blond hair silvered at the temples, a tight side braid with small old gold cuffs swept back in the sea wind. A full pale flaxen and silver beard tapering into a single short plait with a gold binding. Keep the broad SAPPHIRE BLUE SILK BLINDFOLD tied across both eyes with the ONE bright GOLD EIGHT-POINTED COMPASS STAR centered on the bridge of his nose, very legible and iconic. Rich lapis blue cloth robes with broad gold Nordic interlace edging. A dark grey fur mantle over one shoulder and a single round Norse knotwork brooch. He is a mystic astrologer with an air of prophecy and calm, no helmet, no weapons, no armor.
Preserve the single clear gesture and the dignity and light of the source painting. Hand anatomically natural, foreshortened, five fingers. Hints of a far northern fjord and a subtle veil of cold turquoise aurora behind the drowned arches of the city. Keep the sea very dark sapphire. Let pale warm starlight catch the planes of the face, fingertips, gold star emblem and hair, with deep ink blue shadows. Hero and gesture fill the whole frame. Strong silhouette immediately readable as a tiny card. Same rich classical fantasy oil on linen, confident directional brush marks, warm impasto accents, bold masses fading into shadow, no glossy CGI, no cartoon, no photographic realism, no glitter clutter. One square illustration only. No text, no runes, no border, no UI, no signature.
```

### 英雄头像

依次输入原版 `wayfarers.png` 右下格和新版立绘原画。

```text
Use case: identity-preserve. A single full-bleed SQUARE character headshot for the very small round and square avatars of a painterly fantasy card game. Image 1 is the old avatar to replace, use it only for the close portrait framing, solemn low camera angle, warm dramatic modeling and deep midnight blue painted background. Image 2 is the new hero and definitive identity. Paint a tight head-and-shoulders portrait of exactly the Nordic star-seer in image 2, looking up and slightly toward the RIGHT as in image 1. He has a mature Nordic face weathered by the northern sea, windswept ash-blond and silver hair, one side plait held with small gold cuffs, a full flaxen beard pulled through one small carved gold band at the tip. Reproduce his iconic dark lapis-blue silk blindfold faithfully across both eyes with the SINGLE bold gold EIGHT-POINTED COMPASS STAR centered above his nose as in image 2. Keep his silver-grey fur mantle, lapis-blue gold knotwork collar and one round gold knot brooch from image 2 visible at the bottom. His large head dominates, centered with the star inside the central part of the circle crop, hair almost brushing the top, tips of the shoulders cut off by the edges. Calm and commanding. Dynamic sweep of hair and trailing blue cloth to the left. The man's face and the gold star should read beautifully and instantly at 48 pixels.
No arms, hand, extra stars, objects or scenery. A plain near-black indigo oil painted ground, no aurora. Follow the original old master fantasy oil-on-linen style, a single soft light from above left picking up hair, weathered cheekbone and burnished gold with restrained sharp impasto. Deep painterly shadows, no airbrushed gloss, no CGI. One square painting filled to the edges, no circle mask, no frame, no grid, no labels, no text, no UI, no watermark.
```

### B77 星幕低垂

依次输入原版 `starfall.png` 右下格和新版立绘原画。

```text
Use case: identity-preserve. One SQUARE full-bleed spell illustration for a fantasy card game, "Curtain of Stars". Repaint image 1, the old spell card, with the very same Nordic astrologer shown in image 2 AND a new northern background. Preserve the mirrored pose and framing of image 1: his upturned head on the RIGHT in left-facing three-quarter profile, the sweep of one wide blue sleeve across the lower foreground, one natural open palm held to the LEFT, a rain of stars above. Image 2 is the definitive identity, costume and painting style reference. Reproduce his exact mature weatherbeaten Scandinavian face, silver-blond hair and side braid flying toward the right, his pale beard gathered through a small gold cuff, the saturated lapis silk blindfold over both eyes with ONE distinct gold eight-pointed star at the bridge of his nose, blue robe with gold Nordic knot border and grey fur mantle with a round knotwork brooch.
Redesign the background and the sky to give THIS spell its own striking identity: a vast, low-hanging curtain of luminous silvery shooting stars plunging diagonally from the upper left toward the flooded city below. Several distinct brilliant white-gold stars with long tapered painterly tails, descending like a veil at different heights including one just over his palm. Behind them a broad softly rippling TURQUOISE AURORA against inky midnight blue, snow-edged fjord peaks, a broken span of the old stone aqueduct and half-submerged steep-roofed northern halls with tiny amber windows reflected on the dark water at lower left. Make the shower of stars unmistakably the main event even at tiny size, casting a silver rim over face, hair and hand. Keep the stars separate from his face. Preserve ample dark shapes. Deep sapphire is dominant, aurora is a secondary accent. Strong diagonal rhythm. Use the SAME old-master oil on linen as these references, broad visible brushstrokes, opulent chiaroscuro and clear silhouettes. One natural upturned hand, five fingers. No second figure, no arm from the viewer, no letters, no UI, no frame, no logos or watermark. One square painting edge to edge.
```

## 第四十八个名字

故事模式采用内置 imagegen 绘制的十幅关卡背景、晨光结局和一张四人头像图集。场景以 16∶9 铺满画面，对白区的暗色渐变和字由游戏绘制。英雄对白使用现有卡图中的头像。

### 十关背景的共同提示词

每幅关卡插画使用这段美术说明和下面对应的场景描述。

```text
Use case: stylized-concept. A single breathtaking full-bleed cinematic landscape illustration, wide horizontal 16:9, for a chapter in the original high-fantasy game Prismfront. Museum-quality classical Romantic landscape painted in oils on linen, expressive confident broad brushwork in the shadows, crisp broken impasto on the lights, believable old stone, weathered brass, mysterious atmospheric depth, strong silhouette and poetic storytelling. Restrained chiaroscuro, luminous color contrast, jewel-like highlights. Hand painted, no game render, no anime. Keep the main focal point in the upper middle to center-right third of the frame, with clear readable masses and dark quieter foreground in the bottom quarter for later dialogue. Edge-to-edge art only. Absolutely no typography, signage, runes, writing, UI, labels, framing, watermark or signature. No large foreground characters.
```

### [灰路第九驿](../assets/story/bridge.webp)

```text
The Ninth Waystation. A rainy night in a deep indigo river gorge. An ancient wet arched stone bridge winds from the left towards a distant little timber tollhouse with steep shingled roof, one tiny glowing window. Center-right, the sole source of golden light is a magnificent large, suspended brass lantern like a cathedral housing a floating faceted amber prism, dangling by a heavy iron chain from a timber crane over the bridge parapet. Its light reflects like molten gold on the rain slick paving stones and illuminates the rain and a few tiny departing cloaked travelers against the storm. Turquoise mist, black rushing water far below. A hauntingly beautiful intimate view along the bridge towards that lamp, wind-torn pennant, a precarious refuge surrounded by darkness.
```

### [桥东绞盘](../assets/story/kite.webp)

```text
Beneath the winch of a rain-swept river bridge in a mountain gorge. A magical ivory origami crane with spread wings, traced in delicate lines of golden stars, pulls a taut red thread through the rain. It is the bright central subject in mid-flight, banked towards the right, with a torn paper wingtip. To the right stand the great toothed wheels and dripping iron chain of a wooden winch; a glint of broken silver caught between the teeth. Black timbers frame a view along the rain-wet stone bridge and ravine into blue stormlight. Strong contrast between the luminous small white bird caught in a shaft of warm lantern light and the vast dark machinery. Intimate, kinetic, wet and dangerous, deep Prussian blue and burnished umber.
```

### [榕桥渡口](../assets/story/ferry.webp)

```text
A runaway lantern convoy at the forest ferry. On a rough muddy causeway across marshes, a heavy horse-drawn medieval oak wagon lurches to the right, empty ornate brass lantern sockets lashed in rows onto its bed, its wet crimson tarpaulin flying away in the wind. Deep parallel wheel ruts glisten. A weathered rope ferry moored ahead under a colossal banyan tree, rusty mooring chains, distant misty green mountains, a few ember-red leaves. A shaft of cold peach morning sun breaks after the storm and catches the wheel rims, mane of the two driving horses and a burst of flying mud. Great urgency, sweeping diagonal, warm copper and misty jade.
```

### [苔谷山口](../assets/story/pass.webp)

```text
An ambush on a winding mountain path cut through jade moss and dark rock. A lone austere, pale-cloaked imperial magistrate with a staff stands in the distance barring the narrow leftward road, a pair of white streamers hang from a broken stone arch decorated with a diamond motif. A thin scarlet scarf trails from the black pine above. In the foreground at right a fallen apothecary's wicker basket, a spilled profusion of luminous wild herbs, copper flasks and one white foxglove. Slanting warm late-afternoon sunlight through ragged mountain pines, long shadows, billowing valley fog. An intimate narrative landscape of sudden danger. No visible faces or text.
```

### [翠冠林界](../assets/story/grove.webp)

```text
The long march through a giant thorn forest at golden hour. A gentle giant mossback river tortoise with a broad, knobbly old shell, a wooden pack saddle with small brass lamp cases, bound luggage, healing herbs and bedrolls lashed to its back, crosses a bright sunlit patch on a woodland path, seen in side profile in the middle distance. Flanked by huge arching black thorn vines with a few intense pink wild roses. An immense cathedral canopy of dark emerald leaves and shafts of warm dusty honey sunlight. The road beyond climbs towards a distant verdigris watchtower over the treetops. Quiet tenderness, wounded yet resilient. No human figures.
```

### [林海引光塔](../assets/story/storm.webp)

```text
The storm observatory at the far edge of an ancient forest. A verdigris open-crowned watchtower with massive tilted brass astronomical rings has been overtaken by twisting roots, moss, and living vines. Storm clouds over forested hills are torn apart by one jagged violet-white bolt of lightning striking the tower. Radiant emerald saplings begin to grow up the cracked stone stairs from the shadowed foreground toward the tower, each shaped like a delicate branching antler. The light is reflected in puddles. Dusk, deep blue storm clouds, acidic yellow-green highlights, mysterious and wild. No people.
```

### [霜泉镜湖](../assets/story/mirror.webp)

```text
An ice-bound mountain lake inside a giant cavern. A narrow moonlit path across glossy, fractured blue ice leads to the solitary monumental antique bronze timepiece suspended inside a broken circular stone arch. The great clock is a brass orrery with fine gilded rings and a monumental swinging pendulum, blank without any numbers; an uncanny perfect upside-down reflection of the arch and hanging clock lies just below on the ice. Two waterfalls frozen in midair, huge faceted ice formations catching wan pearly cyan and lavender light. Beautifully still, magical and solemn, deep blues and silver with one sharp point of golden light. Absolutely no people, numbers or symbols.
```

### [烬原外关](../assets/story/gate.webp)

```text
The wolf pack and the outer gate at the border of the Ember Steppe. In the center-right mid-distance a formidable fortress of dark prismatic basalt and red sandstone, its mighty bronze gate sealed with a white diamond motif, frayed white pennants, a thin bright seam of white fire shining through cracks in the doorway. Thin cascades descend down a canyon cliff. Three wolves seen from behind including two cubs on a rocky ledge on the left survey the gate. A sea of scarlet and russet grass, horizontal gusts blowing seeds and embers towards the fortress, hot light on the edges of the clouds, an enormous pale moon just rising in the copper-red twilight. Poised on the brink of a charge.
```

### [谐光沉城](../assets/story/eclipse.webp)

```text
The Sunken City under a blood moon. A majestic ancient capital of gilded domes and impossibly tall broken marble spires sinks into a dark chasm. Plunging view across the city. An impossibly thin crumbling causeway of fractured black stone arcs up from the dark lower left towards a mighty, dangerously leaning bell tower in the mid-distance. At its summit a colossal cracked bronze bell stirs inside an open stone belfry. The eclipsed moon is a deep oxblood disc with a thin orange corona in a violet storm-filled sky. A single tiny crimson-cloaked mounted rider moving against the wind on the causeway conveys scale. Ghostly river mist rises through the ruined city. Dramatic, heart-stopping height, haunting stillness before the last toll.
```

### [沉城旧圣坛](../assets/story/altar.webp)

```text
Interior of the original imperial sanctuary deep below the drowned capital. A vast, sombre ruined rotunda of cracked cream marble columns, flooded floor with still mirror-like pools leading to a raised round platform. An ancient enormous upright bronze ring hangs over the altar, studded with eight glittering suspended diamond-shaped shards of amber light and one conspicuous empty socket. Rays of red, green and blue converge on a blinding point of white light in its center, sending a narrow vertical shaft up through the shattered dome. A tiny solitary white-robed keeper seen from behind with his hand raised on the steps. Monumental and sacred, delicate golden arcs reflected in black water, terrifying beauty. No numbers, no diagram, no lettering.
```

再以原画为底图，调整最后一枚灯芯的位置。

```text
Make one precise edit to this existing, beautiful landscape painting. Preserve the EXACT aspect ratio, composition, ruined circular sanctuary, brass ring, ALL SEVEN existing golden diamond lights and the one empty round socket at 3 o'clock, all the light beams, water surface, and the white-clad monk. ADD ONLY ONE NEW SMALL GOLDEN DIAMOND CRYSTAL, like those on the ring but half their size, floating directly above the single outstretched hand of the tiny white-clad monk on the altar steps (near 55% of image width and 55% of image height). It is the eighth crystal, just about to fly from his hand up to the ring's empty socket. A warm golden glow on his white sleeve. Nothing else changes. No text, no numbers, no signatures.
```

### [晨光下的第九驿](../assets/story/dawn.webp)

以灰路第九驿的雨夜画面为底图，保留石桥、绞盘和桥灯的原位。

```text
Use case: lighting-weather. This is the closing chapter of the same fantasy story, on that same stone bridge at a beautiful spring dawn. Preserve the exact distinctive bridge, hanging golden prism lantern, timber crane, mountain landscape and shingled tollhouse from this painting. Keep the same wide 16:9 composition and confident classical oil-on-linen brushwork. The danger has passed, rain is over, apricot sunrise breaks through clouds, sunlit emerald vegetation on the valley slopes, a little mist still rising from the turquoise river, lingering golden reflections on the drying stone paving, a new ruby banner on the crane. A handful of tiny travelers from both directions, a pack donkey, a woman and her little daughter in an ochre cloak standing together by the tollhouse, suggesting that the route has reopened. A warm, peaceful and hopeful ending. Beautiful and understated. No new buildings. Absolutely no letters, signs, text, logos, UI or watermark.
```

### [灰路上的四个人](../assets/story-cast.webp)

左上为阿穗，右上为谷雨，左下为收灯人，右下为守坛人。

```text
Use case: stylized-concept. ONE square full-bleed FOUR-PORTRAIT art atlas for the dialogue portraits of a serious high fantasy card game. EXACT 2 by 2 grid of separate square head and shoulder paintings touching at the exact 50% center lines. No gutters, no borders, no frame, no letters, no UI, absolutely no writing, no signatures. Museum-quality classical portraiture painted in oils on linen, dramatic old master chiaroscuro. Subdued jewel tones, midnight teal backgrounds and warm amber lantern glow from upper left on faces. Intimate natural realistic expressions, strong compact silhouettes, full centered faces readable small, loose brushwork and tactile impasto highlights. Each portrait faces slightly RIGHT and shows head and upper shoulders. Make all four visually distinct original fictional people.
UPPER LEFT: Ah Sui, brave young East Asian innkeeper's daughter about 10 years old in a thick saffron yellow hooded rain cloak buttoned up to chin, wet black bangs peeking out beneath the hood, wide worried dark eyes, slightly furrowed brows.
UPPER RIGHT: Gu Yu, her mother, a rugged East Asian woman of about 37 years, kind crinkled eyes, deep brick-red shawl over dark blue high-collared dress, black hair wound in a messy bun held with a plain silver hairpin.
LOWER LEFT: weatherbeaten older male toll collector wearing the broad brim of a battered wet leather hat, curly grey moustache, slate-blue wool rain cape. Looking up skeptically.
LOWER RIGHT: the altar keeper, a pale gaunt young adult human man, tired compassionate dark eyes, short black curls partially hidden, ivory cowl of a medieval monastic order with a brass diamond clasp at the neck, haunted and gentle, cold grey background.
```
