# PCG Geometry Terrain

Install `com.elmortem.pcg.geometryterrain` 0.1.3 with PCG Geometry 0.2.1 and PCG Terrain 0.3.0. This package adds **Geometry Heights Layer** to Terrain. Install the package only in projects that use both add-ons.

## Sample one surface on adjacent tiles

1. Connect Geometry from Height Patch to Surface. For a Unity mesh, set Source to Mesh and assign Mesh. Leave the other port disconnected. The host transforms local vertices to world space.
2. Add one Geometry Heights Layer for each tile. Set Terrain to the original TerrainData. Set Offset to its lower corner in world meters, including Y. For a later stage, connect Previous Tile from Terrain Stack Source instead. Keep the stage order consistent with the other layers.
3. Select Regular Bilinear for a rectangular XZ lattice. Each local grid position must have one vertex. Each cell needs two triangles with a shared diagonal. The projected grid must stay regular. A rotation around Y and different scales along the axes are permitted.
4. Select Triangle for a clipped or distorted surface. The node interpolates the vertex heights in each projected face. At a fold, Reject skips the sample. Highest and Lowest select the upper and lower face. Coincident heights at a common edge count as one hit.
5. Connect Layer to Layers on Terrain Stack Source. Use the same terrain and offset. The node samples the common world grid, including the last row and column. The layer stores world Y in meters. Opacity controls the alpha blend. Uncovered samples retain their previous heights. Zero opacity or no coverage gives an empty patch. Clear Enabled to omit this layer.
6. Inspect the sample grid and height range. Switch the preview to isolate Problems. This cloud marks each excluded overlap and each clamped height in host coordinates. Its columns are `gridX`, `gridZ` and `reason` (Overlap or Clamped). Out Of Range defaults to Error. Select Clamp to limit the height to the vertical range of this terrain.
7. Connect each Tile to Terrain Tiles Output. Set up the output copies there and use Apply Tiles. Version checks and Undo apply to the group. The height layer only produces a patch. It never writes to TerrainData.
