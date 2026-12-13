# First Scene · Грибы на бревне

![Living Log in Unity](FirstScene.png)

[English instructions](#english--mushrooms-on-a-fallen-log)

Вы соберёте лесную поляну из двух графов. Один выращивает грибы на верхней стороне бревна, другой засаживает травой землю. Поверните бревно, и граф заново найдёт верх по отношению к миру. Верните бревно в исходное положение, и посадка повторится.

## Начните здесь

В Unity откройте новую 3D-сцену с источником света. Останьтесь в режиме редактирования. Откройте **Tools → PCG → First Scene**. Для урока нужны сетки, атлас и карта нормалей из `Assets/Plugins/PCG4U/Examples/LivingLog`. Дополнения, Terrain и внешние программы не нужны.

1. Выберите оттенок гриба и нажмите **Создать гриб**. Внизу нажмите **ChestnutCap** и рассмотрите его в Inspector. В `Assets/First Woodland` появились ваш материал и префаб.
2. Нажмите **Создать бревно**. **FallenTrunk** остаётся отдельным префабом. В этом уроке у каждого объекта одна сетка и один материал. Все они используют общий атлас и карту нормалей.
3. Оставьте центр бревна и 185 точек по умолчанию. Нажмите **Разместить и сгенерировать**. В Scene зажмите Alt и левую кнопку мыши и загляните под бревно. Грибы растут со всех сторон. Нажмите **Граф бревна** и найдите связь `Mesh Surface.Results → Game Objects.Points`.
4. Выберите угол 39° и интервал 0,176 м. Нажмите **Вставить узлы и обновить**. Теперь снизу пусто. Сравните число грибов до и после. **Граф бревна** покажет новые узлы, **Найти в сцене** вернёт вид на бревно.
5. Нажмите **Сохранить Living Log**. Вариант префаба хранит ссылку на FallenTrunk и граф со ссылкой на ChestnutCap. Грибы создаются на экземпляре в сцене. Исходные префабы можно использовать отдельно.
6. В Scene нажмите **E** и прокрутите бревно вокруг продольной оси. Отпустите мышь и дождитесь **Auto Generate**. Можно также нажать **Повернуть на 110° и обновить**. Проверьте, что ножки снова направлены вверх. Выберите число кандидатов для травы и нажмите **Собрать поляну**. Нажмите **Ctrl+S** или **Cmd+S** и сохраните сцену.

Повторите опыт. Перетащите **Living Log** из Project ещё раз, сдвиньте его по X или Z и установите Y примерно на 0,27 м выше земли. В Inspector выберите **Open Graph → Generate**. Теперь у каждого бревна свой рисунок. Сохраните сцену после генерации. **Auto Generate** работает в редакторе. В сборку попадут сохранённые объекты.

## Как собрать такой граф самостоятельно

Перетащите **FallenTrunk** в сцену. В Inspector нажмите **Add Component** и добавьте **Game Object Instance Maker**, затем **Pcg Component**. В поле **Parent** укажите это бревно. Проверьте список компонентов для создания объектов в **Pcg Component**. Нажмите **Open Graph**. Добавляйте узлы через контекстное меню графа. В цепочке ниже соединяйте **Results** каждого узла со входом **Points** следующего.

`Mesh Surface → Points By Slope → Poisson Points → Change Normal → Change Scale → Game Objects`

| Узел | Настройки | Что изменится |
| --- | --- | --- |
| Mesh Surface | Mesh = FallenTrunk из Examples/LivingLog, Projection Mode = Polygons, Point Mode = Surface Random, Count = 185 | Позиции будут на реальных треугольниках коры |
| Points By Slope | Min Angle = 0, Max Angle = 39 | Меньший угол оставит более узкую полосу |
| Poisson Points | Min Distance = 0,176 | При большей дистанции вырастет меньше грибов |
| Change Normal | Mode = Set | Ножки будут направлены по заданному вектору |
| Change Scale | Mode = Set, Min = 0,63, Max = 1,27, Seed = 741 | Маленькие и крупные грибы перемешаются |
| Game Objects | Prefab = ваш ChestnutCap | На точках появятся префабы |

Соедините **Game Objects.Results → Result.Instances**. Добавьте **Host Frame**. У него два выхода.

* Подключите **Pose Seed** ко входу **Mesh Surface.Seed**. Положение и поворот бревна задают рисунок. Изменение **Host Frame.Seed** даст другой вариант при том же положении.
* Подключите **World Up** к **Points By Slope.Up** и к обоим входам **Change Normal.Direction Min**, **Change Normal.Direction Max**. Направление вверх остаётся мировым, даже когда локальная ось Y бревна смотрит вниз.

Нажмите **Generate**, затем включите **Auto Generate** в Inspector бревна. Для практики замените **ChestnutCap** своим префабом. Его опорная точка должна быть у основания, а рост направлен по локальной оси +Y. Оставьте масштаб бревна равномерным.

В **Графе поляны** найдите **Change Angle**. Он поворачивает пучки травы, а **Change Scale** меняет размер. Попробуйте изменить **Min Distance** с 0,22 на 0,35 и нажмите **Generate**. Изменится только трава. **Clear** убирает созданные выбранным графом объекты. Чтобы их вернуть, нажмите **Generate**.

Если окно было закрыто, уже созданные префабы останутся в Project. Продолжайте через **Open Graph** соответствующего объекта в Inspector. Новый урок использует новую папку. Для запуска в другом проекте перенесите также исходные сетки и атлас.

## English · Mushrooms on a fallen log

Open an empty 3D scene with a light, stay in Edit Mode and choose **Tools → PCG → First Scene**. Click **EN**. Keep `Assets/Plugins/PCG4U/Examples/LivingLog` installed. No add-ons, Unity Terrain or extra art tools are needed.

1. Choose a mushroom tint and click **Create mushroom**. Click **ChestnutCap** to inspect your new prefab and material in `Assets/First Woodland`.
2. Click **Create log**. This makes a separate **FallenTrunk** prefab. Each mesh uses a single material. All meshes share one color atlas and one normal map.
3. Keep 185 candidate points and click **Place and generate**. Orbit under the log with Alt + left drag. Mushrooms grow on every side. Click **Log graph** and find `Mesh Surface.Results → Game Objects.Points`.
4. Set the angle to 39° and spacing to 0.176 m. Click **Insert nodes and refresh**. Compare the counts. Click **Frame in Scene** to check the underside again. It should be bare.
5. Click **Save Living Log**. The prefab variant keeps the base log plus a graph that references ChestnutCap. Generated mushrooms belong to individual scene instances.
6. Press **E** in the Scene view and roll the log along its length. Pause for **Auto Generate**, or click **Roll 110° and refresh**. Check that all stems point up. Choose the grass candidate count and click **Build clearing**. Save with **Ctrl+S** or **Cmd+S**.

Drag **Living Log** into the scene again, offset it in X or Z, set Y about 0.27 m above the ground and click **Open Graph → Generate** on the new instance. The two logs should have different patterns. Save again. Automatic regeneration runs in Edit Mode. Builds use the saved objects.

### Rebuild the graph by hand

Drag **FallenTrunk** into the scene. In **Add Component**, add **Game Object Instance Maker** followed by **Pcg Component**. Set the maker's **Parent** to this log and check that the PCG component lists the maker. Click **Open Graph** and add the following nodes from the graph context menu. Link each **Results** output to the next **Points** input.

`Mesh Surface → Points By Slope → Poisson Points → Change Normal → Change Scale → Game Objects`

| Node | Settings |
| --- | --- |
| Mesh Surface | Mesh = FallenTrunk mesh from Examples/LivingLog, Projection Mode = Polygons, Point Mode = Surface Random, Count = 185 |
| Points By Slope | Min Angle = 0, Max Angle = 39 |
| Poisson Points | Min Distance = 0.176 |
| Change Normal | Mode = Set |
| Change Scale | Mode = Set, Min = 0.63, Max = 1.27, Seed = 741 |
| Game Objects | Prefab = your ChestnutCap |

Connect **Game Objects.Results → Result.Instances**. Add **Host Frame** and connect both outputs.

* **Pose Seed → Mesh Surface.Seed** changes the pattern as the log moves or turns. Restore the same pose and seed to repeat a pattern.
* Connect **World Up** to **Points By Slope.Up**, **Change Normal.Direction Min** and **Change Normal.Direction Max**. This expresses world up in log space, even when local Y points down.

Click **Generate**. Enable **Auto Generate** on the log in the Inspector. Try replacing ChestnutCap with a prefab whose pivot is at the base and local +Y points up. Keep the log's scale uniform.

Click **Clearing graph**, increase **Poisson Points.Min Distance** from 0.22 to 0.35 and click **Generate**. Only grass density changes. **Clear** removes the selected graph's output. **Generate** restores it. If you closed the lesson window, your prefabs remain in Project and **Open Graph** on each scene instance lets you keep editing. A new lesson uses another folder.
