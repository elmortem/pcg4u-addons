# Upgrade PCG graphs

Use **Tools → PCG → Migrate Graphs…** after an update. Start with a copy of your project. Keep the old project and the exact package versions until you approve the generated result. Unity can upgrade graph data in memory when you open a graph. Run the check before you open the graph editor.

## Check the project

1. Install the required PCG packages. Wait for Unity to finish compilation. Save pending edits and close Prefab Mode.
2. Select **Sub graphs**, **Prefabs** and **Scenes** as required. To limit the operation, drag a folder from **Assets** to **Folder**. An empty field selects all of **Assets**. Include the base prefabs and subgraphs that the graphs use.
3. Select **Scan** to count the assets. A scene can contain more than one graph.
4. Keep **Dry run** on and select **Run**. Read the host list. Verify the library formats and asset paths. A dry run leaves the asset files unchanged.
5. Resolve all reported errors. Install missing libraries. For a graph with a newer format, install the matching or a later version of that library. Run the check again.

For a graph that uses a source subgraph, restore the source file and its original Unity metadata if the reference is missing. PCG blocks the batch when the saved link is broken. Include prefab variants in the same check as their base prefabs.

## Apply the update

1. Clear **Dry run** and select **Run**. Confirm the selected scope. PCG checks the full selection again before the first write.
2. Use **Open report** to locate the report in `Library/PcgMigration`. The report identifies each host and lists changes made by each format upgrade.
3. Check the results in open scenes before you save them. Use **Edit → Undo** to undo the update to the open scenes as one operation. PCG saves changed subgraphs, prefabs and closed scenes directly.
4. Regenerate a known area with the same seed, inputs and package set. Compare counts, point positions, attributes, materials, terrain and mesh placement with the previous project. Check the scene after you reopen it.
5. Run a second check. It must show zero changed hosts after you save the approved results.

PCG checks the saved node IDs, node types, ordered connections and core compatibility settings against the preview. This check includes a variant that inherited a new format number from its base prefab. If those settings depend on an overridden connection, PCG records the variant-specific setting. If the graph structure differs from the preview, PCG stops and attempts to restore the batch. Read the report before you retry.

Core format 3 uses **Merge** for a point input that previously treated several incoming connections as one set. A single connection can also supply more than one cloud. The upgrade checks this case for outputs that can contain several elements. It keeps the order of incoming connections. Existing nodes retain their IDs. The report lists each inserted node. Format 2 keeps the first connection to each input that accepts only one connection. Review the report before you accept this change.

Two legacy settings can affect repeatability. **Use Stored Seed** on Shuffle Points or Count Points and **Use Stored Range** on Change Vector3 preserve the stored parameters when the old executor ignored a connection. The upgrade lists these settings in the report. Clear the option to use the connected values. Points To Vector3 keeps the original sets for First, Last and Random. Random selects a set before it selects a point.

Format 2 already supports separate elements for Around Points and Copy Points To Points. The upgrade keeps those groups and the Pairwise setting. For example, two source clouds and two target clouds in Pairwise mode keep their two pairs. Apply Hierarchy uses **Combine Inputs** on upgraded connections to find parents across clouds. It reads the defaults for each cloud before it resolves the hierarchy. Check these results with the same seed and source data after the update.

## Recover files

PCG stores the original bytes of each affected file under `Library/PcgMigration/<id>` before it saves any files. The manifest is `backup.json`. **Show backup** locates this directory. Keep the whole directory together. Unity can delete it if you clear the Library. Keep a separate project backup.

If you cancel during a write pass, PCG attempts to restore the files and undo changes in open scenes. Check the report for the recovery result. Resolve any reported recovery error before you continue.

To restore a completed update, undo open scene edits separately. Close the affected scenes and prefab stages. Select **Restore backup** and choose the manifest in this project. PCG verifies file identities, backup checksums and current file contents before it restores files. If a file changed since the update, preserve your edits and use your project backup to compare the two versions. A file restore does not change installed packages, replace asset metadata or undo a subsequent scene save.
