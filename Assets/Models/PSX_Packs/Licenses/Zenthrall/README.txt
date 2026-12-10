PSX CITY PACK - FREE SAMPLE
Creator: Zenthrall Games
========================================================================

15 assets from the full 889-asset pack, in the same formats and quality.

GLB (11)
  PSX_Commercial_PizzaRestaurant  complete 2-storey pizzeria: storefront, interior-glass, canopy, blade sign, ghost-sign wall ad
  PSX_KitPrefab_SidingHouse       2-storey gabled house assembled from the modular kit (merged prefab)
  PSX_Valve_Gate_M                medium gate valve; the handwheel is a separate child node on its stem pivot; PORT_A / PORT_B snap nodes
  PSX_Pipe_S_Elbow90_Copper       small 90-degree elbow in oxidised copper; PORT_A / PORT_B snap nodes
  PSX_Prop_StopSign_StreetNames   stop sign with MAIN ST / ELM ST street-name blades
  PSX_Prop_Streetlight_CobraHead  9 m cobra-head streetlight
  PSX_Prop_FireHydrant            fire hydrant
  PSX_Street_Road_Straight        8 x 8 m road tile, surface at -0.15 m
  PSX_Street_Sidewalk_Straight    8 x 3 m sidewalk tile with curb
  PSX_Prop_Dumpster               commercial dumpster, one lid open, bags inside
  PSX_Debris_TrashBag_Full        full black trash bag

MODULAR BUILDING KIT (glTF, 4 pieces from the BrickBrown style set)
  PSX_Kit_BrickBrown_Wall_2m_3m    plain brick wall module, 2 m wide, 3 m storey
  PSX_Kit_BrickBrown_Window_2m_3m  window wall module (limestone sill/lintel, double-hung window)
  PSX_Kit_BrickBrown_Corner_3m     0.3 x 0.3 m corner post for a 3 m storey
  PSX_Kit_BrickBrown_Parapet_2m    1 m parapet with coping, 2 m wide
  Kit pieces snap on a grid: origin at the bottom-left of the outer face, the piece runs +X,
  thickness 0.3 m goes +Y (into the building), outer face looks -Y. A wall side is
  0.3 + n x module + 0.3 m long: corner posts sit at the corners, walls run between them.
  The parapet goes on top of the last storey (z = 3 here).

FOLDERS
  GLB/       one .glb per asset, textures embedded
  GLTF/      one .gltf + .bin per kit piece, textures referenced from ../TEXTURES/
             (keep GLTF and TEXTURES side by side)
  BLEND/     PSX_City_Pack_FREE_SAMPLE.blend (Blender 5.2, every asset in its own collection,
             textures packed)
  TEXTURES/  the 42 textures these assets use, all 512 x 512 PNG
  PREVIEW/   sample_preview.jpg

IMPORTING
  * Scale is real-world metres (1 unit = 1 m). Fronts face -Y in Blender (-Z in glTF / Godot).
  * Origins: buildings at the centre of the footprint on the ground; props at the centre of their
    base on the sidewalk (z = 0); road tiles have their surface at -0.15 (15 cm curb); pipes and
    valves at port A on the pipe axis.
  * Textures are meant for nearest-neighbour (point) filtering. The GLB/glTF samplers are already
    set to NEAREST; set point filtering by hand in engines that ignore that.
  * Gate valve: the handwheel is a separate child node (PSX_Valve_Gate_M_Wheel) with its origin on
    the stem; its glTF extras hold rotation_axis. PORT_* child nodes mark the pipe connection points.
  * Godot: drop the GLB / glTF files in. They are standard glTF 2.0 and were built for Godot 4.5,
    but they have NOT been tested in Godot.
  * Blender: open the .blend, or File > Import > glTF 2.0.
  * Unity: Unity does not import glTF on its own - it needs a glTF importer package such as glTFast.
    Not tested.

FULL PACK
  PSX City Pack - 889 assets: 24 complete buildings, a 632-piece modular building kit, street kit
  and props, debris and trash, and an industrial pipes & valves kit.
  Full pack: <add the itch.io page link here>
  Creator page: https://zenthrall.itch.io/

LICENSE
  LICENSE.txt is the standard Zenthrall Games asset license; it applies to free packs too.
  Use in personal and commercial games is allowed; redistributing the asset files themselves
  is not. Attribution is appreciated but not required. See CREDITS_AND_LICENSES.txt for the
  texture sources.
