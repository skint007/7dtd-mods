# More Paints

Adds 20 paint textures to the paint brush, in the vanilla Wood, Metal and Wall Coverings groups.

| Wood | Metal | Tile and stone |
| --- | --- | --- |
| Maple Planks (light) | Brushed Aluminum | White Subway Tile |
| Walnut Planks (dark) | Copper Sheet | Checkerboard Tile |
| Espresso Stained Planks (near black) | Verdigris Copper | White Marble |
| Mahogany Paneling (red-brown) | Brushed Brass | Slate Tile |
| Whitewashed Shiplap | Galvanized Steel | |
| Knotty Pine Paneling | Gunmetal Steel | |
| Oak Parquet | Weathering Steel (Corten) | |
| Weathered Cedar Boards | Safety Yellow Steel | |

Each texture spans 2 x 2 blocks before it repeats, like the larger vanilla textures, and has its own normal
map and metallic/roughness map, so metals shine and grooves catch the light. Paints cost the same as vanilla
paints.

## How it works

The game keeps all block textures in one set of texture arrays. When the game loads them, the mod builds
larger copies that hold the vanilla textures plus its own, compressed to the same formats, and frees the
originals, so it uses about as much video memory as 80 extra vanilla texture slices. It builds them at the
texture quality you play at and rebuilds them when the setting changes. Loading the textures adds about 3 seconds
to world load.

The paints themselves are plain `painting.xml` entries: paint ids 200 to 219, texture ids 1000 to 1019.
Another mod that uses the same ids will clash; the mod logs a warning for a texture id that is already taken.

## Status

Built for game v3.5. Tested in a v3.5 single-player game: all 20 textures draw on painted blocks, line up across blocks, and are lit by their normal maps. Building them adds about 3 seconds to world load. The mod also loads cleanly on a dedicated server. Not yet tried: the paint brush menu, changing texture quality in-game, and multiplayer.

## Installation

Install on the **server and every client**. EAC must be disabled.

Copy the `more-paints` folder into `<game>/Mods/`. A client without the mod gets the paint names from the
server but draws painted faces with the wrong texture.

If you remove the mod, blocks painted with its paints go back to their normal texture and the log notes the
missing paint ids.

## Building

The DLL needs the .NET SDK and a 7 Days to Die install with its bundled `0_TFP_Harmony` mod:

```sh
./build.sh "/path/to/7 Days To Die"
```

The textures are made by `Harmony/Art/build_textures.py` (Python 3 with numpy and pillow) from the surface
photos in `Harmony/Art/sources`, which were generated with an image model from the prompts in
`Harmony/Art/prompts.tsv`. The script lays out the boards, parquet and tiles on a grid that lines up across
blocks, makes the rest repeat without seams, derives the normal and surface maps, and writes `Textures/` and
`Textures/textures.xml`. The release zip leaves the `Harmony` folder out.

To add a texture, add a row to `TEXTURES` in the script, run it, and add a matching `<paint>` to
`Config/painting.xml` and a name to `Config/Localization.csv`.
