# PCG.BRG — инстансинг через BatchRendererGroup

Контракты ядра, структура пакетов, установка и правила выпуска описаны в [PROJECT_MAP.md](PROJECT_MAP.md). Пакет `com.elmortem.pcg.brg` зависит от `com.elmortem.brg`. В `Scripts/` находятся типы данных и мейкер, в `Editor/` — исполнители и привязка к редактору. `Playback/` содержит отдельную сборку `BRG.Hierarchy` для показа запечённых блоков в Player.

## Ноды

| Нода | Входы | Результат |
| --- | --- | --- |
| `GameObjectToBrgNode` | `Instances: List<GameObjectInstanceData>*`, `Enabled`, `Prototype`, `ColorSelector`, `CellSize`, `MaxItems`, `ShadowMode` | `Results: List<BrgInstanceData>`, для пространственных блоков — подтип `BrgHierarchyData` |
| `BrgOutputNode`, режим `Points` | `Points: PcgPointCloud*`, один `Prefab` либо `PrefabSelector` с именем колонки `AssetRef` | `Results: List<BrgInstanceData>` в `Result.Instances` |
| `BrgOutputNode`, режим `Batches` | `Batches: List<BrgInstanceData>*` от любого источника | Такой же выход в `Result.Instances` |

У BRG Output общие входы `Enabled`, `Group`, `Memcpy`. Пустое поле шейдера выбирает `Resources/SampleMemcpy.compute` пакета `com.elmortem.brg`. Для источников GameObject с флагом `DataOnly` его следует включить до конвертера, чтобы исключить дубли в сцене. Старые графы сохраняют Single Mesh через `BrgUpgraderV2`. При стандартных настройках этому режиму нужен ровно один активный MeshRenderer, один материал, один submesh и матрица без сдвиговой деформации.

## Иерархия и LOD

1. В [Game Object To BRG](../Packages/PCG.BRG/Documentation~/PCG.BRG/BRG/Game-Object-To-Brg-Node.md) выберите Renderer Hierarchy. `BrgRendererSnapshot` снимает локальные матрицы активных статических MeshRenderer, материалы, пороги одного LODGroup и флаги теней. Для каждой пары submesh и материала получается `BrgPart`. При отсутствии LODGroup используется один уровень. `brgColor` хранит множитель Float4. Пустой селектор даёт белый цвет.
2. `BrgLodPreview` показывает границы по уровням. `BrgDependencies` проверяет матрицы, активность, состав LOD, материалы, шейдеры и версии сеток. `BrgSpatialBlock` делит размещения по мировой сетке XZ. Ограничение блока задают Max Items и ёмкость буфера графического API.
3. Для режима Batches мейкер сохраняет `BrgPlacement`, таблицу частей и общие границы. `BRG.BrgHierarchyRenderer` выбирает видимые блоки и детали для каждого вида камеры и света. Доступны raw и constant buffers. Цвет умножается на `_BaseColor` или `_UnlitColor`. Освобождение ресурсов привязано к отключению компонента. В Player не требуется вычисление графа.
4. `PCG.BRG.Tests.BrgHierarchyTests` проверяет миграцию, три уровня с двумя материалами, трансформы, тени, множитель цвета, общий уровень без LODGroup и диагностику ошибок.

## Реализация

- `BrgGrouping` обеих нод сохраняет порядок первого появления префаба, соединений и строк. В `BrgInstanceData.Points` попадают точка и множитель `scale3`. Метод `GetScale3` уже учитывает равномерный `Point.Scale`.
- `BrgOutputNodeExecutor` реализует `IInstancesNode`. Собственное превью и Generate используют контейнер корня графа и ключ `Address.ToKey()`. `BrgMakerRegistration` подключает мейкер при первой непустой генерации. Версию и пустой успешный результат сохраняет `ResultNodeExecutor`.
- Для стандартного Single Mesh `BrgPrototype` снимает данные единственного MeshRenderer. `BrgSubmission` и `BrgBlock` считают мировую матрицу `host × point × child` через `PcgEditorBridge.RunIndexed`. Цвет белый. Блок содержит до 65 000 строк. Границы и оси видны в превью.
- `BrgInstanceMaker` меняет объекты одного владельца после подготовки, проверки версии и отмены. `Parent` задаёт место контейнера в иерархии. Внешний `BRG.BrgContainer` использует мировые TRS из `Items`, без матрицы контейнера. При сборке `PcgBuildPreprocessor` удаляет временный мейкер и `PcgComponent`. Сохраняются контейнеры, меши, материалы, шейдер и массивы Items.

Тесты EditMode находятся в `PCG.BRG.Tests.BrgOutputTests`. В PlayMode сборка `PCG.BRG.PlayMode.Tests` проверяет копирование данных на GPU и работу двух контейнеров после удаления мейкера. См. [справку BRG Output](../Packages/PCG.BRG/Documentation~/PCG.BRG/BRG/Brg-Output-Node.md).
