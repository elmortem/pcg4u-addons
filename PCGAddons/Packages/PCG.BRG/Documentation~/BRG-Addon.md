# Batch Renderer Group

Use BRG Output to bake points or instance data into a small number of scene objects. Single mesh containers use `com.elmortem.brg`. For LODs, multiple materials and per-instance colors, select Renderer Hierarchy in Game Object To BRG. This path creates spatial blocks with a BrgHierarchyRenderer from the BRG.Hierarchy assembly. Both paths use baked data in the Player.

- [BRG Output](PCG.BRG/BRG/Brg-Output-Node.md) creates and removes the containers.
- [Game Object To BRG](PCG.BRG/BRG/Game-Object-To-Brg-Node.md) groups placement data by prefab.
- [BrgInstanceData](PCG.BRG/BRG/Brg-Instance-Data.md) contains the prefab and the points for each group.

Install the BRG dependency and use a render pipeline and material shader that support BatchRendererGroup. The runtime package includes the default compute shader. The generator registers a BrgInstanceMaker on the graph host when it first needs to create containers.

For the Win64 HDRP profile, open Project Settings > Graphics. Set BatchRendererGroup Variants to Keep All before you build the Player. Keep the BRG.Hierarchy assembly in the Player if you use Renderer Hierarchy.
