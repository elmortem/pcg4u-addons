# GameObjectsNode

Enable **Data Only** to supply placement data to a converter, BRG Output or Bake Assets.
The node keeps its output rows and removes its previous scene copies.
Leave **Data Only** off to create GameObjects during generation.

A node that generates GameObject instances based on input points and a specified prefab.
If the points have a `scale3` attribute, the node applies this attribute as a non-uniform scale multiplier on the instance.

## Inputs

### Points

List of points through the Points input port

### Prefab

GameObject prefab through the Prefab input port

## Variables

### Enabled

Indicating if the node is enabled

## Outputs

### Results

Outputs the generated GameObject instances through the Results output port

