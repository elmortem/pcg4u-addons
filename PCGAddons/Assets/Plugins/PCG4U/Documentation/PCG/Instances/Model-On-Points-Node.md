# Model On Points

Place a model from a graph at each input point. All placements of one model in a batch share the same Unity meshes.

1. Add a **Mesh Instance Maker** to the host and include it in the instance makers of the PCG component.
2. Build mesh parts in local coordinates. In PCG Geometry, select **Data Only** on **Geometry Output**. Connect **Results** to **Model**. You can also use the **Model** output of an example subgraph.
3. Connect a point cloud to **Points**. Each placement uses the position, rotation and uniform scale of the point. The optional float3 point attribute `scale3` multiplies the scale on each axis.
4. Connect **Results** to the graph result. Generate and check the model at two distances.

## Optional inputs

* **Distant** accepts simplified mesh parts in the same coordinate system. Below **Switch Height** the LOD group uses these parts. Use a value greater than **Cull Height** and less than 1.
* **Cull Height** hides the renderers below this fraction of screen height. Set it to 0 to keep the model visible.
* **Collision** accepts meshes for non-convex colliders. When you leave it empty, each detailed part uses its own collider setting. Distant parts do not add colliders.

The three mesh inputs accept mesh data only. Supply one or more parts per input. Place a separate node for each distinct model or set of LOD parts. Change the source graph or its inputs to change the result. Regeneration replaces the objects owned by this node.
