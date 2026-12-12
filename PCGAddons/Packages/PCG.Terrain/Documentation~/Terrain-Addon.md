# PCG Terrain

Use these nodes to preview a changed surface in a graph. The source terrain stays unchanged. The temporary Surface contains height, terrain paint and holes. Keep the graph as the source of the procedural result. The editor releases Surface when it releases the output.

## Build a road

1. Create a Spline node. Draw the road center in world space. Set the elevation of each knot.
2. Add Flatten Along Spline and Splat By Spline. Connect Spline Results to Splines on both nodes.
3. Set Terrain on both nodes to the same TerrainData. Set Offset to the world position of the terrain.
4. Set Width on both nodes. The width is the full width in meters. Enable Use Width Channel to use `pcg.width` where available.
5. Set Falloff to the width of the shoulder outside the road. Set the Profile curve on Flatten Along Spline. At X = 0 the curve gives the vertical offset at the road center. X = −1 is the right edge. X = 1 is the left edge.
6. Select a saved Terrain Layer in Paint on Splat By Spline. Set the paint stage to 1. Keep the height stage at 0.
7. Add Terrain Stack Source. Set Terrain and Terrain Offset to the same terrain and world origin. Connect both Layer outputs to Layers.
8. Connect Surface and Offset to a terrain reader. Enable Limit Stage and set Before Stage to 1 to see only the elevation change. Disable Limit Stage to include paint.

## Shape pads and holes

Flatten Around Points uses the world Y of each point. Radius is in meters. Point scale multiplies the radius. Connect multiple point clouds to include all their points. Leave Points disconnected to use Center. An empty connected point cloud has no effect.

Splat Around Points paints the same circular area. Use Holes Around Points to cut or fill openings. Use Cut for a tunnel entrance. Use Fill at a later stage to restore a section of the terrain surface.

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
