# pcg4u-addons
PCG4U Addons

## Start in Unity

Use **Tools → PCG → First Scene** for the [woodland lesson](PCGAddons/Assets/Plugins/PCG4U/Documentation/FirstScene.md). It comes with PCG4U 2.1.0 and works without add-ons.

For an Asset Store project, follow [Install or update add-ons](PCGAddons/Assets/Plugins/PCG4U/Documentation/Addons.md). Use **Tools → PCG → Extras...** to install add-ons from Git. The **PCGAddons** project already contains embedded packages. Keep those packages in place when you work on the examples.

To study the HDRP examples, open the **PCGAddons** project with Unity 2022.3.62f2. Select a scene under **Tools → PCG → Examples** and press **Generate**. The sample scenes and the model graphs live in this repository, separately from the package code.

- [Oxbow](PCGAddons/Docs/notes/oxbow/README.md) uses current and abandoned channels, rock hardness and runoff to cut a river into one Terrain. Compare the bare surface before adding trees or rock prefabs.
- [Spline Road](PCGAddons/Docs/notes/spline-road/README.md) tiles a road mesh along an editable spline.
- [Mill Crossing and Pine Inlet](PCGAddons/Docs/notes/river-valley/README.md) let you inspect a river, a mill and a settlement.
- [Wetland plants](PCGAddons/Docs/notes/river-valley/Wetland.md) show how to adjust three plants and use one material per mesh.
- [Meridian](PCGAddons/Docs/notes/meridian/README.md) lets you edit the city boundary, building models and traffic. [Street Network](PCGAddons/Docs/notes/meridian/Street-Network.md) explains how to draw streets and subdivide lots.

The sample project contains PCG4U 2.1.0, Terrain 0.3.1, Geometry Terrain 0.1.4, BRG and Octree 0.2.1, and MCP 0.1.0. The other add-ons use 0.2.2. The project reads MCP from a local path. Keep the `pcg4u-mcp` repository in the same parent folder as `pcg4u-addons`. The [installation guide](PCGAddons/Assets/Plugins/PCG4U/Documentation/Addons.md) covers dependencies.

## Splines

```
https://github.com/elmortem/pcg4u-addons.git?path=PCGAddons/Packages/PCG.Splines
```

## SpriteShapes

```
https://github.com/elmortem/pcg4u-addons.git?path=PCGAddons/Packages/PCG.SpriteShapes
```

## Mazes

```
https://github.com/elmortem/pcg4u-addons.git?path=PCGAddons/Packages/PCG.Mazes
```

## Octree

```
https://github.com/elmortem/pcg4u-addons.git?path=PCGAddons/Packages/PCG.Octree
```

## BRG

```
https://github.com/elmortem/pcg4u-addons.git?path=PCGAddons/Packages/PCG.BRG
```
