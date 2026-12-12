# PCG Grammar

Use the Grammar nodes to arrange modules along a length. A module has a symbol, a nominal size and an optional prefab. You can use the output points without prefabs.

1. Add [Print Grammar](PCG.Grammar/Grammar/Print-Grammar-Node.md). Enter `P,[A,P]*`.
2. Add [Subdivide Segment](PCG.Grammar/Grammar/Subdivide-Segment-Node.md). Connect points with bounds. Select the local length axis.
3. Set Grammar to the same text. In Modules, set P to 1 unit and A to 2 units. Select Scalable for A.
4. Use an 8-unit segment. The result is P A P A P. The three P modules use 3 units. The two A modules each use 2.5 units.

To share dimensions and prefab assignments, create a **PCG / Grammar / Module Set** asset. Assign this asset to Module Set on each node.

## Spline operations

The package uses PCG Splines. Use [Spline To Segment](PCG.Grammar/Grammar/Spline-To-Segment-Node.md) for straight edges between knots, [Subdivide Spline](PCG.Grammar/Grammar/Subdivide-Spline-Node.md) for chords along a curve and [Duplicate Cross-Sections](PCG.Grammar/Grammar/Duplicate-Cross-Sections-Node.md) for a stack of contours.

## Editable example

The PCGAddons project includes `Assets/Examples/Grammar/GrammarFence.asset`. Open this subgraph to edit the contour, board profile, rails, gate, posts or material assignments. The example references four materials under `Assets/Examples/CityForest/Materials`. Its shape is generated entirely by graph nodes.

| Variable | Default | What changes |
|---|---|---|
| Dimensions | 8.8 × 5.2 | Overall size of the closed contour in meters |
| Rotation | 0 | Yaw in degrees |
| Finish | BuildingLowSide | Side material |
| Caps | BuildingLowTop | Front and back face material |
| Straps | BuildingTallTop | Straps, latch plate and window rims |
| Accents | RoadMarking | Ring, stud and rivets |

**Cut Profile** cuts three openings through the gate. Change the outlines to change their shape. Each outline also supplies the profile for its rim. Two **Set Geometry Surface** nodes assign the hardware to different material slots. Connect **Straps** to **Panel Edge Material** and **Accents** to **Panel Top Material** on **Geometry Output**.

The contour reserves 0.2 m on either side of each corner. Select Grammar tests the boolean `frontage` edge attribute. Subdivide Segment uses `A*` for ordinary edges and `<[A16,G,A*],[G,A*],A*>` for the front. A is a scalable 0.225 m module and G is a fixed 1.2 m gate. At the default size the front has 16 boards on each side of the gate. Increasing Dimensions adds boards after the gate. The rule switches to a gate-first layout on shorter edges and omits the gate below 1.2 m of usable length.

Points By Attribute separates the gate by `symbol`. The graph assembles the profiles and rails before copying them onto points. Geometry Output uses Data Only. Use the **Model** output for instancing, **Geometry** for mesh edits, **Modules** and **Gate** for anchors, and **Incomplete** for unfilled segments. For very small contours also inspect Incomplete on Region Edges To Segments for lost edges.

## Contours and cross-sections

Start with [Lot Footprint](PCG.Grammar/Grammar/Lot-Footprint-Node.md). Connect its Regions to [Region Edges To Segments](PCG.Grammar/Grammar/Region-Edges-To-Segments-Node.md) and [Roof Mesh](PCG.Grammar/Grammar/Roof-Mesh-Node.md). Use Corners for an attachment at every turn and Results for the remaining usable lengths.

For a different pattern per edge, connect Results to [Select Grammar](PCG.Grammar/Grammar/Select-Grammar-Node.md), then connect its Results to Subdivide Segment. Add alternatives in Grammars and select them by index. For multiple rows across the same segment, connect the original segments to [Assign Definition](PCG.Grammar/Grammar/Assign-Definition-Node.md).

Connect module points to [Spawn Modules](PCG.Grammar/Grammar/Spawn-Modules-Node.md) for prefabs. For editable meshes, split the points by the integer `symbol` attribute and connect each group to Attach Geometry. Merge the meshes before Geometry Output. Keep Data Only enabled inside a model subgraph.

## Syntax

| Text | Operation |
|---|---|
| `A,B` | Put A before B. |
| `[A,B]3` | Repeat the sequence three times. |
| `A*` | Repeat A zero or more times. |
| `A+` | Repeat A one or more times. |
| `<A,B>` | Use the first alternative that fits. |
| `{A:2,B:1}` | Select one fitting alternative by weight. |
| `{[A,P]:2,[B,P]:1}*` | Select a new sequence for each repetition. |

A name starts with an ASCII letter or underscore. Digits are permitted after the first character. A single letter followed by digits is a count. For example, `A3` means `[A]3`. Use `A_3` for a module name. Use `[Window]3` to repeat Window. The name `Window3` identifies a different module.

A repetition cannot run indefinitely with a minimum length of zero. The parser rejects more than 128 nested groups. The module limit applies to each segment. A segment above the limit produces a diagnostic and no partial output.
