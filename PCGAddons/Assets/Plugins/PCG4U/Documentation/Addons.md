# PCG4U add-ons

## Установка

Для [первой сцены](FirstScene.md) достаточно ядра. Аддоны нужны для дополнительных узлов.

1. Выберите комплект для своей версии Unity. Импортируйте `PCG4U-2.0.0.unitypackage` через **Assets → Import Package → Custom Package**. Завершите настройку UniTask и Unity Collections. Для внешних зависимостей может потребоваться интернет.
2. Тем же способом импортируйте `PCG4U-Extras-2.0.0.unitypackage` из этого комплекта. Он добавит локальные архивы в `Assets/PCG4UExtras`. Можно импортировать отдельные пакеты, если включить все их зависимости.
3. Откройте **Tools → PCG → Extras...**. В строке нужного аддона нажмите **Local**. Дождитесь **Installed**. Например, для растений выберите **PCG Geometry**. Установщик добавит необходимые Splines, Mazes, Polygons и Sweep из комплекта.
4. При обновлении импортируйте новое ядро и Extras из одного комплекта. В окне **Extras** нажмите **Update** для установленных аддонов, у которых изменилась версия. Для перехода с 0.1.0 или 0.1.1 на 0.1.2 обновите Geometry, Grammar и Terrain, если они установлены. Проверьте графы по [инструкции миграции](Migration.md).

При сообщении **Missing** импортируйте соответствующий Extras и повторите установку. Храните папку `Packages/PCG4UArchives~` вместе с `Packages/manifest.json` и `Packages/packages-lock.json` в системе контроля версий. Unity использует указанные в манифесте локальные архивы при открытии проекта на другом компьютере.

## Installation

The [first scene](FirstScene.md) uses the core package only.

1. Select the distribution for your Unity editor. Use **Assets → Import Package → Custom Package** to import `PCG4U-2.0.0.unitypackage`. Complete the UniTask and Unity Collections setup. External dependencies can require Internet access.
2. Import `PCG4U-Extras-2.0.0.unitypackage` from the same distribution. It adds local archives to `Assets/PCG4UExtras`. For individual packages, include all their dependency archives.
3. Open **Tools → PCG → Extras...**. Click **Local** on the required add-on. Wait for **Installed**. For example, **PCG Geometry** installs Splines, Mazes, Polygons and Sweep from the bundle.
4. To upgrade, import the new core and matching Extras. Click **Update** for each installed add-on that has a new version. When upgrading from 0.1.0 or 0.1.1 to 0.1.2, check Geometry, Grammar and Terrain. Follow the [migration guide](Migration.md).

If a local archive is missing, import the matching Extras package and try again. Commit `Packages/PCG4UArchives~`, `Packages/manifest.json` and `Packages/packages-lock.json` together. Other computers need the local archives that the manifest references.

## Available add-ons

| Add-on | Use |
| --- | --- |
| Splines | Create, sample and edit Unity splines. |
| Mazes | Build graphs and mazes. Convert paths to splines. |
| Polygons | Construct regions and work with boundaries. |
| Sweep | Sweep profiles along paths. |
| Geometry | Build meshes, assign surfaces and optimize geometry. |
| Grammar | Subdivide regions and repeat modules with rules. |
| Terrain | Compose terrain layers and write terrain tiles. |
| Octree | Query point sets and prune overlaps. |
| Sprite Shapes | Place 2D Sprite Shapes. |
| BRG | Render instances with BatchRendererGroup. |
| MCP | Connect graph tools through the Model Context Protocol. |

See the `Documentation~` folder of each package for its node reference when available.
