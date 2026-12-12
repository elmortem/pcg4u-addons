# Region Edges To Segments

**Category** Grammar

Connect Regions from PCG Polygons or [Lot Footprint](Lot-Footprint-Node.md). Each edge runs along local X. Offset is the height above the source plane. Height and Depth define the local Y and Z sizes.

Set Corner Clearance to half the width of a corner module. Select Miter to reserve at least half the segment depth multiplied by the absolute tangent of half the local turn. A corner is emitted once, even when the ring repeats its first point. Include Holes emits the inner contours as separate rings.

- **Results** contains the trimmed segments. Connect to [Subdivide Segment](Subdivide-Segment-Node.md) or [Assign Definition](Assign-Definition-Node.md).
- **Corners** contains one point per vertex facing along the tangent bisector.
- **Incomplete** contains original segments where the end reservations consume the available length.

The outputs retain region and edge attributes. Read `regionIndex`, `ringIndex`, `isHole`, `edgeIndex`, `segmentIndex`, `prevSegment`, `nextSegment`, `clockwise`, `outward` and `clearanceStart` or `clearanceEnd`. Positive `turnStart` and `turnEnd` indicate convex turns relative to the filled region. The signed `bendStart` and `bendEnd` columns follow the traversal direction.
