# BrgInstanceData

Instance data for BatchRendererGroup instancing. Contains prefab and points grouped for efficient rendering.

## Variables

### Points

The point cloud that gives the transform matrix of each instance. The cloud also holds the `scale3` attribute, which gives the non-uniform scale of the instance.

The maker multiplies the uniform `Point.Scale` by `scale3` to get the final scale. This is the same rule as in the core Game Object Instance Maker.

### Prefab

Prefab to render in batch.

### BrgHierarchyData

The spatial block path uses this subtype of BrgInstanceData. Each entry of Parts describes a mesh, a submesh, its material, its transform relative to the root, the layer masks and the shadow settings. MinHeight is inclusive and MaxHeight is exclusive. LodCenter and LodSize are in the local coordinates of the LODGroup. LodLocalMatrix maps that group to the prefab root. The maker combines this matrix with the instance and host transforms before it calculates the world height. The Float4 column `brgColor` contains the color multiplier of each point.

