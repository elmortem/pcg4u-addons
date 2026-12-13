# DensityByTerrainLayerNode

Changes point density based on the painted weight of a terrain layer in the terrain splatmap.
The alphamap is sampled bilinearly at each point's XZ position; points outside the terrain get value 0.

## Inputs

### Terrain

The TerrainData whose splatmap is sampled. If no terrain is set, the node outputs an empty set of points for each input set and shows the reason on the node.

### Offset

World offset of the terrain origin. The layer weight is sampled at `Position - Offset`.

### Layer

The TerrainLayer to read the weight of. If the layer is not set, or is not present in the TerrainData, the node outputs an empty set of points for each input set and shows the reason on the node.

### Points

The input list(s) of points to process.

## Variables

### Mode

How the sampled weight is applied to existing density: Add, Mult or Set.

## Outputs

### Results

The processed list of points with updated density values, clamped to [0,1].
