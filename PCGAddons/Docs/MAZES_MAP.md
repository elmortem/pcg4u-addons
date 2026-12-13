# PCG.Mazes — графы и лабиринты

> Аддон PCG4U. Базовые контракты ядра, раскладку папок и чек-лист новой ноды см. в [`PROJECT_MAP.md`](PROJECT_MAP.md).
>
> Установка: `https://github.com/elmortem/pcg4u-addons.git?path=PCGAddons/Packages/PCG.Mazes#com.elmortem.pcg.mazes/<version>`, где `<version>` — значение из `package.json`. Правила веток, версий и тегов — раздел 9 `PROJECT_MAP.md`.

**Структура аддона:** `Scripts/` — рантайм-ноды и опорные типы (asmdef `PCG.Mazes`); `Editor/` — исполнители (asmdef `PCG.Mazes.Editor`). Зависит от `PCG.Splines`, `TriangulationDelone` (Делоне), `Unity.Splines`.

## Ноды

| Нода | Назначение | Input → Output |
|---|---|---|
| `GridGraphNode` | граф-сетка | `Size: Vector2Int, CellSize: Vector2` → `Result: Graph, CenterPoints: PcgPointCloud` |
| `DeloneGraphNode` | граф триангуляции Делоне по точкам | `Points: PcgPointCloud, MinDistance, MinRatio` → `Result: Graph, CenterPoints: PcgPointCloud` |
| `MazeMstGraphNode` | лабиринт через MST (алгоритм Прима) | `Graph, Seed, Disconnected` → `Result: Graph, EndPoints: PcgPointCloud` |
| `GraphMinusGraphNode` | вычитание графов (удаление пересекающихся рёбер) | `Graph, Minus` → `Result: Graph` |
| `GraphToSplineNode` | рёбра графа → bezier-сплайны | `Graph, AutoSmooth` → `Splines: PcgSplineSet` (атрибуты `sourceSplineIndex`, `startJunction`, `endJunction`, `weight`) |

## Опорные типы (`Scripts/Graphs/`)
- `Graph` — контейнер `List<GraphNode>` + `List<GraphEdge>` (методы FindNode/FindEdge/Clear). Это **value-тип, передаваемый между нодами**.
- `GraphNode` — вершина: `Vector2 Point` + список рёбер. `GraphEdge` — ребро (две вершины + `Weight`).
- `GraphBuilder` — `BuildGraph()` (из треугольников Делоне), `BuildGrid()` (из параметров сетки).
- `MazeGenerator` — алгоритм Прима для первой компоненты с исходными весами.
- `Editor/MazeForest` снимает копию топологии, создаёт собственные веса в порядке входных рёбер и обрабатывает независимые компоненты параллельно. В режиме `Forest` выдаёт их по первому индексу вершины. `Error` требует связного графа. `FirstWithWarning` оставляет первую компоненту и показывает остальные оранжевым. Seed равный 0 даёт состояние `0x9E3779B9`. Кнопка New Seed поддерживает Undo. Тесты находятся в `PCG.Mazes.Tests`.
- `GraphGizmoUtility` — отрисовка графа (2D→3D, Y=0) в превью.
