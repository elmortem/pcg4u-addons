# Game Object To BRG

Connect one or more lists of GameObject placement data to **Instances**. The converter reads all the input rows in order and groups them by prefab. **Results** contains one `BrgInstanceData` per prefab in first occurrence order. Clear **Enabled** to produce an empty list.

The converter copies the point and its non-uniform scale multiplier to the `scale3` column. It does not create scene objects. A missing prefab reports the first invalid input row.

Connect **Results** to [BRG Output](Brg-Output-Node.md) in Batches mode to create the BRG containers. Enable **Data Only** on the source node if it can also create GameObjects.

## Select the prototype

**Single Mesh** keeps the original path for one renderer, one submesh and one material with the default settings. Existing graphs keep this mode after upgrade.

**Renderer Hierarchy** reads active MeshRenderers and their MeshFilters in prefab space. Use one material per triangle submesh. A prefab can contain one active LODGroup. Keep its screen height thresholds in descending order. Without an LODGroup the converter uses one level. Parts outside the group stay visible at all levels. Split independent LOD groups into separate prototypes. Skinned meshes require a different renderer.

## Set the block and material options

* **Color Selector** reads a Float4 attribute on each source instance. The renderer multiplies this tint by the material color. Leave it empty for white. A missing or invalid value reports its input row, starting at zero.
* **Cell Size** sets the width and depth of a cell on the world XZ grid. The root position determines the cell. **Max Items** limits the placements per block. The renderer also applies the limit of the active raw or constant buffer backend.
* **Shadow Mode** keeps the casting and receiving settings of each renderer. Select Off to disable both.

Changing these options also selects the spatial block path for a single mesh. This path requires an active scriptable render pipeline and a shader with DOTS instancing and a base color. Use the Lit shader of your active HDRP or URP pipeline. HDRP Unlit uses its Unlit Color property.

The converter preview colors the world bounds of each block by LOD. The information line reports the material and block counts and the sum of triangles across all levels. This sum includes levels that a particular camera will skip. You can inspect the conversion before you connect BRG Output.
