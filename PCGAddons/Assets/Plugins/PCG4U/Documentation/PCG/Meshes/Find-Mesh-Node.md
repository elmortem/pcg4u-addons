# FindMeshNode

Finds a mesh in the scene by GameObject name or tag and exposes its transform data.
Outputs the found mesh, world position, normal (up vector), angle (Z euler), and average scale.

## Remarks

If more than one active GameObject matches, the node takes the first one in the hierarchy. The order is the scene order, then the sibling index of each object from the root.

The node makes a new result when you change the content of the mesh, its transform, or the match of the name or tag.

If you connect `Name` or `Tag`, the node cannot know the target before it calculates the graph. Then the node makes a new result after each change in the scene, and the cache of this node does not stay after a restart of the editor.

## Inputs

### Name

GameObject name to search for. Leave empty to search by tag.

### Tag

GameObject tag to search for. Used when Name is empty.

## Outputs

### Angle

Z-axis euler angle of the found mesh rotation.

### Mesh

The found mesh (if any).

### Normal

World-space up vector (normal) of the found mesh.

### Position

World position of the found mesh.

### Scale

Average world scale of the found mesh transform.

