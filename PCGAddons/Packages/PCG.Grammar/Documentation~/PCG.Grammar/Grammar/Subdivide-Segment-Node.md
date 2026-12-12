# Subdivide Segment

**Category** Grammar

Connect a point cloud to Segments. The length is twice the local half extent along Axis, multiplied by the absolute point scale on that axis. Default Length supplies a world length for points without bounds. Flip changes the order along the segment.

Set Grammar and Modules, or assign a Module Set. For a prefab, select Guess Size to use the renderer bounds. Padding adds to its nominal length. The point position compensates for the prefab pivot. Without Guess Size, enter Size, Height and Depth. Height supplies the X extent dimension when Y is the length axis.

The solver reserves space for the required suffix before it expands repetitions. Set Remainder to Proportional, Equal, First Only or Last Only to distribute extra length. Only scalable modules can stretch. Max Stretch produces a warning and keeps the layout. Alignment moves an incomplete layout to the start, center or end. Tolerance is the permitted error in world units.

Use an integer Seed Attribute to keep choices stable after a move or a reorder. If this attribute is absent, the position supplies the key. Seed controls weighted selection.

- **Results** has a point for each module. It includes source attributes and the columns `symbol` (zero-based definition index), `symbolHash`, `moduleIndex`, `isFirst`, `isFinal`, `size`, `moduleLength`, `stretch`, `scalable`, `debugColor`, `boundsCenter`, `boundsExtents` and `scale3`. Bounds are local. Apply scale once to get the final size.
- **Incomplete** has the original segments with gaps or invalid lengths. Accept Incomplete suppresses the gap warning.
- **Rules** supplies the prefab mapping. Connect it to Rules on **Game Objects By Attribute**, connect Results to Points, and set Selector to `symbol` with Exact matching. Leave Fallback empty to skip unassigned modules.

Use [Select Grammar](Select-Grammar-Node.md) to write an integer `grammarIndex` before this node. Populate Grammars with zero-based alternatives. An empty list disables selection. A negative or absent index uses Grammar. An invalid positive index reports a missing grammar and routes the source to Incomplete.

See [Grammar syntax](../../Grammar-Addon.md).
