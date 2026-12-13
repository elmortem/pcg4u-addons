# Bake Assets

Use **Output → Bake Assets** to publish Unity assets from a saved graph or scene.
The node writes files only when you click **Bake Assets** or call `BakeAsync`.
You can use the node without a **Result** node.

## Publish a set of variants

1. Make the [Sub Graph Variants](Sub-Graph-Variants.md) recipe. Use a positive seed.
2. Connect **Sub Graph Variants → Results** to **Bake Assets → Variants**.
3. To check the input table, connect **Data Table → Results** to [Validate Table](Collections.md).
   Connect **Validate Table → Results** to **Sub Graph Variants → Table**.
   Connect **Validate Table → Valid** to **Bake Assets → Valid**.
4. Set **Folder** to `Assets/Baked`. Set **Group** to `World`.
5. Clear **Preview Key**. Click **Check Bake**. This checks the inputs, paths and ownership without publishing files.
6. Click **Bake Assets**. Click a file name to find the asset in the Project window.

For example, the first cloud from the output `Markers` of variant `S01_0_1` goes to
`Assets/Baked/World/S01_0_1/Markers_0000.json`.
Use a single file name segment for each group, key and output name.
Keep keys stable when you change the row order. Each output uses a zero-based element index.

## Inputs

| Input | Published data |
| --- | --- |
| Variants | Named results in a directory for each key. Scalar numbers, strings, booleans and vectors use JSON. |
| Instances | A single prefab with the supplied prefab, mesh, model and [point record](Point-Records-Output-Node.md) instances. Split groups with separate Bake nodes. |
| Hierarchy | A copy of a GameObject hierarchy. The publisher removes temporary roots, instance makers and the PCG component. |
| Mesh, Terrain, Texture | Independent Mesh, TerrainData and Texture2D assets. |
| Terrain Sources | Committed TerrainData with origin and size in a separate JSON file. Commit limited terrain stacks first. |
| Masks | A copy of each mask texture with offset and size in a separate JSON file. |
| Points, Tables | One UTF-8 JSON file for each element, in input order. |

The publisher saves temporary meshes, materials, terrain data and textures that a prefab needs.
It keeps references to persistent assets. Resolve missing scripts, external scene references and references to authoring components before you publish.

## Read point and table data

Schema 1 contains `kind`, `tags`, `data` (element attributes) and `attributes` (row attributes).
A point file also contains `points` with the original position, normal, angle in degrees, scale and density.
The node does not apply a second transform. The point and attribute row indices match.

Each table contains `count` and `columns`. Each column has a `name`, a `type` and a `values` array.
The writer sorts tags and column names in ordinal order. It rejects non-finite numbers.
Vectors use component order. Quaternions use XYZW. An asset reference contains `guid` and a decimal string `localId`.
An empty reference is null. Convert references to game resource keys in your export step if the player needs them.

## Update outputs

Keep the graph host, node and folder to update an existing manifest.
Each owner has a `pcg-bake-<hash>.json` file in **Folder**.
An update keeps the GUID at the same path. A new name creates a new asset.
The node removes obsolete files from its own manifest. It leaves empty directories in place.
Changing **Folder** starts a separate set. It leaves the previous folder intact.

The publisher rejects incomplete variant sets, a false **Valid** input and conflicting paths.
It also rejects missing, moved or edited outputs. Keep manual changes in separate assets.
To remove all previous outputs, supply an empty connected set and enable **Allow Empty**.
An empty point cloud or table is a file with zero rows.

Click **Cancel** to stop a calculation. During a long write, use the progress dialog.
If a write fails, the publisher attempts to restore the previous files.
Use Unity **Undo** or **Redo** in the current session. Keep `Library/PCG4U/Bake` until you finish the session.
