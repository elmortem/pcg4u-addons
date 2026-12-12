# Duplicate Cross-Sections

Connect a spline set. Set Extrude Vector to the direction and total displacement of the stack. An optional float3 Vector Attribute overrides this vector on each source spline.

Use `G,F*,R` for a first section, repeating middle sections and an end section. The size of each symbol determines the section height. The node places each copy at the start of its section. Input splines, curves and embedded data remain unchanged.

Use `sourceSplineIndex`, `symbol`, `floorIndex`, `floorHeight`, `floorOffset`, `isFirst` and `isFinal` to select or process the copies. The Incomplete output contains source splines with unfilled stacks.
