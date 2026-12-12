# Assign Definition

**Category** Grammar

Use this node for multiple rows of modules running along one segment. Supply local X segments from Spline To Segment or Region Edges To Segments.

1. Create a **PCG / Grammar / Module Set** asset. Add module A with size 1 and enable Scalable.
2. Create a **Grammar Rule** asset. Set Grammar to `A*`. Select which segments receive the rule in Spawn On. Reverse turns the row so its first module starts at the opposite end.
3. Create a **Grammar Definition** asset. Assign the module set. Add two slots named S and T with width 1. Enable Scalable for S and assign the rule to it. Leave T fixed with no rule to reserve an empty row.
4. Set the definition's Grammar to `S,T`. With a total width of 4, S takes 3 units and T takes 1. The negative local Z side comes first.
5. Connect the definition and segments. Use **Slots** for oriented row bounds and **Results** for the individual modules. Connect **Modules** and Results to [Spawn Modules](Spawn-Modules-Node.md) for prefab bindings.

Width Attribute defaults to `pcg.width`. Spline To Segment samples the embedded channel at the center of each curve. A missing or zero value uses the definition's Width. Miter intersects shifted centerlines at the start and end turns. Crossing joins and invalid dimensions go to Incomplete.

Results carries `slotIndex`, `slotSymbol`, `slotHash`, `slotWidth`, and `lateralOffset` as well as the module columns. The section width changes the row layout. Module depth stays as authored.

Footprint projects each valid strip to XZ on the first segment's center plane. Vertical strips with no projected area are omitted. Use Union Regions to combine overlapping strips. Max Modules bounds the combined slot and module count per segment.
