# Spline To Segment

Connect a spline set. Each pair of adjacent knots gives one straight segment. A closed spline also has a segment from its last knot to the first. The node skips zero-length pairs.

The output points have the midpoint, the local X axis along the chord and local bounds from the chord length, Height and Depth. The output keeps source attributes. Use `segmentIndex`, `prevSegment`, `nextSegment`, `angleStart`, `angleEnd`, `tangentStart`, `tangentEnd` and `clockwise` to select corners. An open end has a neighbor index of -1.

Connect Results to **Subdivide Segment**. Select X as the local length axis. To follow the curve between knots, use [Subdivide Spline](Subdivide-Spline-Node.md).
