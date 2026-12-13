# Maze MST Graph

Connect a graph to **Graph**. Each component starts at its first input vertex. The node assigns random costs in input edge order and uses Prim's algorithm. Equal costs use queue insertion order. The input graph and its costs stay unchanged.

Use the same **Seed** to repeat the result. Zero uses `0x9E3779B9`. A negative seed uses its unsigned 32-bit bit pattern. **New Seed** chooses a positive value. Use Undo to restore the previous value. If a connection supplies the seed, change it at the source.

## Disconnected

- **Error** rejects a disconnected graph. This is the default for new nodes.
- **First With Warning** keeps the component of input vertex zero. The node shows a warning and draws omitted components in orange. Graphs saved before format 2 use this setting.
- **Forest** keeps each component. The output lists components in order of their first vertex.

## Outputs

**Result** contains the new trees in cyan. A forest with six vertices and three components has three edges. An isolated vertex stays in the result unless its component is omitted. An empty graph gives an empty result.

**End Points** contains one point per vertex with exactly one incident edge. Use these points for rooms or rewards. An isolated vertex has no incident edge.

## Example

Connect the same **Grid Graph** to two **Maze MST Graph** nodes. Set their seeds to 17 and 29. Connect each result to a separate **Graph To Spline**. A change to one seed affects only that branch.

