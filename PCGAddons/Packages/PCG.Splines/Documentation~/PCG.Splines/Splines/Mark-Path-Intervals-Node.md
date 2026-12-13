# Mark Path Intervals

Use a path name and a segment number to synchronize events with a growing mesh. They stay the same when you change the sample spacing.

## Inputs

* **Splines** supplies one or more spline sets. For one path, set **Path Name**. For multiple paths, set **Path Key** to a String column with a unique name for each spline.
* **Step** sets the regular distance in metres. The node adds a sample at each interval boundary.
* **Delay** gives the time at the first knot. **Duration** gives the travel time in seconds and can be zero.
* **Progress** maps the fraction of the arc length to the fraction of elapsed time. Use a continuous curve from (0, 0) to (1, 1). The value must never decrease, including between the keys.
* **Default Width** sets the section scale in metres when the spline has no `pcg.width` channel.
* **Intervals** is optional. Use `path` (String), `segment` (Int), `begin` and `end` (Float). For each path, make adjacent intervals that cover [0, 1]. Use a different segment number for each interval on that path. Without a table, segment 0 covers each path.

## Outputs

* **Samples** has one cloud per path. Each point keeps the spline row and adds `path`, `segment`, `arc01`, `timeSeconds`, `tangent`, `up`, `splineIndex`, `splineT`, `splineDistance`, `splineWidth` and `closed`. The point scale equals the width. At a shared boundary the point belongs to the next segment.
* **Segments** gives `begin` and `end` and their times `beginTime` and `endTime` for each pair of `path` and `segment`. The indices `startIndex` and `endIndex` refer to the boundary points in the cloud. On a closed path the last end index is zero.
* **Markers** contains each segment start. An open path also has a final marker with `isEnd` set to true. It belongs to the last segment. A closed path has no duplicate point at its first knot.

## Example

Set **Delay** to 4 and **Duration** to 8. Keep **Progress** linear. On a path of 10 m, a boundary at 0.25 gives a marker at 2.5 m and 6 seconds. Change **Step** from 1 to 0.3 m. The marker keeps its position and time. Move **Time (s)** in the node to inspect active segments without a new computation.
