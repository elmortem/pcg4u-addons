# HierarchyOutputNode

Use **Hierarchy Output** to create linked prefab instances. Each input cloud defines an independent set of local IDs. The output keeps the point attributes and tags.

## Create a modular assembly

1. Put the independent module prefabs under a source object. Add an **Assembly Capture** node. Connect its Elements and Prefabs outputs to the corresponding inputs on Hierarchy Output.
2. To make several copies, send Elements through **Copy Points To Points**. Connect its Results to Elements. Keep the ordered Prefabs list from the original capture. You can also assign the list on the node.
3. Set Group to a name for the root container or leave it empty. Add **Game Object Instance Maker** to the graph host and include it in the instance makers.
4. Generate the graph. Move one root object. Its children move with that root, including when the parent has different scales on its axes. The preview shows local axes and links by depth. Switch the preview to see rejected points.
5. Enable Data Only to use the placement list in Bake Assets without also creating scene instances. Clear Enabled to remove the generated trees.

## Input attributes

| Column | Type | Value |
|---|---|---|
| id | Int | Unique nonnegative ID in this cloud |
| parentId | Int | Parent ID in the same cloud or −1 for a root |
| depth | Int | 0 for a root or the parent depth plus 1 |
| prefabIndex | Int | Zero-based Prefabs slot. Index Selector can specify a different integer column |
| relPosition | Float3 | Local position |
| relEuler | Float3 | Local angles in degrees, in ZXY order |
| relScale | Float3 | Local scale |

The root uses the same relative columns in group coordinates. Point scale and `scale3` do not multiply the local scale. Change the relative columns to edit a module.

## Results and errors

Results contains one `PcgHierarchyInstanceData` per accepted row. Clouds keep their input order. Within a cloud, parents precede children and rows at the same depth keep their order.

The maker builds the replacement under an inactive temporary root. If creation fails or you cancel before the replacement is ready, the previous trees and the previous output rows stay available. A successful replacement removes only the earlier objects of this node.

Set Missing Parent to **Drop Branch** to put the affected row and all descendants in Rejected. The default **Error** stops generation. Cycles, duplicate IDs, incorrect depths, empty selected slots and invalid indices stop generation before the node replaces the trees.

If an ancestor prefab already contains the nested prefab of another row, the message identifies both rows. Use separate module assets or remove the redundant rows and update the remaining links. Clearing the result removes objects under this node's owner key.
