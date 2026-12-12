# Subdivide Spline

Connect a spline set. Configure the symbols and sizes as for [Subdivide Segment](Subdivide-Segment-Node.md). Axis selects the local module axis along a chord.

The solver uses straight chords with endpoints on the curve. It starts a new pattern at a knot when the turn exceeds Corner Angle. Set this angle to 180 degrees to keep one pattern. A closed spline starts at knot zero. Placement Tolerance controls the length error of a chord. The solver adjusts the available length if the first pass cannot fit the full pattern.

Results contains the same placement attributes as Subdivide Segment. The node adds `splineIndex`, `segmentIndex`, `splineDistance` and `splineT`. Incomplete contains source splines with gaps. Rules supplies optional mappings for **Game Objects By Attribute**.
