# PCG.Octree — пространственный поиск точек

> Аддон PCG4U. Базовые контракты ядра, раскладку папок и чек-лист новой ноды см. в [`PROJECT_MAP.md`](PROJECT_MAP.md).
>
> Установка: `https://github.com/elmortem/pcg4u-addons.git?path=PCGAddons/Packages/PCG.Octree#com.elmortem.pcg.octree/<version>`, где `<version>` — значение из `package.json`. Правила веток, версий и тегов — раздел 9 `PROJECT_MAP.md`.

**Структура аддона:** `Scripts/` — рантайм-ноды и опорные типы (asmdef `PCG.Octree`); `Editor/` — исполнители (asmdef `PCG.Octree.Editor`); `Tests/Editor/` — EditMode-тесты солверов (asmdef `PCG.Octree.Tests`). Зависит от `Octree` (`com.elmortem.octree`), `Unity.Burst`, `Unity.Mathematics`.

## Ноды

| Нода | Назначение | Input → Output |
|---|---|---|
| `PointsNearPointsOctreeNode` | разделить точки на «есть/нет сосед в радиусе» через Octree | `Points, OtherPoints, Radius, DistanceMode, Coincident, WorldCenter, WorldSize, RemoveThemselves, UseScale` → `Results` (без соседей), `NearPoints` (с соседями) |
| `PruneOverlappingPointsNode` | взаимное разрешение пересечений между слоями инстансов по приоритету портов | `In0..In3` (PointSet), `Radius0..Radius3`, `SelfPrune0..SelfPrune3`, `Overlap` → `Out0..Out3` |
| `PruneSweptSpheresNode` | отбор движущихся сфер по зазору в 3D | `Points, Fixed, RadiusSelector, EndSelector, PrioritySelector, TieSelectors, Clearance` → `Accepted, Rejected, Conflicts` |

**PruneSweptSpheres.** `SweptSphereReader` переводит концы пути в мировые координаты. Радиус и зазор заданы в метрах. `SweptSpherePruner` строит `BoundsOctree<int>`, затем параллельно ищет пересечения капсул и обрабатывает независимые компоненты в порядке приоритета. Строгое сравнение допускает касание. Оба выхода сохраняют элементы, теги и порядок строк. Таблица содержит исходные индексы отклонённой строки и первого принятого препятствия, расстояние и дефицит зазора.

**PruneOverlappingPoints.** Приоритет = индекс порта: `In0` сильнейший, он никогда не прунится об остальные слои (и не прунит себя, пока `SelfPrune0=false`). Эффективный радиус точки = `RadiusN × max(scale.x, scale.z)`. Пара конфликтует, если дистанция XZ меньше `Overlap × (r1 + r2)`. Солвер (`OverlapPruneSolver`) сортирует кандидатов (`PruneCandidate`) по приоритету asc, затем по эффективному радиусу desc, и принимает точку, если она не конфликтует ни с одной уже принятой; поиск соседей — через ту же octree-инфраструктуру, что и `PointsNearPointsOctreeNode`. Выходы раскладывают принятые точки обратно по исходным портам с сохранением атрибутов. Типовое применение — финальное согласование слоёв демки: дома (R5) → деревья (R1.6) → кусты (R0.9) → ground cover (R0.35).

**Область ответственности.** Нода намеренно остаётся радиусной: она отвечает на вопрос «есть ли сосед в радиусе». Прореживание с учётом bounds и приоритета — это `PrunePointsNode` в ядре, а не задача octree-ноды. Переводить `PointsNearPointsOctreeNode` на bounds не нужно — это было бы дублированием ядровой функции.

**PointsNearPointsOctree.** В формате 2 новые ноды используют `DistanceMode=Radius` и `Coincident=ExcludeSameRow`. Проверка трёхмерная, граница включена. При `UseScale` расстояние умножается на модуль масштаба проверяемой точки. При нулевом расстоянии совпадают только равные координаты. Исключается только та же строка того же `PcgElement` в снимке входов. `Include` разрешает все совпадения, `IgnoreEqualPosition` пропускает равные координаты. `PcgOctreeUpgraderV2` переводит старые графы на `LegacyDiameter` (двойной радиус) и `IgnoreEqualPosition`.

`OctreeNeighborSearch` сначала строит `BoundsOctree<int>` по всем внешним соседям и параллельно читает его блоками по 4096 точек через `PcgWorkerScheduler`. Каждый блок использует локальные границы запроса и список кандидатов, точное расстояние проверяется по квадрату длины. При `RemoveThemselves` второй проход в порядке входа проверяет все блоки по одному дереву ранее принятых точек. Внешние соседи остаются неизменными. Порядок рёбер, элементов и строк определяет приоритет.

Исполнитель арендует оба выхода через `RentElement` и публикует их после успешного `AppendRows`. В режиме `Radius` каждый входной элемент даёт пару облаков с его тегами и `@Data`, включая пустую сторону разделения. В режиме `LegacyDiameter` сохраняется одна объединённая пара с метаданными первого входного элемента. Превью показывает куб поиска, точки выбранного выхода и до 64 сфер фактического радиуса. Регрессии покрывает `PointsNearPointsOctreeTests`.
