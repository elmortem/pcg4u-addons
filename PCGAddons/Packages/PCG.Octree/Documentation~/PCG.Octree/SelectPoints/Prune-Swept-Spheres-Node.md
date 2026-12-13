# Prune Swept Spheres

Use this node to keep moving objects apart. The test covers the entire straight path of each sphere in 3D. Objects can conflict even if they reach the crossing at different times.

## Setup

1. Connect the candidates to `Points`. Connect permanent obstacles to `Fixed` if necessary.
2. Set `RadiusSelector` to a positive Float in metres. Include the object scale and the maximum sideways deviation from the path. The node does not apply point scale again.
3. Set `EndSelector` to a Float3 in the same coordinates as the point. The node transforms both ends to world space. For static objects, leave the selector empty or set the end equal to the start. Each nonempty input must supply the selected radius and end.
4. Set `Clearance` to the minimum extra gap in metres. Use zero or a positive value. Exact contact at the minimum gap is permitted.
5. Optionally set `PrioritySelector` to an Int or Float on the candidates. Higher values take precedence. List ascending tie keys in `TieSelectors`, separated by commas. Use scalar or string selectors. String comparison is ordinal.

The node accepts all fixed obstacles first. It then checks candidates in priority order. Equal keys use input element order and then row order. Only accepted objects block other candidates.

## Results

`Accepted` and `Rejected` preserve the candidate elements, tags, data attributes and row order. Fixed obstacles do not enter these outputs.

`Conflicts` has one row per rejection, in the same order as `Rejected`. The zero-based `loserElement` and `loserRow` identify the candidate. The first accepted blocker has indices `winnerElement` and `winnerRow`. Use `Fixed` for these indices if `winnerFixed` is true. Otherwise use `Points`.

`distance` is the shortest distance between the two path segments in metres. `deficit` is the sum of both radii and the clearance minus that distance. For example, two spheres of radius 1 m at a distance of 1.75 m with a clearance of 0.25 m have a deficit of 0.5 m.

Switch the preview between accepted and rejected candidates. It shows up to 256 path outlines per selection. The closest reported pair appears in yellow and cyan. A white line connects the nearest positions on their paths.
