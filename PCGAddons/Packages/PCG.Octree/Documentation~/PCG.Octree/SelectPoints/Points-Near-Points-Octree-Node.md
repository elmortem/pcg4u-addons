# Points Near Points Octree

Split `Points` into two outputs. `NearPoints` contains each point that has a neighbor within the search distance. `Results` contains the rest. The test uses all three coordinates, including height.

## Distance and coincidences

`Radius` must be finite and non-negative. The distance includes the boundary. With `Radius = 2`, a point two units above a neighbor goes to `NearPoints`. At 2.01 units it goes to `Results`.

`DistanceMode` determines the search distance.

- `Radius` uses the supplied radius. New nodes use this mode.
- `LegacyDiameter` uses twice the supplied radius. Upgrading a graph created before Octree format 2 selects this mode and `IgnoreEqualPosition`.

With `UseScale` enabled, the distance is multiplied by the absolute scale of the point in `Points`. The neighbor's scale has no effect. A zero radius or zero scale permits matches only at identical coordinates.

`Coincident` controls matches at identical coordinates.

| Option | Behavior |
| --- | --- |
| `ExcludeSameRow` (default) | Skip only the same row of the same input element. If the same output feeds both ports, different rows at one position still match. |
| `IgnoreEqualPosition` | Skip every point at the same coordinates. |
| `Include` | Count all matches, even the original row. |

## Input order and outputs

All elements of `OtherPoints` form a fixed set of neighbors. With an empty `OtherPoints` port and `RemoveThemselves` disabled, every input row goes to `Results` and `NearPoints` is an empty cloud.

Enable `RemoveThemselves` to also test each point against earlier rows accepted into `Results`. Processing follows edge, element and row order across the entire input. Rejected rows never suppress subsequent points. For self-pruning only, leave `OtherPoints` empty.

In `Radius` mode each input cloud produces a corresponding cloud on each output. Both keep row order, attribute columns, tags and data attributes, including when one side has no rows. `LegacyDiameter` retains the previous layout of one merged cloud per output, with data attributes and tags from the first input element.

## Bounds and preview

`WorldCenter` and `WorldSize` define the initial search cube. The size must be finite and positive. The cube expands automatically to cover input positions. Points outside the initial cube still participate.

Toggle **Show Results** to switch between accepted and nearby points. The preview draws the search cube, selected points and effective search spheres for up to the first 64 selected points.
