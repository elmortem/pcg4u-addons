# Spawn Modules

**Category** Grammar

Connect module points from a subdivision node or [Assign Definition](Assign-Definition-Node.md). Supply a shared Module Set or inline modules. The executor matches `symbolHash` first, so reordering a set keeps its bindings. Only rows without a hash column use the integer `symbol` as a direct index. Ambiguous hashes and missing prefabs go to Unmatched.

Results contains prefab instance data. The point position already compensates the pivot. Uniform Scale and the separate `scale3` multiplier each apply once. Enable Data Only to pass instance data through a graph without creating scene objects. Otherwise preview and generation manage instances under the current node's owner key.
