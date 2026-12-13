# FindTerrainNode

Finds a Terrain in the scene by name or tag and exposes its TerrainData and position.

## Remarks

If more than one active Terrain matches, the node takes the first one in the hierarchy. The order is the scene order, then the sibling index of each object from the root.

The node makes a new result when you change the content of the Terrain, its transform, or the match of the name or tag.

If you connect `Name` or `Tag`, the node cannot know the target before it calculates the graph. Then the node makes a new result when you change any active Terrain in the scene.

## Inputs

### Name

GameObject name to search for. Leave empty to search by tag.

#### Remarks
If empty, the node will search for a GameObject with the tag specified in `Tag`.

### Tag

GameObject tag to search for. Used when Name is empty.

#### Remarks
If Name is empty, the node will search for a GameObject with this tag.

## Outputs

### Position

World position of the found Terrain transform.

#### Remarks
The world position of the found Terrain transform.

### Terrain

Output TerrainData of the found Terrain.

#### Remarks
The TerrainData of the found Terrain.

