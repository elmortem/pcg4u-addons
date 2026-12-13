# Partition Spatial Cells

Use **Spatial → Partition Spatial Cells** to assign each point to one world cell. Connect **Points** to one or more point clouds. Set **Origin** to the lower left corner of cell (0, 0). Set **Cell Size** to the width and length in metres.

1. Set **Cell Size** to (512, 512). With an origin of zero, positions at X = −0.01, 0, 511.999 and 512 go to cells −1, 0, 0 and 1.
2. Set **Layer Selectors** to `@Data.region,layer` to separate groups at the same location. Each selection must exist. Keep `cellX` and `cellZ` free for the cell coordinates.
3. Select **Point Bounds** to use `boundsCenter`, `boundsExtents`, rotation and scale. **Margin** expands the footprint along both world axes.
4. In **Owners**, read `@Data.cellX` and `@Data.cellZ`. Each source keeps its own groups. The order is Z, X, then layer values. Each group keeps the original row order.
5. In **Links**, find the requested `cellX` and `cellZ`. Each `ownerElement` and `ownerRow` identifies a zero-based row in **Owners**. Load that row once, even if several cells need it.
6. Put **Excess** in a separate large-object layer. A point with more than **Max Links Per Point** dependencies has no owner or link in the other outputs.

Set **Preview Cell** to show owners and incoming links. Switch the preview to see excess points. Check the table with **Tools → PCG → Data Inspector**.
