# Roof Mesh

**Category** Grammar

Use Regions from PCG Polygons or [Lot Footprint](Lot-Footprint-Node.md). Enter an eave Height above the source plane, a Slope between 0 and 90 degrees, and a non-negative horizontal Overhang. Thickness is vertical. Set it to zero for a single surface. UV Scale controls texture repetitions per meter.

| Mode | Edge motion |
|---|---|
| Hip | Move the outer contour inward and expand holes at equal speed. |
| Gable Rectangle | Keep both short ends of a rectangle fixed. |
| Gable Edges | Keep the edges tagged with the named boolean attribute fixed. |

Fixed gable edges must be separated. For Gable Edges, offset the polygon first and mark the resulting edges. Set Overhang on this node to zero. Select Close Gables to fill the vertical end panels.

**Geometry** connects directly to Merge Geometry or Geometry Output. Each triangle has `regionIndex`, `edgeIndex` and `surface`. The side material covers the slopes. Cap covers closed ends, Interior covers the underside and Bevel covers rim walls. Overhang rebuilds edge indices.

**Eaves**, **Ridges** and **Joins** use local X between their `start` and `end` positions. The integer `arcRole` identifies eave (0), ridge (1), hip (2), valley (3) or gable (4). **Slots** emits one attachment per moving face patch with local Y normal to the slope, `slope` in degrees and surface `area`. The width is the mean of the parallel edge lengths. Check the available space before placing a wide detail on a narrowing patch.

Use simple rings, non-touching holes and consistent edge tags. The solver rejects intersecting edges, ambiguous wavefronts and incomplete area coverage.
