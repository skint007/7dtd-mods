# Vanilla PiP Scopes

Picture-in-picture lenses for the vanilla 2x, 4x, and 8x scopes in 7 Days to Die v3.x.

The mod keeps the physical scope and the world around it visible at your configured field of view. Only the circular glass area is magnified. It replaces the vanilla full-screen black overlay with a generated lens vignette, glass highlight, and reticle, so it does not include or redistribute third-party models, textures, or shaders.

The lens is centered on the vanilla aim point. The v3.x scope prefabs use one combined mesh and do not expose a separate glass transform that a mod can follow safely.

## Status

Initial v3.x implementation. The code and XML compile and validate against the v3 dedicated-server files. Client-side visual testing is still required because the dedicated server does not include the playable client.

## Installation

1. Build the DLL or download a packaged release.
2. Copy the entire `vanilla-pip-scopes` folder into `<game>/Mods/`.
3. Launch the game with EAC disabled. The small Harmony patch uses the game's bundled `0_TFP_Harmony` loader to attach the PiP renderer to the local player.

The mod must be installed by each player who wants the PiP effect. A server install is optional. Players without the DLL keep the normal vanilla scope behavior. The mod does not change weapon damage, recipes, loot, or progression.

## Tuning

The three scope entries in `Config/item_modifiers.xml` expose these values:

- `PipMagnification`: lens magnification.
- `PipLensScale`: lens diameter as a fraction of screen height.
- `PipResolution`: square render texture size. Use `512` for better performance or `1024` for a sharper image.

The second camera renders only while aiming through a supported scope.
Vanilla scroll-wheel and controller zoom controls still adjust the 4x and 8x lenses.

On a remote server without this mod, the client uses the defaults listed above because the server owns the live item configuration. Custom XML tuning in a multiplayer game should be installed on the server as well.

## Building

Requires the .NET SDK and a 7 Days to Die v3.x installation:

```sh
./build.sh /path/to/7-days-to-die
```

The build reads game and Harmony assemblies from the supplied installation. It writes `VanillaPipScopes.dll` into this mod folder.
