# Check Route Envelope

Use this node to test a vehicle or pedestrian path before you place objects.
Supply all positions and lengths in one coordinate system.

## Check one or more paths

1. Connect one or more spline sets to `Routes`. Each spline must have at least two knots.
2. Connect the bounding boxes from Point Bounds to `Obstacles`. Leave this port free to check only the route geometry.
3. Set `Size` to width, height and length. Local +Z follows the 3D tangent. The box has no bank.
4. Set `Pivot` to the offset from the spline to the center of the box in local coordinates.
5. Add `Margin` on each side of the box. Contact with the outer face blocks the path.
6. Keep `RequiredExits` at zero. `Valid` is true if all paths pass. This mode does not use vertex IDs.

For a truck with the reference point on the road, try `Size = (2, 3, 8)` and `Pivot = (0, 1.5, 1)`.
The front projects five units past the reference point. The rear projects three units behind it.
Use `Margin = (0.2, 0.1, 0.2)` for extra space.
A horizontal beam with a lower face at 3.1 units above the road blocks this truck.

Each obstacle needs a Float3 `boundsExtents` column. These values are half the box dimensions.
The optional Float3 columns `boundsCenter` and `scale3` default to zero and one respectively.
The node applies the point scale, axis scales and rotation to the local bounds.

## Check a directed network

1. Put integer vertex IDs in the columns that `StartKey` and `EndKey` select.
   The defaults are `startJunction` and `endJunction`. Assign unique IDs to any unassigned endpoints first.
2. Add a Bool `isExit` column. Set it to true on an edge that ends at an exit.
3. Set `JoinTolerance` to the maximum 3D distance between any two endpoints with the same ID.
   The node rejects conflicting coordinates. Crossings with different IDs stay separate.
4. Set `OriginId` and a positive `RequiredExits`. The search follows clear edges in spline order.
   Each reachable exit ID counts once. An empty network fails.

For example, connect two routes from vertex 1 to exit 2, then one route from 2 to exit 3.
With origin 1 and two required exits, the last edge must pass. Only one of the first two must pass.

## Accuracy

`MaxStep` limits arc length per interval. `MaxTurnDeg` limits the change of orientation in degrees.
The node tests both ends of each interval and the middle pose.
It bounds translation with the Bézier control points and rotation with the tangent directions and the longest overhang.
It also checks the rotation at a sharp corner and the last joint of a closed spline.

The node divides uncertain intervals until it can prove clearance or find a contact.
If uncertainty remains at `Precision`, reduce this distance and try again.
The depth limit is 28 subdivisions. The work limit is 262144 intervals per route.
The node blocks unresolved paths, including paths with an undefined horizontal direction.

Set `MaxGrade` to the maximum absolute rise divided by horizontal run. Use 0.1 for a 10 percent grade.
Set `MinRadius` to the minimum bend radius in the XZ plane. A sharp horizontal corner has zero radius.
Zero disables the corresponding limit.

## Outputs

- `Clear` and `Blocked` keep the input splines and their attribute rows.
- `Contacts` has one critical box per blocked route. Each point stores the center, orientation and half dimensions.
- `Reachability` has one row per route. Open it in Data Inspector.
- `Valid` reports the result for all routes together.

The contact cloud and the table share these columns.

| Column | Meaning |
|---|---|
| `routeIndex` | Zero-based index across all input sets in connection and element order. |
| `reason` | `Clear`, `Contact`, `Grade`, `Radius` or `Unresolved`. |
| `arc` | Approximate distance along the route to the critical pose. |
| `obstacleIndex` | Zero-based obstacle index at that pose, or −1 if no obstacle applies. |
| `clearance` | Minimum signed separation along the tested box axes at sampled poses. Negative values indicate overlap. With no obstacle the value is the largest finite float. |

The table also shows `clear`, `start`, `end`, `isExit`, `fromOrigin`, `reachable`, `reachableExits` and `deadEnd`.
In network mode, `fromOrigin` refers to the start vertex and `reachable` to the end vertex.
An alternate path can reach the end of a blocked edge.
The preview shows clear paths in green, blocked paths and critical boxes in red, and dead ends in yellow.
