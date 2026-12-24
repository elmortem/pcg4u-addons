# SplineCorridorRegionNode

Builds a unified polygon corridor around open and closed splines.
The width can be constant or can change along each spline.

## Inputs

### Splines

Centerline splines of the corridor.

### Width

Full corridor width in world units. The node uses this value when Use Width Channel is off or when a spline has no `pcg.width` channel.

### Use Width Channel

Use the embedded `pcg.width` channel of each spline. The channel gives the full width at each point. The border stays at half of this width from the centerline. This option is off by default.

### Max Segment Length

Maximum distance between contour samples. Set a smaller value if the width changes quickly.

## Variables

### Join

Corner join style: Round, Miter or Square.

### Cap

End style of an open spline: Butt, Square or Round.

## Outputs

### Result

The unified corridor regions.
