# Lot Footprint

**Category** Grammar

Select a mode for the footprint. All positions are XZ coordinates in graph space.

| Mode | Operation |
|---|---|
| Inset Lot | Apply Setback inside each lot. Preserve holes and output each remaining part. |
| Clip Outline | Center the outline on the lot bounds and intersect it with the inset lot. |
| Outline | Build a standalone region at Plane Y. |

Edit the outline as ordered vertices with no crossing edges. Omit the closing point. Use Scale and Offset to size and place it. A recess or an extension is part of this contour. Local negative Z faces the front. If Roads are connected, the Lot Frontage solver supplies the direction. Rotation provides the fallback yaw in degrees.

Regions carries the parcel attributes and `sourceLot`. Read `frontage` and `gable` on the edges with [Region Edges To Segments](Region-Edges-To-Segments-Node.md). Gable Edges uses indices in the final ring. Check the indices after changing the shape or Setback. Clipping and offsets rebuild edges, so arbitrary source edge attributes do not transfer through those operations. **Incomplete** lists parcels that lost all their usable area.
