# River Valley · Unity HDRP

**[Как вырастить камыш, траву и ежевику с одним материалом](Wetland.md)**

![Вход в дом с галереей](HouseGalleryNear-Detail.png)

В сабграфах HouseGallery, HouseStone и WaterMill найдите узлы Flower boxes и Cooperage and forged hardware. В Valley откройте Placement by surface. Правила 8 и 9 резервируют участки радиусом 5,16 м. Правила случайной посадки с ненулевым Spacing учитывают эти участки. При добавлении дома поставьте его правило перед правилами деревьев.

[Вид с улицы](HouseGallery-Detail.png) · [Вид от реки](lane-Detail.png)

## Открыть и изменить сцену

1. В проекте PCGAddons выберите **Tools → PCG → Examples → Mill Crossing** или **Pine Inlet**. Команда открывает сцену и её граф. Для ручного открытия выберите [Mill Crossing.unity](../../../Assets/Examples/RiverValley/Mill%20Crossing.unity) или [Pine Inlet.unity](../../../Assets/Examples/RiverValley/Pine%20Inlet.unity). Выделите корневой объект PCG и нажмите **Open Graph**.
2. Нажмите **Generate** на панели графа. При первом открытии видны только свет, камера и вода. Переключитесь на вкладку Game для вида с камеры. Для осмотра используйте Scene. Входить в Play Mode не нужно.
3. Откройте сабграф **Valley** или **Inlet**. Измените параметры **Height Patch** для формы земли и **Surface Scatter** для размещения. Вернитесь в основной граф и нажмите **Generate**.
4. Чтобы заменить модель, подключите выход Model другого сабграфа к нужному **Place Scatter Group**. Model Id должен совпадать с Id правила Surface Scatter. Порядок нод не влияет на это соответствие. Чтобы убрать группу, выключите Enabled на ноде и нажмите **Generate**.
5. **Clear** удаляет созданные группы. Свет, камера, вода и граф остаются. Сохраните сцену с результатом, если он нужен сразу после открытия. Для небольшого исходного файла выполните **Clear** перед сохранением. Для правок общей модели сначала сделайте копию её сабграфа, если другая сцена должна сохранить прежнюю модель.

Сцены с именем Landscape в папках Generated содержат старый результат. Они не обновляются при редактировании этих графов. Не открывайте их одновременно с примером. Иначе свет и объекты двух сцен могут накладываться.

## Земля и материалы

**Extend Ground** продолжает край сетки до горизонта. Поле Relief управляет высотой дальних холмов. Размер ближней сетки задаёт Height Patch.

**Blend Ground** переводит номера поверхностей в веса вершин. Blend Passes управляет шириной перехода в шагах сетки. Материал **River Ground** использует HDRP/LayeredLit, четыре слоя и Vertex Color Mode = Multiply. Изменяйте цвет и нормали каждого слоя в материале. Точки расставляются по исходным номерам поверхностей.

| Слой | Поверхность | Текстура |
|---|---|---|
| Base | 36 и остальные без назначения | Трава |
| Layer 1 | 35 | Грунт |
| Layer 2 | 39 | Мощение |
| Layer 3 | 37, 40 | Склоны и берег |

## Вода, деревья и камни

- Выберите **River - HDRP Water** или **Lake - HDRP Water**. Измените скорость и направление течения, волны и поглощение в Water Surface. Положение и размер воды задаёт Transform. При переносе русла передвиньте и воду. В HDRP Asset должна быть включена поддержка Water.
- **Linden** задаёт сечения ствола и крупных ветвей. **Outcrop** задаёт форму камней. Smooth Seams на ноде размещения сглаживает нормали у совпадающих вершин.
- Узлы примера и Shared Group Maker находятся в Assets/Examples/RiverValley. Они нужны этим сценам и поставляются в проекте примеров отдельно от базового пакета Geometry.

## Проверка

На копии Mill Crossing в Unity 2022.3.62f2 с PCG4U 2.0.0 первый Generate занял 25,84 с. Граф сохранил все 51 соединение и разместил 19 жилых домов. Граф создал 3970 объектов. После Clear осталось 0 объектов генератора. Время зависит от редактора и нагрузки. В Pine Inlet первый Generate занял 17,07 с и создал 1591 объект. После Clear осталось 0 объектов. Тесты EditMode входят в PCG.RiverValley.Tests.

## Рендеры из Unity

![Переход грунта в траву без растений](Ground-Blend.png)

![Камни у воды](River-Stones.png)

![Деревня](Mill-Crossing.png)

![Озеро](Pine-Inlet.png)

## Источники

Карты цвета и нормалей, а также HDR-карта неба получены по [лицензии CC0 Poly Haven](https://polyhaven.com/license). Проверены контрольные суммы файлов. [Небо Kloofendal](https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky) и текстуры перечислены ниже. Воду моделирует HDRP. Для листвы использованы карты нормалей из импорта текстур ветвей.

- [rustic_stone_wall](https://polyhaven.com/a/rustic_stone_wall)
- [white_plaster_rough_02](https://polyhaven.com/a/white_plaster_rough_02)
- [clay_roof_tiles_02](https://polyhaven.com/a/clay_roof_tiles_02)
- [weathered_brown_planks](https://polyhaven.com/a/weathered_brown_planks)
- [stony_dirt_path](https://polyhaven.com/a/stony_dirt_path)
- [sparse_grass](https://polyhaven.com/a/sparse_grass)
- [aerial_grass_rock](https://polyhaven.com/a/aerial_grass_rock)
- [bark_brown_02](https://polyhaven.com/a/bark_brown_02)
- [rocky_terrain_02](https://polyhaven.com/a/rocky_terrain_02)
- [worn_brick_wall](https://polyhaven.com/a/worn_brick_wall)
- [roof_slates_02](https://polyhaven.com/a/roof_slates_02)
- [grass_ground](https://polyhaven.com/a/grass_ground)
- [grassy_cobblestone](https://polyhaven.com/a/grassy_cobblestone)
- [rock_face_03](https://polyhaven.com/a/rock_face_03)
