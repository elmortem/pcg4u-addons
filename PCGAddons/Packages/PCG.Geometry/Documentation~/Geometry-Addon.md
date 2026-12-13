# PCG Geometry

Use the Geometry category in a PCG4U graph. Install the PCG Sweep, PCG Splines and PCG Polygons dependencies with PCG Geometry.

## Check a terrain seam

1. Add **Check Surface Seam**. Connect Terrain Source outputs to Tiles, or set Terrain and its world Offset. A connected empty input fails the check. To check terrain holes after a layer change, use the surface that contains the changed mask.
2. Connect a point cloud to Ring. Order its points along a simple closed contour. Omit the repeated end point. Set Source to Surface for a Geometry Mesh or to Mesh for a Unity mesh in Patch. Connect only the selected input. The ring and the insert use the host coordinate system.
3. Set Step and Search Radius in world meters. Each cross section extends by Search Radius in both directions. The check includes contour corners, grid intersections and the centers of the intervening spans. Step adds regularly spaced samples along the projected contour.
4. Set Max Height Gap, Max Lateral Gap and Min Overlap in meters. Set Max Normal Angle in degrees. The check compares the nearest continuous spans of visible terrain and projected triangles. It measures the heights and upward normals at the nearest common position or at the two separated edges. A missing surface or a fold with multiple heights fails the check.
5. Inspect the green and red sections. Switch the preview to isolate the failed sections and their points. **Frame Worst Section** moves the Scene view to the largest violation. Valid requires at least one sample and no failures. Malformed inputs give an empty table and a diagnostic on the node. The check leaves the terrain unchanged.

Passed and Failed have a `row` column that points to Metrics. Rows follow increasing `distance` in world meters. Each row contains a local `position`, zero-based `triangle`, `tile`, `cellX` and `cellZ` indices, `overlap`, `heightGap`, `lateralGap`, `normalAngle` and `reason`. At a shared edge the worst tile supplies the row. A missing index is −1. For MissingTerrain, MissingPatch, OutsideTerrain or Ambiguous, ignore the incomplete measurements.

## Make a section and a solid

1. Add **Geometry Section**. Set the points of **Outline** in tracing order. Omit the closing point. You can connect a Sweep **Profile** to **Source** to replace the outline.
2. Set **Scale**, **Rotation** in degrees and **Offset** in the XY plane. **Corner Cut** measures distance along each incident edge. Keep it below half the shortest edge. Use one **Corner Step** for a straight cut. Use more steps to round the cut.
3. Connect **Profile** to **Extrude Profile**. Set **Depth** along Z. Zero **Thickness** gives a solid. A positive value makes a through hole. **Caps** closes the end planes or the annular rims. The bevel must fit in half the depth and half the wall thickness. A bevel or inset that collapses an edge produces an error.
4. For a loft, connect two or more **Section** outputs to **Loft Sections**. Give each section a distinct **Station** along Z. Use open outlines for sheets or closed outlines for tubes and solids. Put the first point of each outline on the same side to align the seam. If point counts match, the node joins points by index. If counts differ, it matches distances around the perimeter.
5. For a surface of revolution, connect **Profile** to **Revolve Profile**. X is the radius. Y is the height. **Radius Offset** shifts all radii. Only the two ends of an open path can touch the axis. To form an open container with a bottom, trace the outside from the axis to the lip. Continue down the inside and end on the axis above the first point. Use at least three angular segments.

Each profile supports up to 4096 points. Keep consecutive points at least 0.0001 units apart for the Sweep profile output. Use simple outlines without crossings. A mesh supports up to two million vertices and two million triangles. The outline checks apply to each section. They do not detect all intersections between lofted sections.

## Make openings and inserts

1. Use **Geometry Section** for a closed outer contour. For an 8 by 6 rectangle, keep the default outline and set **Scale** to (8, 6).
2. Add **Arc Profile**. Set **Center** to (−2, 0), **Radii** to (1, 1), **Sweep** to 180 and **Extension** to (0, −1). Enable **Closed**. The two straight ends now extend below the arc. Add another arc at (2, 0).
3. Connect the outer **Profile** to **Cut Profile → Profile**. Connect both arc profiles to **Cutters**. Set **Depth** to 0.2. The solid extends from −0.1 to +0.1 along Z.
4. Use **Geometry** for the solid around the openings. Use **Removed** for the inserts. Scale or move the inserts with **Transform Geometry**. Send them to a separate **Geometry Output** for a different material.

**Arc Profile** measures angles from positive X. A negative sweep traces clockwise. A full turn of ±360 degrees always closes the ellipse. Set **Extension** to zero for a full turn. Use three or more segments for an ellipse. A partial arc can stay open. Connect its **Section** port to **Loft Sections** to span several stations.

**Cut Profile** combines overlapping cutters. A cutter can cross the outer boundary and divide the result into islands. A hole has interior side faces. A notch on the outer boundary has exterior side faces. A zero depth produces a single sheet facing positive Z. Use at most 4096 points across all inputs. The cut uses a grid of 0.00001 units in XY. Keep separate boundaries apart. A single point of contact can prevent a valid solid. Use this operation on planar contours before extrusion.

## Carry a profile along a point path

1. Connect **Profile** to **Sweep Point Path**. A closed profile forms a tube. An open profile forms a sheet. A horizontal profile from left to right gives a sheet facing the local up direction.
2. Connect an ordered point cloud to **Path**. The node connects consecutive entries. Use separate sweeps for independent paths. Use at least two points. For a loop, enable **Close Path**, supply at least three points and omit the repeated endpoint.
3. Set **Up** across the first tangent to orient the profile Y axis. **Roll** rotates the starting frame in degrees. **Twist** adds rotation over the length of the path. Use whole turns on a loop. The node spreads the correction at the seam over the path length. Keep the rotation per segment below half a turn.
4. Keep **Miter** on to maintain the width at a corner. Turn it off for an unscaled section on the angle bisector. Enable **Point Scale** to multiply the point scale by the X and Y components of Scale3. Keep both factors positive. **Cap Ends** applies only to a closed profile on an open path.
5. Connect **Geometry** to other mesh operations. U measures distance along the original profile. V measures distance along the path. The integer face attributes `pathSegment` and `profileEdge` start at zero. Caps use −1 in both columns.

Remove repeated points, reversals and crossings on the path. If a section folds back across a segment, reduce the profile size or increase the bend radius. Inspect the result where distant parts of the path come close. The node does not test all intersections between the swept faces.

## Fit a mesh to a spline

1. Add **Spline**, **Mesh Along Spline**, **Geometry Output** and **Result**. Add **Mesh Instance Maker** to the graph host. Make sure **Instance Maker Components** contains this component.
2. Connect **Spline → Results** to **Splines**. Connect **Geometry** to **Geometry Output → Geometry**. Connect **Geometry Output → Results** to **Result → Instances**.
3. Expand an FBX in the Project window. Drag its **Mesh** to **Mesh Along Spline → Source**. A standalone Mesh asset also works. Use triangle submeshes. The editor can read the mesh with **Read/Write** disabled.
4. Set **Forward** to the length axis of the mesh. For X and Z, the up axis is Y. For Y, the up axis is Z. Set **Scale** to adjust width, height and nominal length in that order. Disable **Center Width** to keep the source pivot across the path. **Offset** moves the section right and up in metres.
5. Set **Geometry Output** materials in source submesh order. Indices 0 through 5 use **Material**, **Cap Material**, **Interior Material**, **Bevel Material**, **Panel Top Material** and **Panel Edge Material**. **Extra Materials** starts at index 6. Empty slots use the main material. Equal materials share a draw section.
6. Click **Start Edit** on **Spline**. Move the knots in the Scene view. Click **Stop Edit**, then **Generate**. Each spline starts a separate run of tiles.

**Start Trim** and **End Trim** reserve a distance in metres at each end. **Fit** rounds the tile count and adjusts all lengths to fill the path. **Whole** leaves space for a partial tile. **Trim** cuts the last tile and leaves the cut open. **Stretch** fits one tile to the full path.

Use matching sections at both ends of the source. **Remove Internal** drops triangles on internal end planes. **Remove All** also drops the two outer end faces. **Keep** retains the source faces. The node keeps separate vertices at UV seams. Use **Fit** or **Stretch** for a continuous loop.

**Width By T** and **Height By T** multiply the section size. **Bank By T** adds degrees to **Roll**. Time runs from 0 to 1 along the used part of each path. Match both end values on a closed loop. **Miter** maintains the width at corners. Reduce **Max Step** to get more cuts on long triangles. Avoid reversals, crossings and bends tighter than half the mesh width.

**Source** keeps UV0. **Tile U** or **Tile V** adds the tile index to one coordinate. **Distance U** or **Distance V** replaces that coordinate with path distance in metres. Apply **UV Scale** and **UV Offset** last. Without UV0, the node maps width and tile length onto a plane. Supply UV0 for vertical faces. The output uses UV0 and regenerates normals and tangents. Face attributes `surface`, `tile` and `spline` use zero-based indices.

## Edit surfaces

- **Transform Geometry** applies scale, Euler rotation and translation around a pivot. It reverses the winding after a reflection. **Merge Geometry** appends the connected meshes and preserves UV seams and face attributes. Overlapping shells stay separate.
- **Subdivide Geometry** inserts edge midpoints. Each level multiplies the triangle count by four. Use it before **Deform Geometry** for curved shapes.
- **Split Geometry** cuts each triangle on the plane through **Origin** with the specified **Normal**. **Geometry** contains the positive side and any coplanar faces. **Remainder** contains the negative side. The cut stays open. Both sides keep the face attributes. The node interpolates UVs separately across each texture seam.
- **Deform Geometry** measures the span along **Axis**. **Pivot** locates the axis. **End Scale** must be positive. **Twist** and **Bend** use degrees. **End Offset** shears the moving end across the axis. Set **Bend Direction** perpendicular to the axis. Reduce the bend if the mesh crosses the center of curvature.
- **Conform Geometry** projects the plane through **Origin** onto **Target**. Point **Axis** out of the support surface. The node uses the outermost intersection along that axis. Reverse the axis to use the opposite layer. **Source** keeps its thickness along the axis. For a detail of depth 0.2 centered on Z, set **Axis** to (0, 0, 1) and **Origin** to (0, 0, −0.1) to place the back on the support. **Offset** adds clearance. **Strength** blends the displacement from zero to one. A missed vertex gives an error unless **Keep Outside** is on. Subdivide first to follow curves. The operation samples vertices and can span gaps between them.
- **Map Geometry UV** transforms existing UVs or projects XY, XZ, YZ, box or cylinder coordinates. The cylinder axis is Y. One turn covers one U unit. Faces perpendicular to the axis use XZ coordinates. Set **Origin** in mesh coordinates. UV scale applies before rotation and translation.
- **Select Geometry Faces** tests the integer **Surface** attribute, maximum angle to **Direction** and minimum triangle area. Set **Surface** to −1 for all faces. Use 0 for sides, 1 for caps, 2 for interior walls, 3 for bevels, 4 for panel tops and 5 for panel edges. Set **Max Angle** to 180 to ignore direction. **Remainder** contains the other faces.
- **Panelize Geometry** groups connected coplanar triangles. It partitions convex patches along the longer dimension. A concave patch or a patch with a hole uses its original triangles to keep gaps open. Set **Max Depth** between 0 and 20, **Target Area** and **Height** above zero, and **Gap** at or above zero. **Variation** and **Taper** range from zero to less than one. Cells that disappear after the inset produce no panel. Merge the panel output with its base. The panels have open backs. Use **Centers** to place details. Each point has a normal, panelId, sourceFace and panelArea.
- **Attach Geometry** copies **Source** to each point in **Points**. Local Y follows the normal. The point angle turns the mesh around that normal. The uniform scale multiplies the optional Scale3 attribute. The node places **Pivot** on each point. Use **Panelize Geometry → Centers** and set **Point ID** to `panelId` to keep the panel link on each triangle. A blank **Point ID** uses the point index. Use a new **Face ID** name or leave it blank to omit the link. The output contains all copies as one mesh. The vertex and triangle limits apply to the full result.

## Lay out regular panels

1. For a flat **Cut Profile** sheet, connect **Geometry** directly to **Panel Grid → Source**. For a solid, use **Select Geometry Faces** first. Choose **Surface** 1, **Direction** (0, 0, 1) and **Max Angle** 1 to select the front cap.
2. Set **Right** along the rows. **Cell Size** includes the gaps. Set **Grid Origin** to the lower left corner of cell (0, 0) in the two plane axes. **Row Shift** moves odd rows along **Right**. Use 0.5 for half a cell.
3. Set **Height** above zero. Use a **Gap** from zero to less than the smaller cell dimension. The node cuts each cell at the outer boundary and at each opening. A cell can contain a hole. A cell with two separate pieces gives two panels.
4. Connect **Centers** to **Attach Geometry**. Local X follows the row. Local Y follows the normal. Each point lies on the top face. If the area centroid falls outside the material, the point moves to the center of the largest top triangle.
5. Merge the panels with the base and the attachments. For a curved support, subdivide this assembly and use **Conform Geometry**.

The face and point attributes `panelRow` and `panelColumn` identify the cell. They can be negative. The integer `panelId` identifies a piece within this output. The point attribute `panelArea` gives its top area. Keep at most 65536 coplanar input triangles and 100000 candidate cells. Use a common face direction. The plane coordinates use the same precision as **Cut Profile**.

## Grow a group of curved profiles

Add **Radial Profiles**. Each path starts inside a horizontal disk around **Center**. **Count** controls how many paths grow. Keep **Seed** fixed when increasing Count to retain earlier paths. **Height** sets vertical reach before bending. **Spread** offsets each tip horizontally. **Droop** lowers it. **Variation** changes height, width, direction and spread per path and twists the strips. **Scale** changes the whole group around Center.

1. Add one entry to **Bands**. Set **From** to 0 and **To** to 1 to cover each path from base to tip. Set **Sides** to 0 for a two-edge strip, or to 3 or more for a tube. A strip needs a two-sided material when seen from both directions.
2. Set **Width** and **Tip Width** to the full width or diameter at the ends. Use zero Tip Width for a point. **Bulge** adds width at the middle. More **Steps** give a smoother arc. **Caps** closes the ends of a tube.
3. To change the cross-section along a path, split the interval between two bands. For example, set the first to 0 through 0.8 and the second to 0.8 through 1. Each band has its own UV square. Set **Surface** to the first surface number and **Variants** to the number of consecutive surfaces to sample.

## Reuse one material across surfaces

Connect **Merge Geometry → Geometry** to **Optimize Geometry → Source** before **Geometry Output**. Keep **Slots** empty to clean up the mesh without remapping surfaces. The node removes unused vertices and zero-area triangles. **Weld** joins exact matches in position, UV and geometric normal direction. Use **Smooth Edges** with Weld only where smoothing across hard edges is acceptable. UV seams stay split. **Remove Duplicates** keeps the first face and its attributes when the output indices, winding and original surface match.

1. Prepare a texture atlas with equal tiles. Use the same layout for each map on the material. For a two-column, one-row atlas set **Columns** to 2 and **Rows** to 1.
2. In **Slots**, map each **Source** surface number to **Target** 0. Give the first source **Tile** 0 and the second **Tile** 1. Tiles start at the bottom left and advance to the right. Set **Padding** to the gutter width divided by the tile width, such as 0.0625 for a 16-pixel gutter in a 256-pixel square.
3. For UVs outside the unit square, enable **Fit** to scale the UV bounds of that surface into its tile. This changes texture density and removes tiling. Use **Tile** −1 to keep the existing UVs when only remapping material slots. Omitted surfaces retain their UVs and numbers.
4. Connect **Geometry** to **Geometry Output** and assign the atlas material. Keep different shader or transparency requirements on separate targets. The node performs geometry and UV processing. You supply the textures and material.

## Deliver the mesh

To assign one material to a complete part, connect that part to **Set Geometry Surface → Source**. Choose an unused **Surface** category. For example, select **Bevel** and assign the part material to **Bevel Material** on **Geometry Output**. Use **Side** for the base material. The node copies the mesh and replaces the surface category on every triangle. It keeps UVs and all other face attributes.

For a group of parts, use **Merge Geometry** before **Set Geometry Surface**. Merge its result with the rest of the model after the assignment. All faces with the same category share a material slot. If you need the original categories for a face selection, perform that selection before the assignment.

Connect one or more meshes to **Geometry Output**. Set **Material** and optional surface overrides. A core with mesh sections uses a submesh per distinct material. Older cores return one mesh instance per material. Enable **Collider** to use the render geometry for collisions.

Enable **Data Only** in a model subgraph. The **Results** port still supplies the mesh instances. Generation clears objects owned by this output. Other outputs keep their objects. Disable **Data Only** to create scene objects through the host.

The intermediate nodes draw wire previews and keep the geometry in memory. The two-output nodes let you switch between their previews.
