# BRG Output

Connect **Results** to **Result → Instances**. Select **Generate**. The first generation that contains points registers a BrgInstanceMaker on the graph host. If you have a registered maker, the node uses its Parent. The parent controls where the containers appear in the hierarchy.

## Points mode

1. Connect one or more point clouds to **Points**.
2. Set **Prefab** for a single mesh prototype. For a different prefab on each row, clear **Prefab** and set **Prefab Selector** to the name of an `AssetRef` column.
3. Disconnect **Batches**.

## Batches mode

1. Connect one or more lists of `BrgInstanceData` to **Batches**.
2. Disconnect **Points**, **Prefab** and **Prefab Selector**.

For Game Object nodes that support **Data Only**, enable this option on the source and connect its output to [Game Object To BRG](Game-Object-To-Brg-Node.md). Connect the converter to **Batches**. This keeps the placement data without creating a second set of GameObjects. Older core versions without this option can use Points mode directly.

## Common inputs

| Input | Effect |
| --- | --- |
| Enabled | Clear this option and generate to remove the containers of this node. |
| Group | Set a name for a group under the maker parent. Leave empty to use the parent directly. |
| Memcpy | Leave empty for `Resources/SampleMemcpy.compute` from the runtime package `com.elmortem.brg`. Keep that package in the Player project. A connected input must supply a BRG copy shader with `CSMain` at kernel 0. |

## Result and preview

The node visits the inputs and rows in order. The first occurrence of each prefab determines the batch order. In the default Single Mesh path a batch with 65,001 points creates two containers with 65,000 and one item. An empty result creates no container.

The preview shows the world bounds of each container, the axes of its first instance and the item count. The node reports item, prototype and invalid reference counts. If a reference is missing or a transform cannot be represented, correct the reported prototype or row and generate again. Indices start at zero. If preparation fails or is cancelled, the previous containers stay in the scene.

## Renderer Hierarchy

Use [Game Object To BRG](Game-Object-To-Brg-Node.md) to prepare multiple materials, LOD thresholds and tints. Connect Results to Batches. The maker stores world placements, block bounds and renderer parts on BrgHierarchyRenderer. Each view selects visible blocks and instances with its own planes and screen height. The renderer uses the shadow settings for light views. Keep BRG.Hierarchy in the Player. Regenerate after a change to the host or the prefab.

## Default Single Mesh limits

Use an active prefab with exactly one enabled MeshRenderer, a MeshFilter on the same object, one submesh and one material. The mesh can be on a child. The point sets the root transform. The child transform is relative to that root.

The generator applies the point scale and the optional `scale3` multiplier once, then converts the mesh to world space with the graph host transform. A rotated child under a non-uniform scale can cause shear. BRG cannot store a shear or a singular transform. Use a uniform scale or apply the transform to the mesh before generation.

The item color is white. The build processor removes the graph host component and maker. The BRG containers keep the world transforms, mesh, material and shader. Generate again after moving the graph host. Moving a container at run time does not move the baked items.
