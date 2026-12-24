# PCG Terrain

Install PCG Splines 0.2.2 with PCG Terrain 0.3.1.

Use these nodes to preview a changed surface in a graph. The source terrain stays unchanged. The temporary Surface contains height, terrain paint and holes. Keep the graph as the source of the procedural result. The editor releases Surface when it releases the output.

## Build a road

1. Create a Spline node. Draw the road center in world space. Set the elevation of each knot.
2. Add Flatten Along Spline and Splat By Spline. Connect Spline Results to Splines on both nodes.
3. Set Terrain on both nodes to the same TerrainData. Set Offset to the world position of the terrain.
4. Set Width on both nodes. The width is the full width in meters. Enable Use Width Channel to use `pcg.width` where available. The nodes read the channel by distance along the spline.
5. Set Falloff to the width of the shoulder outside the road. Set the Profile curve on Flatten Along Spline. At X = 0 the curve gives the vertical offset at the road center. X = −1 is the right edge. X = 1 is the left edge.
6. Select a saved Terrain Layer in Paint on Splat By Spline. Set the paint stage to 1. Keep the height stage at 0.
7. Add Terrain Stack Source. Set Terrain and Terrain Offset to the same terrain and world origin. Connect both Layer outputs to Layers.
8. Connect Surface and Offset to a terrain reader. Enable Limit Stage and set Before Stage to 1 to see only the elevation change. Disable Limit Stage to include paint.

## Carve a river and route runoff

1. Add **Watershed Erosion** and **Terrain Stack Source** with the same saved TerrainData and world origin. To work on an earlier result, connect its **Tile** to **Previous Tile** on both nodes.
2. Connect one or more spline paths to **Rivers**. Use world Y at water level. Width is the full width in metres. A `pcg.width` channel takes precedence. **Depth** controls the bed and **Bank Width** sets the distance to the hillside. **Bend Bias** makes the inner bank shallower.
3. Connect older courses to **Former Channels**. Increase **Infill** for partially buried channels. Raise a path above water level to leave a dry hollow. Leave both spline inputs empty to work on hills only.
4. Optionally assign a tileable linear height map to **Rock Height**. Enable Read/Write and disable sRGB on the import. The red channel controls resistance. Dark areas wear away faster. **Rock Scale** sets the characteristic size in metres. The node blends rotated samples of the map at several scales and filters the result. Softer rock widens the cut bank. **Rock Cut** limits direct removal on slopes. Disconnect the texture to remove its influence on channel shape and rain.
5. Set **Rain Cut** in metres, **Catchment** in square metres and **Sediment** as a fraction. A smaller catchment lets minor streams cut into hills. The node routes runoff towards the river and tile edges, spreads incision onto neighbouring cells and limits new pits along the bank. Drainage stops at each tile boundary. This is a terrain operation. Add water separately.
6. Connect **Layer** to **Layers** on the stack. To paint, assign saved layers for gravel, exposed stone and silt. Connect their three outputs to the same **Layers** port.

Supply the full set of active paths together. On open paths the lower end is the outlet. For level paths draw downstream. **Join Distance** measures the gap from the outlet to the receiving bank. **Join Height** limits the difference in water level. With defaults of 4 m and 3 m, a tributary approaching a bank within both limits can turn downstream and meet the receiving axis at its local water level. Parallel reaches stay separate. The node smooths the approach and redistributes any uphill stretches between the two end levels. Use **Join Distance** = 0 to keep the authored courses and elevations. Closed paths and **Former Channels** keep their shape.

Use **Channels** as the shared reference for roads, town sites and water geometry. It works without Terrain and publishes sampled world-space paths in the original direction, with water Y, full width in `pcg.width` and row attributes. For adjoining tiles, resolve the whole network once, feed **Channels** to **Rivers** on each tile and set **Join Distance** to zero there. The terrain cut combines the lower bed at junctions and extends the bank transition on deep cuts.

## Keep roads and sites clear of water

1. Resolve the river network once. Connect **Channels** from Watershed Erosion to **Channels** on Flatten Along Spline, Flatten Around Points and their Splat nodes. The nodes read straight segments between sampled knots. They use the terrain sample spacing to protect narrow channels. **Bank Blend** fades the influence of each layer from the water edge. Leave enough room for a bridge deck or draw a separate ford.
2. Composite the watershed first. Connect its stack **Tile** to **Previous Tile** on the next layers and their stack. Use the same network on adjacent tiles. The nodes read the actual height of the previous surface at each sample.
3. Set **Smoothing** to the distance over which to average the road elevation. The default is 6 m. Open ends stay fixed. Set it to zero to follow the spline exactly. For a positive **Falloff**, **Side Slope** sets the target ratio of rise to run. A 10 m cut at 0.5 needs a 30 m smooth transition. **Shoulder Limit** caps the extension beyond Falloff. A steep source or a short limit can make the result steeper. Set Side Slope to zero for a fixed width.
4. For a level site use Alpha and full opacity. Pads use a fixed falloff by default. Set Side Slope to 0.5 for the same adaptive transition as roads. **Flood Distance** measures from the scaled site edge to the bank. The target includes Height Offset and stays at least **Freeboard** above the highest nearby water level. The bank mask takes priority over the pad. Add applies a relative height. Min only cuts. Max only fills. Place buildings on the final **Surface**. The input points keep their original positions.

## Place objects by habitat

Connect the stack's **Surface** and **Offset** to **Biome Scatter**. Assign heights in world metres, slopes in degrees and ranges for exposure and moisture. A pair of zeros disables a range. Set Water Level to match the water surface. Moisture decreases with height and distance from flooded cells. A Terrain Layer optionally scales the weight by its painted coverage.

Leave **Candidates** open for a seeded scatter or supply points to project. One rule wins at each accepted position. The sum of two exclusion radii and the minimum spacing determine the gap. **Root Offset** sinks rocks and tree roots. **Align To Slope** aims local +Z downhill. Route the integer `model` attribute of **Points** to a prefab selector. Use **Weight**, **Max Count** and **Grouping** to tune coverage.

## Shape pads and holes

Flatten Around Points uses the world Y of each point. Radius is in meters. Point scale multiplies the radius. Connect multiple point clouds to include all their points. Leave Points disconnected to use Center. An empty connected point cloud has no effect.

Splat Around Points paints the same circular area. Use Holes Around Points to cut or fill openings. Use Cut for a tunnel entrance. Use Fill at a later stage to restore a section of the terrain surface.

## Start a new world

**Terrain Canvas** creates a flat temporary terrain. Set **Offset**, **Size** and **Level** in metres. Add saved Terrain Layers to **Layers** in their final order. Connect **Tile** to **Previous Tile** on the first layers and their stack. The project then needs no empty TerrainData asset.

Connect **Tile** from an earlier stage to **Previous Tile** to copy the surface to a new resolution. Shape mountains and rivers on a coarse canvas. Copy the result to a fine canvas before roads and small stamps.

## Shape land with noise

**Heights By Noise** reads any noise node. Connect Perlin, Simplex, Worley, Ridged or FBM noise to **Noise**. Set **Scale** to 1 on the noise node. **Wavelength** then gives the size of one noise cell in metres.

1. Set **Amplitude** to the height difference in metres. Set **Middle** to 0.5 to raise and cut, or to 0 to raise only.
2. Set **Warp Distance** to bend straight ridges. **Warp Length** gives the size of the bends.
3. Set **Terrace Height** to cut the surface into steps. **Terrace Sharpness** 1 makes vertical walls. Leave **Noise** disconnected to cut steps into the existing surface.
4. Limit the layer with **Heights** in world metres and **Degrees** of slope. Connect **Points** to work only in circles.

The node samples noise at world coordinates. Adjacent tiles get equal heights on their common edge.

## Stamp craters and mounds

**Stamp Around Points** applies the **Profile** curve from the center of each point outwards. Position 0 is the center. Position 1 is **Radius**. The last key ends the stamp. **Height** gives the metres for curve value 1.

Point scale multiplies the radius. It also multiplies the height when **Scale Height** is on. **Irregularity** changes the radius around the stamp. **Lobes** sets the number of bends. In Add mode overlapping stamps add up. In the other modes the point height is the reference level.

## Paint by height

**Splat By Height** paints inside the **Heights** and **Degrees** intervals. Connect noise and set **Height Shift** to move the edge of snow or grass up and down. Set **Coverage** below 1 to paint patches.

## Route roads over the terrain

1. Draw rough lines in a Spline node. Two knots are enough. Add knots where the road must pass. Set the height of the first and last knots.
2. Connect the lines to **Lines** on **Terrain Route**. For a road network connect a Data Table to **Links** instead. Each row needs Float3 columns `start` and `end`. Turn on **Snap Ends** to take the end heights from the terrain. Connect the stack **Tile** to **Previous Tile**.
3. Set **Max Grade** to the rise divided by the run that the vehicle can climb. The route becomes longer on steep slopes. Raise **Turn Cost** for fewer hairpin bends.
4. Connect rivers to **Channels** and sites to **Obstacles**. A line can start or end inside an obstacle.
5. Connect **Routes** to Flatten Along Spline and Splat By Spline. The output keeps the attributes and the width of each line.

Routes run in input order. A later route follows an earlier one when **Reuse Cost** is below 1. The shared part copies the line and the heights of the earlier route, so two roads on one slope do not cut each other. Put main roads first. **Valid** is false if a line is blocked or if a route exceeds Max Grade. The `grade` and `length` attributes show the values for each route. Connect **Table** to **Tables** on Bake Assets to save these rows for the game.

## Bake one terrain as tiles

Build a large area on one terrain. Rivers, runoff and roads then have no tile borders. Connect the last **Tile** to **Previous Tile** on **Terrain Split**. Set **Columns** and **Rows**. Connect **Tiles** to **Terrain Sources** on Bake Assets.

Each tile needs a side of 32, 64, 128 or another power of two cells. Set **Height Resolution** to resample the heights, for example from 257 to 513 samples. Adjacent tiles share their edge samples. The tiles are temporary. Bake Assets saves copies.

## Control height and paint

| Mode | Action |
|---|---|
| Alpha | Blend toward the target height or selected paint channel. |
| Add | Add Height Offset and the profile to the current height, or add weight to the selected paint channel. |
| Min | Lower the terrain toward the target only where it is higher. |
| Max | Raise the terrain toward the target only where it is lower, or keep the larger paint weight. |

Opacity multiplies the brush mask. The output normalizes the paint weights at changed cells. Save each Terrain Layer as a separate asset. The preview can add a paint channel without changing the layer list of the source terrain. On a terrain without paint layers, the first paint channel becomes the background.

Splat By Slope reads the height gradient of its input surface. Degrees is a range from horizontal. Feather controls the transition outside that range.

## Paint the slope after shaping a road

1. Connect the height layer to the first Terrain Stack Source. Set Terrain, Terrain Offset and Height Output on that source.
2. Connect its **Tile** output to **Previous Tile** on Splat By Slope and on a second Terrain Stack Source. The paint layer now reads the slope of the shaped road.
3. Connect **Layer** on Splat By Slope to **Layers** on the second source. Leave Height Output empty on the second source to keep using the first output asset.
4. Connect only the final **Tile** of each chain to **Terrain Tiles Output**. Click **Apply Tiles** to write all stages together.

Previous Tile supplies the surface and origin in place of Terrain and Offset. The next source carries forward the original asset and the areas affected by all prior stages. An explicit Height Output on the next source overrides the inherited output. Recompute the chain if a previous stage changes.

## Layer order and preview

Lower Stage values run first. Priority controls order inside a stage. The node address resolves ties. Use distinct priorities when one layer must replace another. Disable a layer to remove it from the composition.

Layer previews show the affected samples. Cross size shows weight. The source preview displays a height grid. Inspect the Surface output with existing terrain readers for paint and hole data. The preview does not create a Terrain GameObject or a persistent TerrainData asset.

## Apply heights to a separate asset

1. Save the original TerrainData. Select it in the Project window.
2. Select **Assets > Create > PCG > Terrain Height Output**. Unity creates a copy beside the original asset.
3. On Terrain Stack Source, set Height Output to the copy. Keep the original asset in Terrain on the source and on each layer node.
4. Compute the graph. Inspect Surface. Click **Apply Heights** on Terrain Stack Source.
5. Save the output asset in Unity. To use the copy in a scene, assign it to the Terrain and Terrain Collider components.

Apply Heights uses the visible height layers. To include paint and holes, use Apply Tiles. The command does not change a scene reference. Apply the same result again to keep the same heights. Add layers always start from the original terrain. Move or remove a layer and apply again to restore the previous area.

Use Edit > Undo and Edit > Redo to change the output heights. Each operation stores the stack record and the changed blocks of up to 256 × 256 samples. Use a separate output for each stack. Keep the graph to edit its layers.

Create another output if you change the source or its dependencies. Keep the output under PCG control. A change to the output heights in the area of an operation stops the operation. A duplicate made in the Project window cannot receive changes. Use the PCG command to make a new output.

## Apply all channels across terrain tiles

1. Create one output for each saved source. Use **Assets > Create > PCG > Terrain Height Output**. If an older output has no paint or hole data, create a new copy.
2. Add one **Terrain Stack Source** for each tile. Set Terrain to the saved source, Terrain Offset to its world origin and Height Output to its own copy.
3. Connect the layers for each tile. For a road that crosses a boundary, feed the same spline and profile to the layers on both sides. Use the correct Terrain and Offset on each layer.
4. Connect the final **Tile** for each terrain to **Tiles** on **Terrain Tiles Output**. Compute the graph. Inspect the tile outlines and Count.
5. Click **Apply Tiles**. Save the output assets in Unity.

Use the same terrain size, base elevation and resolutions for all tiles. Put each origin on the same world grid. The command checks all copies before it writes the first one. A conflicting edit in a checked block stops the command.

Two tiles share one row or column of height samples. At a corner up to four tiles share one height. A height change on one side reaches the other side. For conflicting changes the smaller X coordinate wins. The smaller Z coordinate resolves ties. Paint and hole samples occupy the centers of separate cells.

Cancel during the operation to restore previous output data. Use **Edit > Undo** or **Edit > Redo** to change all affected copies together. To remove a layer, disable it in the graph, compute again and click **Apply Tiles**. The command preserves the original assets and scene references.

## Apply during Generate

For a single tile, leave **Height Output** on the stack empty and set **Single Output** on **Terrain Tiles Output** to the separate PCG copy. This keeps the placement cache independent of writes to that copy. For multiple tiles use the stack outputs described above and clear **Single Output**.

Upgrading a format 1 graph to format 2 preserves output references and existing connections. Manual terrain writes remain manual. To keep an older river profile, back up its output before the first regeneration with 0.1.2.

Connect **Apply On Generate** directly to **Instances** on **Result**. Generate writes the prepared changes. Preview leaves the assets alone. Clear removes generated objects and keeps the terrain. Use Undo to revert a terrain write. Leave the port disconnected for manual application.
