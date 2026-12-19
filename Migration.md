# Migration.md — QBLASTER: перенос с Godot 4.8 на Unity

> **Статус:** аудит текущего проекта и план переноса.
> **Источник:** `C:\qblaster\qblaster`, git-ветка `main`, коммит `be0ba905c9061fae26973fc46061f38a3cda43a6`.
> **Дата аудита:** 2026-12-13.
> **Целевой движок:** Unity 6 LTS + URP (если команда уже работает на Unity 2022.3 LTS — допустимо, но не Built-in Render Pipeline).
> **Принцип:** это не дословный перенос GDScript в C#, а перенос **поведения, чисел, сцен, ассетов и пользовательских ощущений**. Godot-проект остаётся эталоном до полного паритета.

---

## 1. Как пользоваться этим документом

1. Проект разбит на **9 модулей**. Модуль = одна крупная итерация/промпт, а не весь порт.
2. Модули идут **строго по зависимостям**: нельзя делать HUD раньше игрока, а финальные сцены — раньше оружия и эффектов.
3. В каждом модуле есть:
   - цель и границы;
   - файлы-источники;
   - что именно переносить;
   - рекомендуемая архитектура Unity;
   - критерии готовности (DoD);
   - что в этом модуле делать нельзя.
4. Источник истины при конфликтах:
   - **код `scripts/` и сцены `scenes/`** — текущее фактическое поведение;
   - **`README.md`** — описание замысла, но он местами устарел (см. раздел 13);
   - **`docs/screenshots/gameplay.png`** — визуальный ориентир.
5. Не копируйте координаты, повороты и знаки осей из Godot «как есть». В Unity другая система координат (см. 4.4).
6. Не переносите `.godot/`, `.import`-файлы, `export_presets.cfg` и бинарный `assets/player_animations.res`. Это служебные/сгенерированные артефакты Godot.

### Рекомендуемый шаблон задания на каждый модуль

> Работаем только над модулем N из `Migration.md`. Сначала покажи план изменений и список файлов, потом реализуй. Не добавляй функции, которых нет в Godot-версии, кроме явно указанных технических замен. В конце перечисли: что сделано, какие числа/анимации/размеры перенесены, что не удалось проверить, и какие расхождения с оригиналом остались.

---

## 2. Паспорт проекта

| Параметр | Значение |
|---|---|
| Название | QBLASTER / qblaster |
| Версия | 2.0 (в README — `V(20)`) |
| Жанр | мобильный арена-шутер / тренировочный тир от третьего лица |
| Движок-источник | Godot 4.8, Mobile renderer |
| Физика | Jolt Physics |
| Главная сцена | `res://scenes/main_menu.tscn` |
| Игровая сцена | `res://scenes/main.tscn` |
| Дополнительный режим | `res://scenes/arsenal.tscn` — галерея-тир |
| Автозагрузки | `GameSettings`, `EffectPool` |
| Разрешение | 1280×720 reference, stretch `canvas_items`, aspect `expand` |
| Ориентация | задумана landscape; в `project.godot` явно не задана — см. расхождения |
| Целевые платформы | Windows Desktop x86_64, Android (armeabi-v7a + arm64-v8a) |
| Язык интерфейса | русский + английские технические надписи |
| Сеть | отсутствует; есть только заготовка `InputFrame` |
| Игровой цикл | меню → выбор команды → тренировочная арена с манекенами и турелью → смерть/респавн → выход; отдельно арсенал |
| Матч/победа/счёт | отсутствуют |
| Прогресс/экономика | отсутствуют; верхняя панель меню — декоративная |

### 2.1. Что уже реализовано

- Контроллер игрока от третьего лица: бег, страйфы, движение назад, прыжок с coyote time и jump buffer, гравитация.
- Камера через плечо с FOV 84, столкновением со стенами и скрытием модели при приближении к препятствию.
- Анимации: idle, walk, run, strafe left/right, backwards, jump start/air/land, плавные кроссфейды и синхронизация фазы шага.
- Выбор команды BLUE/RED, смена модели игрока и спавн трёх командных манекенов.
- Три реально настроенных оружия: B (пистолет), A (ПП), C (3ПП); ещё пять слотов D–H — заглушки.
- Инвентарь на 8 слотов, патроны, бесконечный B, автоэкипировка при подборе, fallback на B при нуле патронов.
- Хитскан-стрельба, разброс, burst-стрельба, трассеры, вспышки, искры, декали, цифры урона, звуки B.
- Три манекена с 100 HP, уроном, хедшотами (косметический флаг), смертью, эффектом robot_blow и респавном через 10 секунд.
- Настенная турель: выстрел раз в 3 секунды, 21 урон, красный трассер.
- Здоровье игрока 100 HP, смерть, камера смерти, таймер 5 секунд, респавн.
- HUD: прицел с хитмаркером, HP-бар, хотбар с 3D-превью, мобильные джойстик/JUMP/FIRE, выбор команды, таймер смерти, виньетка низкого HP, overlay производительности.
- Меню: живая 3D-сцена с героем, настройки из 4 вкладок, редактор положения кнопок, панель разработчика, бенчмарк.
- Арсенал: 8 мишеней, 8 пьедесталов, 3 пушки, возврат через 8 секунд.
- Пул эффектов, замороженные 3D-превью оружия, адаптивное разрешение, автоопределение качества, лимиты FPS, тени, сглаживание, шина Gameplay с EQ/компрессором/ревербом.

### 2.2. Чего в проекте нет

- Реальной сетевой игры, матчмейкинга, сервера, снапшотов, реконсиляции.
- Экрана друзей — только заглушка с текстом «появится в следующем обновлении».
- Вкладки «СЕТЕВОЙ РЕЖИМ» — она пустая.
- Счёта, победы/поражения, deathmatch-логики, волн, таймера матча.
- AI-противников; манекены не двигаются и не стреляют.
- Перезарядки, ADS/прицеливания, анимации смены оружия, отдачи камеры.
- Звуков для A, C, турели, попаданий, смерти, UI и шагов. Есть только 3 WAV для B.
- Мобильного геймпада, переназначения клавиш, safe area/вырезов.
- Паузы, экрана выхода из матча, подтверждения выхода.
- Локализации как системы; строки захардкожены.
- Сохранения прогресса, открытий, валюты.
- iOS-пресета экспорта.
- Headshot-урона: хедшот только меняет цвет прицела на 0.03 с.
- Полноценной сети: `simulate()` пока вызывает физику Godot, а не чистый детерминированный код.

---

## 3. Карта проекта

| Путь | Что внутри | Что делать при переносе |
|---|---|---|
| `.godot/` | кэш импорта, editor state | игнорировать |
| `.gitattributes`, `.editorconfig` | LF, UTF-8 | перенести правила в репозиторий Unity |
| `project.godot` | настройки, ввод, слои, рендер | источник для модуля 1 |
| `export_presets.cfg` | Windows/Android, локальные пути и debug-keystore | не коммитить; пересоздать в Unity |
| `icon.svg` | иконка 128×128 | импортировать/пересобрать в PNG для Unity |
| `LilitaOne-Regular.ttf` | основной display-шрифт | TMP Font Asset |
| `README.md` | описание проекта | читать вместе с разделом 9 |
| `docs/screenshots/gameplay.png` | скриншот | визуальный ориентир |
| `assets/player_animations.res` | сгенерированная Godot AnimationLibrary | не переносить; пересобрать из исходных FBX |
| `assets/materials/*.gdshader` | 4 шейдера | 1 UI-шейдер обязателен, 3 spatial — только для legacy-арены |
| `assets/fonts/RussoOne-Regular.ttf` | шрифт меню/кириллица | TMP Font Asset |
| `2deffects/` | 7 PNG-листов эффектов + JSON-исходники | 3 листа нужны в runtime, остальные — архив/референс |
| `blastersModel/` | 19 моделей в 5 форматах + изометрия/сайд-рендеры | брать FBX; остальное не импортировать без нужды |
| `KayKit_Character_Animations_1.1/` | манекены, 2 цветные модели, 14 rig-файлов анимаций | брать FBX и только 9 клипов |
| `KayKit_Prototype_Bits_1.1_FREE/` | сборный level kit, включая `fbx(unity)` | брать `fbx(unity)` для 7 используемых моделей |
| `scenes/` | 34 сцены | источник структуры и трансформов |
| `scripts/` | 35 GDScript-файлов | источник поведения |
| `sounds/guns/BlasterB/` | 3 WAV | импортировать как 3D one-shot |
| `tools/` | 5 генераторов/бенчмарк | 2 генератора сцен и генератор оружия не переносить как runtime; бенчмарк — да |
| `scenes/levels/arena.tscn` | старая арена с кастомными шейдерами | не использовать в MVP; см. 9.1 |
| `scenes/levels/arena_bits.tscn` | активная арена | основа игровой сцены |

### 3.1. Счётчики

- 35 скриптов.
- 34 сцены: 14 оружий A–N, 7 эффектов, 4 prop-сцены, 2 pickup, 2 уровня, 1 игрок, 1 главное меню, 1 main, 1 арсенал, 1 мишень арсенала.
- 5 инструментов.
- 3 звуковых файла.
- 4 шейдера.
- 7 PNG-листов эффектов.
- 2 шрифта.
- 14 моделей бластеров + clipA + 2 foam-пули + 2 target-модели (в 5 форматах каждая).

---

## 4. Ключевые технические решения до старта

### 4.1. Unity-стек

- Unity 6 LTS, URP, Linear color space, IL2CPP.
- Input System (новый), uGUI + TextMeshPro. UI Toolkit для рантайм-HUD не брать: слишком много кастомной отрисовки и мобильных жестов.
- Без Cinemachine в первом проходе: камера с ShapeCast и backstop-лучом проще и точнее переносится своим контроллером.
- Без Addressables/ECS/DOTS: проект маленький, синхронная загрузка ближе к оригиналу.
- Без сторонних tween-библиотек, если команда не использует их постоянно: хватит корутин/`AnimationCurve`.
- Generic-rig для персонажа, не Humanoid: у KayKit нестандартные имена костей (`hand.r`, `upperarm.r`), и сокет оружия завязан на них.
- Тесты: Unity Test Framework, EditMode + PlayMode.

### 4.2. Слои и маски

В Godot:

- layer 1 — `player`;
- layer 2 — `world`;
- layer 3 (значение 4) — `camera_blocker`;
- игрок: `collision_layer = 1`, `collision_mask = 2`;
- статичный мир, манекены, мишени арсенала: слой 2;
- пули: маска 2, игрок исключается вручную;
- турель: маска 1+2;
- камера: маска 2 (см. расхождение 9.2);
- pickup-триггеры: слой 0, маска 1.

В Unity завести именованные слои 8–11:

- `Player` = 8
- `World` = 9
- `CameraBlocker` = 10
- `Pickup` = 11

и пересчитать все маски. Не использовать встроенные 1/2/3, чтобы не конфликтовать с `TransparentFX`, `Ignore Raycast` и `Water`.

### 4.3. Физика и тик

- Godot physics tick по умолчанию 60 Гц; в Unity `Time.fixedDeltaTime = 1f / 60f`.
- Движение игрока — собственный `PlayerMotor` на `CharacterController`, без Rigidbody.
- Гравитация игрока задаётся вручную (`18 м/с²`), а не `Physics.gravity`.
- Для будущей сети симуляция должна быть отделена от камеры, анимации и UI. `CharacterController` — временное решение: для настоящего авторитарного сервера понадобится либо серверный PhysX, либо чистый кинематический резолвер коллизий.
- Не полагаться на `CharacterController.isGrounded` без страховки: делать дополнительную проверку сферой/лучом вниз.

### 4.4. Системы координат

Godot: Y-up, **forward = −Z**, right-handed.
Unity: Y-up, **forward = +Z**, left-handed.

Практические правила:

1. Не копировать `Transform3D` и `Basis` из `.tscn` в Unity-префабы.
2. Для проверки сделать `AxisProbe`-сцену: куб 1 м, красная стрелка +X, зелёная +Y, синяя +Z, и сравнить с Godot.
3. Для грубого переноса позиций уровня использовать одну согласованную конверсию, например `Unity = (g.x, g.y, -g.z)`, и **отдельно** проверять повороты. Не смешивать разные конверсии в одном проекте.
4. Отрицательные масштабы Godot (`VisualRoot` игрока `(-1, 1, -1)`, герой меню `(-1.08, 1.08, -1.08)`) **не переносить**. Это костыли под ориентацию импортированной модели; в Unity использовать нормальный масштаб и разворот модели/пивота.
5. Камера Godot смотрит в −Z, поэтому её локальное смещение `(1.25, 0.35, 3.3)` — это «назад». В Unity камера смотрит в +Z, поэтому локальное смещение будет `(1.25, 0.35, -3.3)`.
6. Маркеры оружия и оси рук калибровать заново в Unity. Не переносить `weapon_forward_axis` и `weapon_up_axis` как готовые значения — они калибровались под Idle_A в Godot.

### 4.5. Форматы ассетов

- **Prototype Bits:** использовать `KayKit_Prototype_Bits_1.1_FREE/Assets/fbx(unity)/*.fbx`. Это уже подготовленные для Unity FBX. Не импортировать одновременно `fbx`, `gltf`, `obj` — будут дубли и рассинхрон материалов.
- **Бластеры:** использовать `blastersModel/Models/FBX format/blasterA..H.fbx`. GLB/DAE/OBJ/STL — альтернативные форматы, не импортировать все.
- **Персонажи:** `Mannequin_Medium.fbx`, а для синей/красной модели — либо `bluedygreen_manny.glb`/`redyelow_manny.glb` через glTF-импортёр, либо (предпочтительно) собрать варианты из `Mannequin_Medium.fbx` + `bluedygreen_manny_mannequin_texture.png`/`redyelow_manny_mannequin_texture.png`. Второй путь даёт один скелет и один Avatar.
- **Анимации:** FBX из `Animations/fbx/Rig_Medium/`: `General`, `MovementBasic`, `MovementAdvanced`. Исходный FPS — 30.
- **Спрайты эффектов:** PNG, сетки кадров из соседних JSON.
- **Шрифты:** TTF → TMP Font Asset. Обязательно проверить кириллицу.

### 4.6. Архитектура Unity

Рекомендуемое разделение:

- `GameServices` (persistent): `SettingsService`, `AudioService`, `EffectService`, `SaveService`, `SceneLoader`.
- `Weapons`: `WeaponDefinition` (ScriptableObject), `WeaponInventory`, `WeaponView`, `WeaponMount`, `PlayerWeaponController`.
- `Combat`: `Health`, `Damageable`, `TeamMember`, `HitscanService`, `ImpactService`.
- `Player`: `PlayerMotor`, `PlayerInput`, `PlayerCamera`, `PlayerAnimation`, `PlayerLifecycle`.
- `UI`: `HudController`, `CrosshairView`, `HealthView`, `WeaponHotbarView`, `MobileControlsView`, `TeamSelectView`, `DeathView`, `SettingsView`, `MainMenuView`, `ArsenalView`.
- `Level`: `ArenaFlow`, `ArsenalFlow`, `MannequinSpawner`, `WallGun`, `WeaponPickup`.
- `Effects`: `PooledEffect`, `TracerEffect`, `SpriteSheetEffect`, `ImpactFlashEffect`, `BulletHoleEffect`, `DamageNumberEffect`.
- `Benchmark`: `BenchmarkRunner`, `BenchmarkReport`.

Связи — через C#-события и интерфейсы, не через `SendMessage`/строковые вызовы. Строковые `has_method`/`call` из Godot заменяются на явные интерфейсы (`IDamageable`, `ITeamMember`, `IWeaponCollector`).

### 4.7. Что считать паритетом

Паритет — это не «код выглядит похоже», а:

- те же тайминги (секунды, интервалы, задержки);
- те же числа (урон, HP, скорости, углы, дистанции);
- те же состояния и переходы (смерть/респавн, подбор, fallback, burst);
- те же сцены и расположение объектов;
- те же ощущения камеры и управления;
- те же визуальные эффекты по длительности/размеру/цвету;
- сохранение настроек и их применение после перезапуска.

---

## 5. Порядок модулей

| № | Модуль | Результат | Зависит от | Объём |
|---|---|---|---|---|
| 1 | Фундамент Unity | Пустой Unity-проект с настройками, слоями, вводом, сервисами настроек/звука, сборкой | — | S |
| 2 | Контент и префабы | Все модели, анимации, шрифты, спрайты, звуки, оружие и окружение импортированы и проверены | 1 | M |
| 3 | Игрок и камера | Полноценное движение, камера, анимации, команда, здоровье, смерть/респавн | 1, 2 | L |
| 4 | Оружие и стрельба | Инвентарь, привязка оружия, стрельба, патроны, burst, попадания, звук B | 3 | L |
| 5 | Цели и урон | Манекены, менеджер спавна, турель, мишени арсенала, pickup-логика | 3, 4 | M |
| 6 | Эффекты и аудио | Трассеры, вспышки, искры, декали, цифры урона, robot_blow, пул, шина Gameplay | 4, 5 | M |
| 7 | HUD и мобильное управление | Прицел, HP, хотбар, джойстик, JUMP, FIRE, таймер смерти, виньетка, layout editor | 3, 4, 5, 6 | L |
| 8 | Меню и настройки | Главное меню, 4 вкладки настроек, качество/тени/AA/FPS, панель разработчика | 1–7 | L |
| 9 | Сцены и режимы | Main, арсенал, выбор команды, death flow, переходы, интеграция уровней | 1–8 | M |

Почему HUD не в начале: до стабильного игрока, оружия и урона невозможно проверить прицел, хотбар и мобильные жесты. До модуля 7 используется временный debug-HUD (текст + кнопки), который затем удаляется.

---

## 6. Модули

## Модуль 1. Фундамент Unity

**Цель:** пустой, но правильно настроенный Unity-проект, в котором уже живут настройки, ввод, слои, звуковые шины и базовые сервисы. Игрового кода ещё нет.

**Источники:**
- `project.godot` — весь файл, особенно `[display]`, `[gui]`, `[input]`, `[input_devices]`, `[layer_names]`, `[physics]`, `[rendering]`.
- `export_presets.cfg` — Windows/Android-параметры.
- `scripts/game_settings.gd` — сервис настроек, шина Gameplay, качество (часть логики будет использовать модуль 8).
- `README.md` — разделы «Запуск», «Главное меню и настройки», «Оптимизация».
- `icon.svg`, `LilitaOne-Regular.ttf`, `assets/fonts/RussoOne-Regular.ttf`.

### 1.1. Проект и платформы

- Название продукта: `QBLASTER`.
- Версия: `2.0`; Android versionCode `1` (как в `export_presets.cfg`).
- Android package: `com.qblaster.game`.
- Ориентация: landscape left/right, портрет запрещён. В Godot это не задано явно, но README и весь UI рассчитаны на landscape.
- Windows: x86_64, D3D12 предпочтительно; Android: IL2CPP, ARM64 + при необходимости ARMv7, Vulkan/GLES3.
- Разрешение reference: 1280×720. CanvasScaler: `Scale With Screen Size`, reference 1280×720, match 0.5 (или адаптивная схема с safe area).
- Цветовое пространство: Linear.
- URP Asset: Mobile-профиль, без HDR по умолчанию, без SSAO/SSR/тяжёлого bloom.
- Скриптовый бэкенд: IL2CPP для релиза.
- Ввести `Application.targetFrameRate = -1` для «без ограничений», VSync выключен.

### 1.2. Слои, маски, физика

- Создать слои `Player` (8), `World` (9), `CameraBlocker` (10), `Pickup` (11).
- Collision matrix:
  - Player ↔ World: да.
  - Player ↔ CameraBlocker: нет.
  - Player ↔ Player: пока не нужно.
  - Camera blocker участвует только в запросах камеры (если решим сохранить задумку — см. 13.2).
  - Pickup — триггер, обнаруживает Player.
- `Physics.queriesHitTriggers = false` (лучше контролировать явно).
- Fixed timestep 1/60.
- `Physics.gravity` не использовать для игрока; гравитация игрока — своя.

### 1.3. Ввод

Создать Input Actions:

| Action | Тип | Привязки |
|---|---|---|
| `Move` | Vector2 | WASD / стрелки, composite 2D |
| `Look` | Vector2/Delta | мышь с зажатой ЛКМ (drag), touch drag |
| `Jump` | Button | Space, кнопка JUMP |
| `Fire` | Button | кнопка FIRE; для отладки — опциональная клавиша только в редакторе |
| `Cancel` | Button | Escape; Android back |

Важно:

- В Godot `mouse` эмулирует touch (`emulate_touch_from_mouse=true`). Поэтому в оригинале ЛКМ + drag = обзор, а не стрельба. В Unity удобнее сделать отдельный `Look` по drag ЛКМ и **не** назначать ЛКМ на огонь по умолчанию; иначе изменится управление на ПК.
- Мобильные кнопки не должны идти через UI-фокус: они пишут напрямую в `PlayerInput` (см. модуль 7), как `MobileControls` в Godot.
- `Input.simulateMouseWithTouches = false`, чтобы не было двойных событий.
- Для uGUI — `InputSystemUIInputModule`.
- Поддержать 3 одновременных касания: движение, обзор, огонь/прыжок.

### 1.4. Сервис настроек

Создать `SettingsService` как persistent-синглтон (Boot-сцена или `RuntimeInitializeOnLoadMethod`). Он должен хранить **все** ключи оригинала уже сейчас, даже если UI появится в модуле 8:

```text
look_sensitivity = 1.0                  [0.25 .. 2.5]
crosshair_length = 7.0                  [3 .. 24]
crosshair_thickness = 2.0               [1 .. 8]
crosshair_gap = 7.0                     [0 .. 24]
crosshair_color = (0.85, 0.98, 1.0, 0.8)
graphics_quality = автоопределение      [0 .. 3]
shadow_quality = 1 mobile / 2 desktop   [0 .. 3]
antialiasing = 0 mobile / 1 desktop     [0 .. 3]
fps_limit = 60 mobile / 0 desktop       [0, 30, 60, 90]
master_volume = 1.0                     [0 .. 1]
show_fps = false
dev_show_polygons = false
dev_show_objects = false
adaptive_resolution = true              (не сохраняется в Godot)
control_positions = joystick/jump/fire = (-1, -1)
```

- Формат хранения: JSON в `Application.persistentDataPath`, с `schemaVersion`. Не использовать `PlayerPrefs` для десятков связанных настроек.
- Каждый setter: clamp → сохранить → событие `Changed`.
- Загружать при старте, применять графику/аудио/FPS.
- Импорт старого `user://settings.cfg` — опционально; ключи описаны в Приложении C.

### 1.5. Аудио-шины

- `Master` → `Gameplay`.
- Громкость Master: `20 * log10(clamp(v, 0.0001, 1))` дБ, mute при `v <= 0.001`.
- `Gameplay`:
  - EQ: 6 полос, gains `[-4, -2, +1, +1, +2, +1]` дБ. В Unity ParamEQ 3-полосный; аппроксимировать двумя ParamEQ или задокументировать отклонение.
  - Compressor: threshold −14 дБ, ratio 3, gain 2 дБ, attack 5 мс, release 120 мс, mix 1.
  - Reverb: room 0.58, damping 0.45, spread 0.8, highpass 0.3, dry 0.86, wet 0.24, predelay 20 мс, feedback 0.3.
- Пока не включать эффекты, но структуру групп создать сразу.

### 1.6. Структура проекта

```text
Assets/
  _Project/
    Art/
      Characters/
      Weapons/
      Environment/
      Effects/
      Fonts/
      Materials/
    Audio/
    Prefabs/
    Scenes/
    Scripts/
      Core/
      Player/
      Weapons/
      Combat/
      Effects/
      UI/
      Level/
      Benchmark/
    Settings/
    Tests/
  ThirdParty/
    Kenney_Blasters/
    KayKit_Animations/
    KayKit_PrototypeBits/
Docs/
```

- Лицензии `License.txt` и `OFL.txt` положить рядом с соответствующими ThirdParty-папками.
- Для Lilita One в проекте **нет** файла лицензии; перед релизом проверить и добавить.
- Создать asmdef: `QBLASTER.Runtime`, `QBLASTER.Editor`, `QBLASTER.Tests` (по желанию, но полезно для скорости компиляции).

### 1.7. Boot-сцена

Рекомендуется явная `Boot`-сцена:

1. Инициализирует `SettingsService`, `AudioService`, `EffectService`, `SceneLoader`.
2. Помечает их `DontDestroyOnLoad` (с защитой от дублей).
3. Загружает `MainMenu`.

Это заменяет autoload-ы Godot и делает порядок инициализации предсказуемым.

### DoD модуля 1

- Unity-проект открывается без ошибок.
- Собирается пустая Windows-сборка и Android-сборка (ARM64).
- Работают клавиатура и тач-эмуляция, читаются настройки, создаётся JSON.
- Слои и маски совпадают с таблицей.
- Шины Master/Gameplay существуют, громкость меняется.
- Исходный Godot-проект не изменён.
- Зафиксированы координатные правила и `AxisProbe`-сцена.

**Не входит:** игрок, оружие, UI, сцены, эффекты.

---

## Модуль 2. Контент, импорт и префабы

**Цель:** все нужные ассеты импортированы с правильным масштабом, осями, материалами, скелетом и анимациями; собраны базовые префабы, но без игровой логики.

**Источники:**
- `blastersModel/Models/FBX format/` — A–N.
- `blastersModel/Isometric/`, `Side/` — референс для иконок.
- `KayKit_Character_Animations_1.1/Mannequin Character/characters/` — `Mannequin_Medium.fbx`, `Mannequin_Large.fbx`.
- `KayKit_Character_Animations_1.1/bluedygreen_manny.glb`, `redyelow_manny.glb` + их текстуры.
- `KayKit_Character_Animations_1.1/Animations/fbx/Rig_Medium/` — General, MovementBasic, MovementAdvanced.
- `KayKit_Prototype_Bits_1.1_FREE/Assets/fbx(unity)/` — Floor, Wall, Wall_Decorated, Pillar_B, Primitive_Cube_Small, Pallet_Small_Decorated_A, target_wall_large_A.
- `2deffects/` — PNG-листы.
- `assets/fonts/RussoOne-Regular.ttf`, `LilitaOne-Regular.ttf`.
- `sounds/guns/BlasterB/*.wav`.
- `assets/materials/low_health_vignette.gdshader`.
- `scenes/weapons/*.tscn` — структура маркеров.
- `scenes/player/player.tscn`, `scenes/props/mannequin*.tscn`, `scenes/arsenal/target.tscn`.

### 2.1. Модели окружения

Использовать 7 моделей из `fbx(unity)`:

| Модель | Применение |
|---|---|
| `Floor` | плиты 4×4 м, 20×20 арена |
| `Wall` | обычные стены |
| `Wall_Decorated` | декорированные стены |
| `Pillar_B` | колонны по углам |
| `Primitive_Cube_Small` | кубы-укрытия |
| `Pallet_Small_Decorated_A` | паллеты |
| `target_wall_large_A` | мишени арсенала |

Настройки импорта:

- Scale Factor 1, Convert Units выключен (или включён — проверить по эталону: стена должна быть 4 м, пол 4×4 м).
- Generate Colliders выключен: коллайдеры ставим вручную в префабах.
- Read/Write выключен.
- Материалы: URP Lit; текстура `prototypebits_texture.png`; emission-материалы для светящихся элементов.
- Все статичные объекты — `Static` (Batching), кроме мишеней/пьедесталов.

Создать префабы:

- `Env_Floor_4x4`, `Env_Wall_4x4`, `Env_WallDecorated_4x4`, `Env_PillarB`, `Env_Cube2`, `Env_Pallet`, `Env_ArsenalTargetWall`.
- Каждый с BoxCollider нужного размера; стены — с тегом/компонентом `BulletDecalSurface`, а не только группой.

### 2.2. Бластеры

Использовать FBX A–H (8 рабочих слотов). I–N, clipA, foamBullet, target — не импортировать в MVP.

Для каждого оружия создать префаб с корнем и дочерними маркерами:

```text
Weapon_A
├ Model
├ Grip
├ Muzzle
├ Up
└ Flash (если есть; иначе Muzzle)
```

Маркеры B (эталон, Godot-координаты — **не копировать слепо**):

| Маркер | Позиция в `blaster_b.tscn` |
|---|---|
| Grip | `(-0.15, -0.12284, -0.32948)` |
| Muzzle | `(-0.15, 0.36470, 0.055)` |
| Up | `(-0.15, 0.143, -0.15)` |
| flash | `(-0.14959, 0.04574, 0.05853)` |

A:

| Маркер | Позиция |
|---|---|
| Grip | `(-0.15, -0.10398, -0.355)` |
| Muzzle | `(-0.15, 0.54581, 0.26)` |
| Up | `(-0.15, 0.20795, -0.15)` |
| flash | `(-0.14959, 0.04574, 0.22952)` |

C:

| Маркер | Позиция |
|---|---|
| Grip | `(-0.15, -0.085, -0.39652)` |
| Muzzle | `(-0.15, 0.365, 0.087)` |
| Up | `(-0.15, 0.17, -0.15)` |
| flash | `(-0.14959, 0.02007, 0.09518)` |

Важно:

- B откалиброван; A и C — приблизительно, их нужно доводить в Unity в редакторе.
- D–H визуально существуют, но без уникальных статов. Префабы всё равно нужны: хотбар рендерит 8 слотов.
- Масштаб оружия в руке: `1.35`. В арсенале: B `2.5`, A/C `1.95`.
- Модель должна смотреть стволом в +Z или в сторону, которую выберет `WeaponMount`; не завязываться на Godot-оси.

### 2.3. Персонаж и анимации

Использовать `Mannequin_Medium.fbx` как базу. Для blue/red:

- Предпочтительно: один скелет/Avatar + три материала/текстуры (`mannequin_texture.png`, `bluedygreen_manny_mannequin_texture.png`, `redyelow_manny_mannequin_texture.png`), переключение `SkinnedMeshRenderer.material`.
- Если UV/материалы не совпадают — конвертировать `bluedygreen_manny.glb` и `redyelow_manny.glb` в FBX через Blender и импортировать как отдельные варианты с тем же скелетом.
- Не использовать Humanoid, если кости не мапятся автоматически. Generic + Avatar.

Клипы (9 штук), источник — Rig_Medium:

| Клип | Источник | Loop |
|---|---|---|
| `Idle_A` | General | да |
| `Walking_A` | MovementBasic | да |
| `Running_A` | MovementBasic | да |
| `Jump_Start` | MovementBasic | нет |
| `Jump_Idle` | MovementBasic | да |
| `Jump_Land` | MovementBasic | нет |
| `Walking_Backwards` | MovementAdvanced | да |
| `Running_Strafe_Left` | MovementAdvanced | да |
| `Running_Strafe_Right` | MovementAdvanced | да |

Импорт анимаций:

- 30 FPS.
- `Animator.applyRootMotion = false`.
- Удалить/замаскировать root-треки: в исходных strafe-клипах корень поворачивается на ±60°, а ориентацией управляет контроллер.
- Удалить/замаскировать треки `handslot.*` — в скелете манекена таких костей нет.
- Не включать `Loop Time` у Jump_Start/Jump_Land.
- Создать Animator Controller с 9 состояниями; переходы настраиваются в модуле 3, не сейчас.

Сокет оружия:

- Дочерний пустой объект `WeaponSocket` у кости `hand.r`, но не внутри импортированного FBX-префаба (чтобы импорт не перезаписал).
- `CameraPivot` — отдельный объект на высоте 1.7 м, не внутри модели.
- `VisualRoot` — без отрицательного масштаба.

### 2.4. Спрайты эффектов

Импортировать как Texture2D, Sprite Mode = Multiple / Grid, без mipmaps, Bilinear, Alpha Is Transparency.

| Файл | Кадры | Сетка | Кадр | FPS | Длительность | Использование |
|---|---|---|---|---|---|---|
| `fx_muzzle-flash_1.png` | 8 | 4×2 | 192×192 | 60 | 0.133 | вспышка дула |
| `fx_impact-sparks_1.png` | 30 | 6×5 | 192×192 | 60 | 0.5 | искры по врагу |
| `fx_robot-blow_2.png` | 54 | 9×6 | 256×256 | 60 | 0.9 | смерть манекена |

Остальные (`fx_robot-blow_1`, `fx_laser_*`, `fx_grenade-blast_1`, `*.effect.json`, `*.json`) в runtime не нужны; оставить как исходники/референс.

Для 3D-спрайтов использовать Quad + материал с прозрачностью и billboard-скриптом, либо `SpriteRenderer` с `Billboard`. Для muzzle flash в руках — Quad, который следует за маркером и не наследует масштаб оружия.

### 2.5. Шрифты

- `RussoOne-Regular.ttf` — основной UI-шрифт меню, кириллица.
- `LilitaOne-Regular.ttf` — логотип, крупные цифры, игровой HUD/меню в оригинале.
- Создать TMP Font Assets:
  - `RussoOne SDF` с кириллицей + латиницей + цифрами + символами `▶`, `←`, `∞`, `·`, `//`, `⚙`.
  - `LilitaOne SDF` с латиницей/цифрами; если кириллицы нет — fallback на Russo One.
- Настроить TMP Fallback: Lilita → Russo → системный.
- Проверить все строки из Приложения B/скриншотов на отсутствие «квадратов».
- Не полагаться на `ThemeDB.fallback_font`, как в оригинале: в Unity задать шрифт явно.

### 2.6. Звук

Импортировать 3 WAV:

- `shotB1.wav`, `shot2B.wav`, `shot3B.wav`.
- Load Type: Decompress On Load; Force To Mono: как в исходнике (не принудительно); без loop.
- Создать `AudioClip`-массив для B.
- Для A/C звуков нет. Не добавлять «похожие» без отдельного решения: это изменит звуковой баланс.
- Spatial settings: 3D, min distance ~2 м, max distance 35 м, volume −3 дБ, rolloff logarithmic. Оригинал: `unit_size=8`, `max_distance=35`, bus Gameplay, `top_level=true`.

### 2.7. UI-шейдер виньетки

Портировать `assets/materials/low_health_vignette.gdshader`:

- UI-шейдер / Shader Graph (Unlit, Transparent).
- Вход: `tint_color = (0.72, 0.015, 0.01, 1)`, `intensity 0..1`.
- Формула: `centered = UV * 2 - 1; edge_distance = length(centered * (0.78, 0.9)); edge = smoothstep(0.45, 1.05, edge_distance); alpha = tint.a * edge * intensity`.
- Не делать это пост-эффектом: в оригинале дешёвый UI-слой.

Три spatial-шейдера (`grid_floor`, `wall_panel`, `crate`) относятся к legacy-арене. В активной `arena_bits` они не используются. Их порт — опционален и не блокирует модули 3–9.

### 2.8. Материалы и окружение

- URP Lit, metallic/roughness как в сценах.
- Emissive-материалы: кольца пьедесталов, турель, панели, pickup-подсветка.
- Настроить `prototypebits_texture.png` и текстуры манекенов.
- Отключить shadow casting у спрайтов, декалей и пола (в оригинале у пола `cast_shadow=OFF`).
- Собрать `Env_Arena` префаб/сцену-заготовку с сеткой 1 м, чтобы проверять масштаб.

### DoD модуля 2

- В Unity есть префабы игрока, 8 оружий, 3 манекенов, мишени, pickup, турели, окружения.
- Все 9 клипов проигрываются на манекене, root не вращает персонажа.
- Оружие держится в руке, маркеры B/A/C проверены; D–H существуют.
- Шрифты содержат все нужные русские символы, TMP fallback настроен.
- Спрайты нарезаны, звуки импортированы.
- Масштаб: стена 4 м, пол 4×4 м, игрок ~2 м, оружие ~1.35 в руке.
- Оси и повороты проверены в `AxisProbe`/тестовой сцене.
- Лицензии лежат в проекте; отсутствие лицензии Lilita One отмечено.

**Не входит:** игровая логика, стрельба, UI, эффекты, сборка сцен.

---

## Модуль 3. Игрок и камера

**Цель:** точный контроллер от третьего лица, камера, анимации, команда, здоровье, смерть и респавн — ещё без оружия (или с временным статичным оружием в руке).

**Источники:**
- `scripts/player/player.gd` — весь файл, особенно:
  - константы и экспорты: строки 31–135;
  - `_physics_process` и `simulate`: 242–298;
  - ввод: 300–317, 543–558;
  - команда: 334–393;
  - здоровье/смерть/респавн: 440–540;
  - анимации: 561–667;
  - камера: 670–772;
  - привязка оружия: 804–892 (в модуле 4);
  - fire pose: 895–1052 (в модуле 4);
  - выстрел: 1163–1420 (в модуле 4).
- `scenes/player/player.tscn`.
- `scripts/net/player_input_frame.gd`.
- `README.md` — разделы «Управление», «Что уже есть», «Анимации».

### 3.1. Данные и ввод

Создать:

```csharp
public struct PlayerInputFrame {
    public int Sequence;
    public Vector2 Move;        // x = right, y = forward (Unity-native)
    public float AimYawDegrees;
    public float AimPitchDegrees;
    public bool Jump;
}
```

- Ввод собирается один раз за `FixedUpdate` (60 Гц).
- Кольцевой буфер истории на 128 кадров.
- `LocalController` bool: false для удалённых/серверных копий.
- `Simulate(PlayerInputFrame frame, float dt)` — единственное место, меняющее игровое состояние.
- Камера, анимация, модель и эффекты не входят в `Simulate`.

Порядок ввода:

- Мобильный джойстик имеет приоритет, если его вектор больше 0.05; иначе клавиатура.
- `Look` приходит в **пикселях** за кадр; чувствительность `0.0042 рад/пиксель` × `look_sensitivity`.
- Yaw заворачивается в `[-180, 180]`, pitch в `[-62, 52]`.
- Прыжок: `jump_buffer_time = 0.15`, `coyote_time = 0.12`.

### 3.2. Движение

Параметры:

| Параметр | Значение |
|---|---|
| `run_speed` | 6.5 м/с |
| `backward_speed_multiplier` | 0.55 |
| `acceleration` | 42 |
| `deceleration` | 55 |
| `air_acceleration` | 14 |
| `jump_velocity` | 7.0 |
| `gravity_strength` | 18.0 |
| `coyote_time` | 0.12 |
| `jump_buffer_time` | 0.15 |

Формулы:

- `backpedal = max(0, -move.y)` (в Unity `move.y > 0` — вперёд).
- `speedMultiplier = lerp(1, 0.55, backpedal)`.
- `wish = transform.right * move.x + transform.forward * move.y`, нормализованный по длине ≤ 1, умноженный на `runSpeed * speedMultiplier`.
- `hasInput = move.sqrMagnitude > 0.0001`.
- `rate = grounded ? (hasInput ? accel : decel) : airAccel`.
- `velocity.x = MoveTowards(velocity.x, wish.x, rate * dt)`, аналогично z.
- Гравитация: `velocity.y -= 18 * dt` в воздухе.
- На земле и без прыжка: `velocity.y = 0`.
- Прыжок: если buffered jump и coyote > 0 → `velocity.y = 7`, сбросить coyote/buffer.
- `CharacterController.Move(velocity * dt)`.
- Если `position.y < -15` — принудительный респавн.

Перенос `move_and_slide`:

- `CharacterController` с radius 0.42, height 2.0, center (0, 1, 0), slopeLimit 45, stepOffset 0.3, skinWidth 0.08.
- Отдельная проверка земли: сфера/луч вниз, а не только `isGrounded`.
- Плоскость арены плоская; на legacy-рампе проверить отдельно.

### 3.3. Камера

Параметры:

| Параметр | Значение |
|---|---|
| FOV | 84 |
| Near/Far | 0.05 / 80 |
| Pivot height | 1.7 |
| Shoulder offset | 1.25 |
| Height offset | 0.35 |
| Distance | 3.3 |
| Camera collision radius | 0.3 |
| Hide model distance | 1.5 |
| Pitch clamp | −62..+52° |
| Start pitch | −15° |

Логика:

- `CameraPivot` — дочерний объект игрока на y=1.7.
- В Unity камера должна стоять в локальной точке `(1.25, 0.35, -3.3)` (позади), смотреть вперёд.
- Pivot yaw = yaw игрока, pitch = aim pitch.
- Форвард-каст: `Physics.SphereCast` из пивота в желаемую точку камеры, радиус 0.3, маска World (+ CameraBlocker, если решено сохранить задумку).
- Backstop: `Physics.Raycast` из пивота в желаемую точку; если попал, подвинуть камеру на `hit.distance - 0.08`.
- `safeFraction = min(sphereFraction, rayFraction)`.
- Позиция камеры = желаемое смещение × safeFraction.
- Если итоговая дистанция < 1.5 м — скрыть модель игрока, но не оружие (в оригинале скрывается `_visual_model`, оружие может остаться видимым; проверить в Unity).
- Camera shake при получении урона:
  - длительность 0.22 с;
  - амплитуда 0.0825;
  - roll 0.75°;
  - затухание линейное;
  - смещение по X/Y и roll, без изменения FOV.
- Смерть: включить `DeathCamera`, выключить игровую камеру и её `AudioListener`.
- Респавн: обратно.
- `AudioListener` должен быть ровно один: либо на игровой камере, либо на death-камере; не два одновременно.

### 3.4. Анимации

Состояния:

```text
LOCOMOTION
JUMP_START
AIRBORNE
LAND
```

Переходы:

- Jump_Start играется при старте прыжка; длительность = длине клипа.
- Если персонаж не на земле — Jump_Idle.
- При приземлении — Jump_Land.
- Если приземлился на скорости > 0.75 м/с, поза Land держится только 0.08 с, затем быстрый переход в locomotion с blend 0.12; если стоял — полная длина Jump_Land с blend 0.12.
- Locomotion:
  - `speed > 0.15`:
    - `|x| > |y| * 0.9` → StrafeRight/Left;
    - `y > 0` (назад) → Walking_Backwards;
    - `speed < run_speed * 0.55` → Walking_A;
    - иначе → Running_A.
  - иначе Idle_A.
- Кроссфейды:
  - locomotion 0.30;
  - jump start 0.10;
  - air 0.20;
  - land 0.12;
  - при движении из Land — 0.12, иначе 0.30.
- Синхронизация фазы: при переходе «не-idle → не-idle» сохранять нормализованную фазу старого клипа и выставлять её новому.
- Не использовать root motion.
- Не допускать щелчка при смене команды: сохранять текущий клип и время.

В Unity:

- Animator Controller с состояниями и `CrossFade`/`Play(normalizedTime)`.
- Для синхронизации фазы хранить `AnimatorStateInfo.normalizedTime` и передавать его в новый state.
- Либо собственный `AnimationCrossfade` на `Animator.Play`, если стандартные переходы не дают нужной синхронизации.

### 3.5. Команда и модель

- Строки `"blue"` / `"red"`.
- Модели: `bluedygreen_manny` / `redyelow_manny`.
- `SetTeam(team)`:
  - валидировать;
  - если модель уже эта — ничего;
  - сохранить текущий клип и время;
  - заменить визуал/материал;
  - перепривязать сокет оружия к `hand.r`;
  - восстановить клип и время;
  - обновить цвет команды (HUD в модуле 7).
- В Unity лучший путь: один Animator/Avatar, скрывать/показывать нужный `SkinnedMeshRenderer` или менять материал. Не пересоздавать Animator без необходимости.
- `SetSelectionHidden(true)`:
  - скрыть VisualRoot;
  - отключить коллайдер (deferred);
  - не отключать камеру и `_process`.
- Игрок по умолчанию — blue.

### 3.6. Здоровье, смерть, респавн

- `MaxHealth = 100`.
- `TakeDamage(int amount, string sourceTeam = "")`:
  - игнорировать, если мёртв, amount ≤ 0 или sourceTeam совпадает с командой;
  - вычесть HP;
  - событие `HealthChanged(current, max)`;
  - если local controller — camera shake;
  - при 0 — смерть.
- Смерть:
  - остановить огонь/движение;
  - скрыть VisualRoot;
  - отключить Collision;
  - событие `Died`;
  - ждать 5 секунд;
  - респавн на `_spawnTransform` с полным HP;
  - событие `Respawned`.
- Респавн **не пополняет патроны** и не сбрасывает инвентарь. Это важно.
- `Respawn()` (без смерти) также доступен для падения.
- `_spawnTransform` задаётся извне через `SetSpawnTransform`.
- `SetAimPitchDegrees` — для арсенала (2°) и бенчмарка (0°).
- Смерть/респавн не должны ломать таймеры сцены; в Unity отменять корутины при выгрузке сцены.

### 3.7. Debug-сцена

До модуля 7 нужен временный debug-HUD:

- текст: скорость, grounded, coyote, jump buffer, HP, координаты;
- кнопки/клавиши: респавн, смена команды, смерть;
- простой пол и несколько стен для проверки камеры.

### DoD модуля 3

- Скорость бега 6.5 м/с, назад — 3.575 м/с.
- Прыжок поднимает примерно на 1.4 м.
- Coyote time и jump buffer работают.
- Камера не проходит сквозь стены и прячет модель ближе 1.5 м.
- Все 9 анимаций переключаются по состояниям, без рывков и скольжения.
- Смерть через 5 секунд возвращает игрока на spawn с 100 HP.
- Смена blue/red сохраняет анимацию и сокет.
- `AudioListener` не дублируется.
- Нет отрицательных масштабов в префабе.

**Не входит:** оружие, выстрелы, манекены, HUD, меню.

---

## Модуль 4. Оружие, инвентарь и стрельба

**Цель:** три рабочих оружия с точными таймингами, патронами, burst-режимом, привязкой к руке, hitscan-попаданиями и звуком B. D–H остаются заглушками.

**Источники:**
- `scripts/player/player.gd` — оружие/стрельба:
  - константы: 31–67;
  - экспорты оружия: 119–135;
  - fire pose: 895–1052;
  - firing: 1163–1366;
  - hit effects/tracer: 1369–1420;
  - привязка: 804–892.
- `scripts/weapons/weapon_inventory.gd` — весь файл.
- `scenes/weapons/blaster_a..n.tscn`.
- `scenes/pickups/weapon_pickup_a.tscn`, `weapon_pickup_c.tscn`.
- `scripts/pickups/weapon_pickup.gd`.
- `README.md` — «Пушки и маркеры», «Pickup, инвентарь и панель оружия», «Стрельба».

### 4.1. Данные оружия

Создать `WeaponDefinition` (ScriptableObject):

| Поле | Тип |
|---|---|
| `id` | `string` (`b`, `a`, `c`, …) |
| `displayName` | `string` |
| `shortName` | `string` |
| `prefab` | `WeaponView` |
| `ownedByDefault` | `bool` |
| `infiniteAmmo` | `bool` |
| `startAmmo` | int |
| `maxAmmo` | int |
| `pickupAmmo` | int |
| `fireInterval` | float |
| `burstCount` | int |
| `burstShotInterval` | float |
| `damage` | int |
| `spreadDegrees` | float |
| `tracerColor` | Color |
| `shotSounds` | AudioClip[] |

Базовые значения:

| Оружие | ID | Урон | Интервал | Burst | Патроны | Разброс | Трассер |
|---|---|---|---|---|---|---|---|
| Пистолет B | `b` | 5 | 0.24 с | 1 | ∞ | 3.6° | `(0.4, 0.86, 1.0)` голубой |
| ПП A | `a` | 6 | 0.08 с | 1 | 30 / 60 | 3.6° | `(1.0, 0.82, 0.18)` жёлтый |
| 3ПП C | `c` | 10 | 0.5 с между burst | 3 по 0.08 с | 30 / 60 | 0° | `(0.35, 1.0, 0.5)` зелёный |
| D–H | `d`…`h` | 10 (default) | 0.12 с (default) | 1 | 0 / 60 | 0° | default |

Общие default:

- `FIRE_INPUT_DELAY = 0.1` — первый выстрел после нажатия.
- `FIRE_HOLD = 0.18` — удержание позы огня.
- `FIRE_RAISE_TIME = 0.08`.
- `FIRE_LOWER_TIME = 0.14`.
- `TRACER_SPEED = 70`.
- Дальность хитскана — 100 м.
- Задержка эффекта/урона: `clamp(distance / 70, 0.015, 0.7)`.

### 4.2. Инвентарь

Порядок слотов строго:

```text
B, A, C, D, E, F, G, H
```

Правила:

- Старт: B owned, infinite, active; ammo в слоте 30, но отображается `∞`.
- A/C/D–H: `owned = false`, `ammo = 0`.
- `Collect(id, amount)`:
  - неизвестный id — игнор;
  - если не owned: `owned = true`, `ammo = min(amount, max)`, автоэкипировка;
  - если owned: `ammo = min(ammo + amount, max)`, экипировка не меняется;
  - infinite: ammo не меняется.
- `EquipSlot(index)`:
  - только owned и (`infinite` или `ammo > 0`);
  - повторная экипировка того же слота просто шлёт `Changed`;
  - при смене — `Player.EquipWeaponScene(prefab)`.
- `ConsumeAmmo(1)`:
  - infinite → true без списания;
  - если патронов меньше amount → если 0, переключиться на fallback B; вернуть false;
  - иначе списать; если стало 0 — **отложенно** переключиться на B, чтобы последний выстрел использовал статы текущего оружия.
- При смерти/респавне инвентарь и патроны сохраняются.
- При смене команды оружие перепривязывается, инвентарь сохраняется.
- Fallback: B.

События: `Changed`, `ActiveChanged(index)`.

### 4.3. Привязка оружия к руке

В Godot:

- сцена оружия инстанцируется в рантайме;
- `Grip` совмещается с `hand.r`;
- `Grip → Muzzle` выравнивается по `weapon_forward_axis = (-0.9648, 0, -0.2628)`;
- `Up` — по `weapon_up_axis = (0, -1, 0)`;
- масштаб 1.35;
- опциональный roll `weapon_roll_degrees = 0`;
- смещение `weapon_grip_offset = (0,0,0)`;
- кость `hand.r`;
- при fire weight > 0 оружие доворачивается стволом вперёд.

В Unity:

- Создать иерархию:
  ```text
  hand.r (bone)
  └── WeaponSocket
      └── WeaponAimPivot
          └── WeaponView
  ```
- `WeaponView` — префаб с `Grip/Muzzle/Up/Flash`. В редакторе выставить локальный offset так, чтобы:
  - рукоять была в кисти;
  - ствол смотрел вперёд при idle;
  - верх смотрел вверх.
- Калибровочная сцена: персонаж в Idle_A, камера сбоку/сверху, оружие + оси. Подобрать offset один раз для B, затем проверить A/C.
- `WeaponAimPivot` в LateUpdate:
  - если fireWeight ≤ 0.001 — локальный rotation = identity;
  - иначе вычислить rotation, при котором ось ствола смотрит вперёд игрока, а up — вверх;
  - `Slerp(identity, targetLocal, fireWeight)`.
- `fireWeight` плавно к 1 со скоростью 8/с, как в оригинале.
- Не переносить Godot-формулу `Basis` дословно; проверить визуально.

### 4.4. Поза стрельбы

В Godot это отдельный `AnimationPlayer`, который анимирует только правую руку поверх базовой анимации:

- кости: `chest`, `upperarm.r`, `lowerarm.r`, `wrist.r`, `hand.r`;
- подъём 0.08 с, удержание, опускание 0.14 с;
- при опускании целевая поза сэмплируется из базовой анимации с учётом времени, чтобы не было щелчка.

В Unity выбрать один из вариантов:

1. **Animator Layer + Avatar Mask** на правую руку, вес 0→1, состояния Aim/Idle. Проще, но нужно аккуратно с переходом и синхронизацией.
2. **Процедурный LateUpdate** поверх Animator: задать локальные rotation костей руки в aim-позу, плавно смешивать с текущей. Точнее повторяет Godot, но требует подбора позы.

Рекомендация: начать с Animator Layer + маска, а при нехватке контроля перейти на процедурный слой. Главное — ноги/корпус продолжают базовую анимацию, а рука не «щёлкает» при отпускании.

### 4.5. Логика стрельбы

Алгоритм:

1. `StartFiring()`:
   - только local controller и alive;
   - `firing = true`;
   - если cooldown ≤ 0, нет burst и нет очереди — `queued = true`, `delay = 0.1`;
   - `fireHold = 0.18`;
   - запустить позу.
2. `StopFiring()` — `firing = false`.
3. Каждый FixedUpdate после `Simulate`:
   - если burst remaining > 0: уменьшать burstTimer, ждать;
   - иначе уменьшать cooldown; если cooldown > 0 — сбросить queued, выйти;
   - если delay > 0 — уменьшать; если ещё > 0 — выйти;
   - если не firing и не queued — выйти.
   - Сбросить queued/delay.
   - `nextBurst = burstRemaining > 0 ? burstRemaining - 1 : currentBurstCount - 1`.
   - `TryFire()`.
   - Если успех: `fireHold = 0.18`;
     - если nextBurst > 0 — выставить burstRemaining и burstTimer;
     - иначе — cooldown = fireInterval.
   - Если неудача (нет патронов): отменить burst, `firing = false`.
4. `TryFire()`:
   - `inventory.ConsumeAmmo(1)`;
   - `FireShot()`.
5. `FireShot()`:
   - камера: forward с разбросом; from = camera.position; to = from + forward * 100;
   - `Physics.Raycast` с маской World, исключая игрока;
   - origin трассера: `Grip` (приоритет) или `Muzzle`;
   - end = hit.point или to;
   - спавн трассера, muzzle flash, звук B;
   - если hit:
     - получить `IDamageable`/`ITarget`;
     - `isEnemy` через `IsEnemyOf(team)`; если метода нет — цель считается врагом;
     - headshot через `IsHeadshot(hitPoint)`;
     - задержка `clamp(distance / 70, 0.015, 0.7)`, затем эффекты и урон.
   - Hitmarker только для врагов; headshot — флаг для прицела.

Разброс:

- `radius = tan(spreadDegrees) * sqrt(Random.value)`;
- `angle = Random.value * 2π`;
- смещение по right/up конуса;
- нормировать.

### 4.6. Звук

- Только B: 3 случайных клипа.
- 3D-источник в точке `Muzzle`/`Flash`, `top_level` (не движется вместе с рукой после выстрела).
- `volume = -3 dB`, max distance 35, bus Gameplay.
- A/C пока без звука. Не добавлять временные звуки в релизную ветку без решения.

### 4.7. Временный debug-HUD

До модуля 7 показывать:

- активное оружие, патроны, owned-слоты;
- cooldown/burst для отладки;
- кнопки 1–8 для экипировки (только owned).

### DoD модуля 4

- B: 5 урона, 0.24 с, ∞ патронов, разброс 3.6°, 3 звука.
- A: 6 урона, 0.08 с, 30 патронов, разброс 3.6°.
- C: 10 урона, burst 3 × 0.08 с, пауза 0.5 с, без разброса.
- Первый выстрел после нажатия — через 0.1 с.
- Пустой магазин переключает на B после последнего выстрела.
- Подбор A/C сразу экипирует; повторный подбор добавляет патроны.
- D–H не экипируются, пока не owned и нет патронов.
- Оружие не пропадает из руки при смене команды/анимации.
- Трассер начинается у Grip, вспышка — у Flash.
- Урон/эффекты приходят с задержкой полёта трассера.
- Нет аллокаций в каждом выстреле (кроме пула эффектов).

**Не входит:** финальный HUD, хотбар, манекены, арсенал, звуки A/C.

---

## Модуль 5. Цели, урон и игровые сущности

**Цель:** манекены, менеджер спавна, настенная турель, мишени арсенала и pickup-логика. Все получают урон от оружия и корректно живут/умирают/возрождаются.

**Источники:**
- `scripts/props/mannequin.gd`
- `scripts/props/mannequin_manager.gd`
- `scripts/props/wall_gun.gd`
- `scripts/arsenal/arsenal_target.gd`
- `scripts/arsenal/arsenal_pickup.gd`
- `scripts/pickups/weapon_pickup.gd`
- `scenes/props/mannequin.tscn`, `mannequin_blue.tscn`, `mannequin_red.tscn`, `wall_gun.tscn`
- `scenes/arsenal/target.tscn`
- `scenes/pickups/weapon_pickup_a.tscn`, `weapon_pickup_c.tscn`
- `scenes/arsenal.tscn` — расположение пьедесталов/мишеней.
- `README.md` — «Что уже есть», «Настенная турель».

### 5.1. Общие интерфейсы

```csharp
public interface IDamageable {
    void TakeDamage(int amount, Vector3 hitPoint, string attackerTeam);
    bool IsAlive { get; }
}

public interface ITarget : IDamageable {
    bool IsEnemyOf(string otherTeam);
    bool IsHeadshot(Vector3 hitPoint);
    void FlashHit();
}

public interface IWeaponCollector {
    void CollectWeapon(string weaponId, int ammo);
}
```

- Не использовать `SendMessage`/строковые `has_method`.
- Все смерти/респавны — через события:
  - `HealthChanged(current, max)`;
  - `Died`;
  - `Respawned`;
  - у цели — `Destroyed` / `Restored`.

### 5.2. Манекен

Параметры:

| Параметр | Значение |
|---|---|
| HP | 100 |
| Collision | слой World, маска Player |
| Collider | Capsule 0.45 radius, 2.15 height, центр y=1.155 |
| Animator | Idle_A, loop |
| Flash | 0.1 с, красный overlay `(0.9, 0.06, 0.04, 0.15)` |
| Headshot | локальная Y ≥ 1.72 |
| Respawn | 10 с, управляется менеджером |
| Robot blow | в центре, y+1.1 |
| Team | `""` / `"blue"` / `"red"` |

Поведение:

- `TakeDamage`:
  - игнор при мёртв или amount ≤ 0;
  - игнор, если `attackerTeam` совпадает с team;
  - вычесть HP, спавнить цифру урона;
  - при 0 — смерть.
- `FlashHit` — overlay на всех MeshInstance на 0.1 с.
- `IsEnemyOf(otherTeam)` — true только если обе команды непустые и разные.
- `IsHeadshot(hitPoint)` — `transform.InverseTransformPoint(hitPoint).y >= 1.72`.
- Смерть:
  - collision layer/mask = 0;
  - убрать из группы `target` (в Unity — снять компонент/флаг);
  - отключить коллайдер;
  - остановить Animator;
  - скрыть модель;
  - оставить базу и кольцо;
  - проиграть robot_blow;
  - event `Died`.
- Респавн делает менеджер: удалить старый объект, создать новый в той же точке.

### 5.3. MannequinManager

- Позиции: `(-3, 0, -1.5)`, `(0, 0, -2.5)`, `(3, 0, -1.5)`.
- Центральный индекс 1 — команда игрока; боковые — противоположная.
- После смерти — новый экземпляр через 10 с; команда сохраняется.
- `StartWithTeam(team)` очищает старых и спавнит трёх.
- Удалять legacy-манекен из старой арены (`Arena/Props/Mannequin`), если он есть.
- Не спавнить до выбора команды.

### 5.4. Настенная турель

Параметры:

| Параметр | Значение |
|---|---|
| Интервал | 3.0 с |
| Урон | 21 |
| Дальность | 60 м |
| Скорость трассера | 55 |
| Цвет | `(1.0, 0.28, 0.16)` |
| Вспышка | 0.09 с |
| Маска луча | Player + World |
| Наведение | отсутствует, стреляет вдоль ствола |

Поведение:

- Не стреляет, пока игрок не выбран/не активен и пока мёртв.
- При неактивности сбрасывать cooldown на 3 с.
- Луч из `Muzzle` вперёд; стены/колонны/кубы/паллеты останавливают.
- Если collider == player — урон применяется через задержку полёта трассера.
- Трассер, muzzle flash и вспышка света — из пула эффектов (модуль 6).
- В арсенале турель тоже работает; `setup(player)` можно вызвать явно, иначе ищет `Player` в текущей сцене.
- Позиция в main: `(-9.55, 1.35, -3)`, поворот — ствол в комнату.
- Позиция в арсенале: `(15.706, 1.428, 5.999)`.

### 5.5. Мишень арсенала

Параметры:

| Параметр | Значение |
|---|---|
| HP | 100 |
| Форма | Box 2×2×0.3 |
| Слой | World |
| Респавн | 5 с |
| Flash | 0.1 с, `(1.0, 0.16, 0.08, 0.42)` |
| Label | `NN // HP`; при смерти `NN // DOWN` |
| Цвета | >60% зелёный, >30% жёлтый, иначе красный |

- `TakeDamage(amount, hitPoint, attackerTeam)` — команда игнорируется, мишень всегда враг.
- Headshot не поддерживается (`IsHeadshot` отсутствует) — при переносе можно вернуть false.
- При 0 HP: скрыть Visual, отключить Shape, collision_layer=0, label DOWN, через 5 с восстановить.
- События `Destroyed`/`Restored` — на будущее.
- Мишени стоят по X: `-14, -10, -6, -2, 2, 6, 10, 14`, Y=2.4, Z=-9.72.

### 5.6. Pickup-логика

**Arena pickup** (`weapon_pickup.gd`):

- Area3D, цилиндр radius 0.9, height 2.0, центр y=1.0, mask Player.
- Вращение 1.4 рад/с, bob 0.08 м, 2 Гц.
- При подборе: скрыть gun/label/light, выдать 30 патронов, таймер 8 с.
- Площадка и триггер остаются.
- При возврате: scale 0.2→1 за 0.3 с, Back/Out.
- Позиции: A `(3.6, 0, 4)`, C `(-3.6, 0, 4)`.

**Arsenal pedestal pickup** (`arsenal_pickup.gd`):

- Area3D, цилиндр radius 1.25, height 2.4, центр y=1.2.
- Скрывает Weapon, WeaponLetter, WeaponLight; таймер 8 с.
- Принудительно экипирует оружие, даже если слот уже был owned (важно для B).
- Пьедестал B, A, C; D–H пустые.

### 5.7. Игрок как цель

- Player имеет `Health` и `TeamMember`; `TakeDamage` игнорирует свою команду.
- Турель не передаёт команду — значит, может ранить любую.
- Смерть/респавн — из модуля 3.
- Дружественный огонь по манекену не наносит урон и не показывает цифру; при этом общий impact flash может появиться (в оригинале `_spawn_impact` вызывается до проверки врага). Решить: сохранить или убрать; рекомендуется убрать для чистоты.

### DoD модуля 5

- Три манекена появляются после выбора команды; центр — союзник, бока — враги.
- Союзник не получает урон; враг получает, вспыхивает, показывает цифру, умирает, возвращается через 10 с.
- Headshot определяется по Y ≥ 1.72, но урон не увеличивает.
- Турель стреляет раз в 3 с, наносит 21, молчит до выбора/во время смерти.
- Все 8 мишеней арсенала стреляются, уходят в DOWN, возвращаются через 5 с.
- Pickup A/C исчезают на 8 с, добавляют 30 патронов; B-пьедестал принудительно экипирует B.
- Нет ошибок при удалении/респавне целей.

**Не входит:** финальные эффекты, HUD, хотбар, арсенальный UI.

---

## Модуль 6. Эффекты, пул и аудио

**Цель:** все боевые эффекты и звук выстрела B, с точными длительностями, размерами, пулом и производительностью.

**Источники:**
- `scripts/effects/effect_pool.gd`
- `scripts/effects/bullet_tracer.gd`
- `scripts/effects/muzzle_flash.gd`
- `scripts/effects/impact_sparks.gd`
- `scripts/effects/impact_flash.gd`
- `scripts/effects/bullet_hole.gd`
- `scripts/effects/damage_number.gd`
- `scripts/effects/robot_blow.gd`
- `scenes/effects/*.tscn`
- `2deffects/*.png/json`
- `README.md` — «Стрельба», «Оптимизация».

### 6.1. Пул

Создать `EffectService` / `EffectPool` с предварительным выделением:

| Эффект | Кол-во |
|---|---|
| tracer | 16 |
| impact_sparks | 16 |
| muzzle_flash | 16 |
| bullet_hole | 48 |
| impact_flash | 24 |
| damage_number | 32 |
| robot_blow | 8 |

- Всего 160 экземпляров на старте.
- Если все заняты — создать новый (пул растёт).
- `Acquire` делает объект видимым и включает обработку; `Release` скрывает, сбрасывает transform, останавливает анимацию/твин.
- При смене сцены освободить все видимые эффекты.
- Пул — persistent (как autoload), чтобы не пересоздавать при переходах.
- В Unity использовать `ObjectPool<T>` или собственный список; не `Instantiate/Destroy` в каждом выстреле.
- Для часто используемых материалов — общий экземпляр + `MaterialPropertyBlock`, иначе каждый эффект создаст копию материала.

### 6.2. Трассер

Сцена `scenes/effects/bullet_tracer.tscn`, скрипт `bullet_tracer.gd`.

- Форма: два конуса/цилиндра (core + glow) + сфера на носике + OmniLight.
- Core: top radius 0, bottom 0.045, height 2.4; glow: bottom 0.105, height 2.55.
- Tip sphere radius 0.09; glow tip ×1.8.
- Материалы: unshaded, emissive, core emission energy 9, glow emission 4, alpha 0.32.
- Свет: `(0.42, 0.85, 1.0)`, energy 1.1, range 2.4.
- Скорость: 70 у игрока, 55 у турели.
- Летит от Grip к hit point; trail растёт до 2.55 м; на старте длина 0.001, чтобы не проходить через голову.
- При прибытии — `finished` → release.
- Цвет:
  - B `(0.4, 0.86, 1.0)`;
  - A `(1.0, 0.82, 0.18)`;
  - C `(0.35, 1.0, 0.5)`;
  - турель `(1.0, 0.28, 0.16)`.
- Tint: core/tip светлее к белому (lerp 0.72), glow прозрачнее.
- Кэшировать tinted-материалы по ключу, как в оригинале.

В Unity:

- Корневой объект ориентируется так, чтобы ось движения совпадала с направлением; меши вытянуты назад.
- Billboard не нужен: трассер — 3D-конус.
- Обновлять позицию в Update, а не в FixedUpdate, для плавности.

### 6.3. Muzzle flash

Два варианта:

1. **В руках игрока** — собственный экземпляр, привязанный к `Flash`/`Muzzle`:
   - светящаяся сфера radius 0.05, height 0.1, 16×8;
   - материал unshaded, emission `(1.0, 0.55, 0.15)`, energy 5;
   - OmniLight `(1.0, 0.6, 0.2)`, energy 1.8, range 3;
   - Sprite/Quad с листом 4×2, 8 кадров, 60 fps, pixel size 0.01, billboard;
   - видимость 0.05 с, но спрайт проигрывает свои 0.133 с;
   - масштаб не зависит от `weapon_scale`;
   - привязывается к `flash`, иначе к `Muzzle`.
2. **Для турели** — пул `muzzle_flash`:
   - спрайт на 8 кадров, 60 fps, масштаб как у сцены;
   - ставится в мировую позицию дула, не парентится к турели.

### 6.4. Impact sparks

- Спрайт 6×5, 30 кадров, 60 fps, 0.5 с, pixel_size 0.026.
- Спавнится на враге в точке попадания + нормаль ×0.08.
- Не отбрасывает тень.
- Пул 16.

### 6.5. Impact flash

- Core sphere radius 0.045, glow sphere radius 0.13.
- Материалы unshaded/emissive; core energy 4, glow energy 3, alpha 0.55.
- OmniLight `(1, 0.62, 0.28)`, energy 2.4, range 1.6.
- Жизнь 0.19 с: прозрачность 0→1, glow scale ×0.45, light energy 2.4→0.
- Спавнится при любом попадании (стена/враг/союзник), до проверки врага.
- Пул 24.

### 6.6. Bullet hole

- Процедурная текстура 64×64 RGBA:
  - чёрное сквозное отверстие в центре (`smoothstep 0.14..0.32`);
  - сажа до 0.95;
  - светлый ободок 0.24..0.48;
  - радиальные трещины `pow(abs(sin(angle*7+0.7)), 30)`;
  - цвет от почти чёрного к коричневому, alpha max.
- Quad 0.16×0.16, unshaded, alpha, cull off, depth draw off, render priority 1.
- Ориентация по нормали, offset 0.012, случайный roll 0..2π, scale 0.85..1.15.
- Живёт 4 с, последние 0.5 с alpha 1→0.
- Только на поверхности с компонентом `BulletDecalSurface` (стены; не пол/ящики/манекены).
- Пул 48.
- В Unity: не использовать общий материал с общей alpha; `MaterialPropertyBlock` или отдельный экземпляр материала на декаль. Иначе все дырки исчезнут одновременно.
- URP Decal Projector — альтернатива, но меняет внешний вид; для паритета лучше quad.

### 6.7. Damage number

- World-space текст, шрифт проекта, pixel size 0.006, font size 96, outline 20.
- Цвет `(1.0, 0.92, 0.5)`, outline `(0.015, 0.01, 0.005, 0.95)`.
- Появление: позиция hit + (0, 0.25, 0) + случайный разброс XZ ±0.2.
- Scale 0.6→1 за 0.12 с.
- Дрейф: XZ ±0.25, Y +0.7..1.0 за 0.9 с, Quad/Out.
- Alpha 1→0 за 0.9 с.
- Billboard, double-sided, no depth test.
- Пул 32.
- В Unity: TMP world text + billboard; для no-depth-test использовать отдельный материал/канвас, иначе цифры будут перекрываться геометрией.

### 6.8. Robot blow

- Спрайт 9×6, 54 кадра, 60 fps, 0.9 с, pixel size 0.02.
- Позиция: центр манекена +1.1 м.
- OmniLight `(1, 0.58, 0.22)`, energy 4, range 4; энергия 4→0 за 0.45 с.
- Не отбрасывает тень.
- Пул 8.

### 6.9. Аудио

- 3 клипа B, случайный выбор.
- 3D AudioSource на позиции дула, не привязан к руке (top-level).
- Volume −3 dB, max distance 35, Gameplay group.
- В Unity `AudioSource.spatialBlend = 1`, `rolloffMode = Logarithmic`, `minDistance = 2`, `maxDistance = 35`.
- A/C/турель/попадания/UI/шаги — без звука. Если добавлять, только отдельным решением и с обновлением этого документа.

### DoD модуля 6

- Все эффекты совпадают по кадрам, FPS, длительности, размеру, цвету и свету.
- Пул не создаёт новых объектов при устойчивой стрельбе после прогрева.
- Декали исчезают через 4 с, не мерцают и не исчезают все сразу.
- Цифры урона поднимаются и растворяются за 0.9 с.
- Robot blow — 54 кадра за 0.9 с.
- Звук B случайный, 3D, слышен на расстоянии.
- Нет утечек: после смены сцены все эффекты скрыты/освобождены.
- 1000 выстрелов подряд не вызывают роста GC и просадки ниже целевого FPS.

**Не входит:** HUD, хотбар, меню.

---

## Модуль 7. HUD и мобильное управление

**Цель:** полноценный игровой интерфейс и сенсорное управление, максимально близкое к оригиналу, плюс исправление мобильных проблем (safe area, блокировка ввода во время выбора команды).

**Источники:**
- `scripts/ui/crosshair.gd`
- `scripts/ui/health_bar.gd`
- `scripts/ui/weapon_hotbar.gd`
- `scripts/ui/mobile_controls.gd`
- `scripts/ui/team_select.gd`
- `scripts/ui/death_timer.gd`
- `scripts/ui/low_health_vignette.gd`
- `scripts/ui/performance_overlay.gd`
- `scripts/ui/control_layout_editor.gd`
- `scenes/main.tscn`, `scenes/arsenal.tscn` — структура HUD.
- `assets/materials/low_health_vignette.gdshader`.
- `README.md` — «Управление», «Что уже есть».

### 7.1. Canvas и слои

- `HudCanvas`: Screen Space Overlay, sortingOrder 0, CanvasScaler 1280×720, match 0.5.
- `DeathOverlay`: sortingOrder 10.
- `MenuCanvas`: 20; диалоги — 30.
- `SafeArea` RectTransform: anchor to `Screen.safeArea`, обновлять при повороте/разрешении. Оригинал не учитывает вырезы; в Unity это обязательно.
- HUD-канвас не должен перестраиваться каждый кадр. Разделить статическую и динамическую части, если понадобится.

### 7.2. Прицел

- Центр экрана; точка radius 1.8 px.
- 4 линии: gap 7 px, length 7 px, thickness 2 px.
- base color `(0.85, 0.98, 1.0, 0.8)`.
- Hitmarker: 4 диагональные линии, 0.2 с, alpha fade.
- Headshot color `(0.58, 0.03, 0.02, 0.98)` на 0.03 с.
- Значения из настроек: длина, толщина, зазор, цвет; alpha из настроек.
- Рисовать кастомным `Graphic` (VertexHelper) или 4 `Image` + dot; не `OnGUI`.

### 7.3. Health bar

- Прямоугольник 270×56 в (20,20) (с учётом safe area).
- Фон `(0.012, 0.025, 0.045, 0.62)`, рамка цвета команды (blue `(0.25,0.62,1.0)`, red `(1.0,0.32,0.22)`).
- Текст `HP` и `100 / 100`, полоса внизу 11 px.
- Цвет полосы: >60% зелёный `(0.35,0.95,0.45)`, >30% жёлтый `(1.0,0.78,0.2)`, иначе красный `(1.0,0.28,0.2)`.
- При смерти: `ВОЗРОЖДЕНИЕ  X.X` и прогресс 5→0; цвет красный.
- `HealthChanged`, `Died`, `Respawned` — из модуля 3.
- Не дублировать таймер отдельным счётчиком: брать оставшееся время из `PlayerLifecycle`, чтобы бар и центральный таймер не расходились.

### 7.4. Weapon hotbar

Параметры:

- 8 слотов, порядок B, A, C, D, E, F, G, H.
- Иконки 34–96 px, gap 4–8 px, ammo height 18–26 px.
- Ряд снизу, между джойстиком и JUMP.
- Фон: owned `(0.02,0.03,0.045,0.38)`, active `(0.05,0.17,0.21,0.5)`, unowned `(0.012,0.016,0.025,0.24)`.
- Активная рамка `(0.4,0.95,1.0,0.9)`, 2 px.
- Тинт: active белый, owned неактивный `(0.36,0.4,0.48)`, unowned `(0.13,0.15,0.19)`.
- Патроны: `∞` для B, число для остальных; `—` для unowned.
- Нажатие/тап: только по валидному слоту; `EquipSlot`.

3D-иконки:

- Оригинал: 8 `SubViewport` 192×192, прозрачный фон, ambient (0.72,0.8,0.9) 0.75, key light (0.92,0.96,1.0) 1.5, rim (0.35,0.65,1.0) 0.8, ортокамера, направление `(1,0.5,0.3)`, fit AABB, margin 1.14; через 0.3 с замораживает обновление.
- В Unity: **запечь** иконки один раз при загрузке:
  - отдельная preview-сцена/камера с culling mask;
  - RenderTexture 192×192, прозрачный clear;
  - 8 оружий, orthographic, fit bounds;
  - после рендера скопировать в `Texture2D`/`Sprite`, уничтожить камеры и модели;
  - hotbar использует `RawImage`/`Image` без постоянного рендера.
- Если нужны динамические скины — рендерить по требованию, но не 8 каждый кадр.
- Убедиться, что D–H префабы существуют, иначе слоты будут пустыми.

### 7.5. Мобильное управление

Геометрия:

| Элемент | Формула/значение |
|---|---|
| `shortSide` | `min(width, height)` |
| `joystickRadius` | `clamp(shortSide * 0.155, 78, 132)` |
| `knobRadius` | `joystickRadius * 0.42` |
| `jumpRadius` | `clamp(shortSide * 0.095, 48, 80)` |
| `fireRadius` | `clamp(shortSide * 0.085, 46, 72)` |
| `margin` | `clamp(shortSide * 0.05, 16, 40)` |
| joystick center | `(margin + joystickRadius, height - margin - joystickRadius)` |
| jump center | `(width - margin - jumpRadius, height - margin - jumpRadius)` |
| fire center | `(jumpCenter.x, jumpCenter.y - fireRadius * 1.75)` |

- Кнопка FIRE выше JUMP.
- Радиус захвата — ×1.25.
- Джойстик: max distance `joystickRadius * 0.82`; deadzone 0.12; нормализация `(len - dz) / (1 - dz)`.
- Касания обрабатывать по `Touch.fingerId`, независимо:
  - сначала UI-блокеры (hotbar, team select, back button);
  - затем джойстик, jump, fire, look.
- FIRE + drag = продолжать огонь и вращать камеру.
- Look delta — в пикселях, как в Godot.
- Визуал:
  - джойстик: base circle, ring, knob, cardinal ticks;
  - jump: оранжевый круг, стрелка, текст `JUMP`;
  - fire: красный круг, иконка прицела, текст `FIRE`;
  - pulse при нажатии.
- Цвета — как в `mobile_controls.gd`: blue/cyan для джойстика, orange для jump, red для fire.
- UI-блокеры: `WeaponHotbar`, `TeamSelect`, `BackButton`. Health bar не блокирует.
- При выборе команды мобильные контролы **отключить**, чтобы случайные касания не меняли обзор.
- Сохранённые позиции — нормализованные; clamp с `radius + 8`.
- Layout override — preview без обработки ввода.
- В редакторе/на ПК оставить мышь + клавиатуру; тач-эмуляция.

### 7.6. Team select

- Полноэкранный overlay.
- Заголовок `ВЫБЕРИ КОМАНДУ`.
- Подзаголовок `1 СОЮЗНИК  ·  2 ПРОТИВНИКА`.
- Две кнопки: BLUE `(0.18,0.52,1.0)`, RED `(1.0,0.24,0.16)`, размеры:
  - `buttonWidth = clamp(width*0.28, 190, 430)`;
  - `buttonHeight = clamp(height*0.24, 110, 230)`;
  - `gap = clamp(width*0.04, 20, 60)`;
  - top = height*0.48; по центру.
- Подсказка `Цвет команды будет у игрока и союзника`.
- После выбора — overlay скрыть, событие `TeamSelected`.
- Не давать выбрать дважды.
- Кнопки должны быть доступны мышью и тачем; клавиатурный фокус — опционально.

### 7.7. Death timer

- Полноэкранный невидимый Control; при смерти показывать панель 380×132 внизу по центру (`y = height * 0.72`).
- Фон `(0.012,0.022,0.038,0.84)`, рамка `(1.0,0.3,0.2,0.85)`, внутренняя рамка белая 0.07.
- Заголовок `ВОЗРОЖДЕНИЕ ЧЕРЕЗ`, 20.
- Число секунд `ceil(remaining)`, 54.
- Полоса прогресса 6 px, красная.
- Видим только на DeathOverlay; HUD при смерти скрывается.

### 7.8. Виньетка низкого HP

- Полноэкранный UI-слой, hidden при HP > 50 и при смерти.
- Порог 50 HP; сила `(50 - hp) / 49`, clamp 0..1.
- Intensity: `lerp(0.09, 0.82, strength)`.
- Шейдер/материал из 2.7; tint `(0.72,0.015,0.01)`.
- Не перекрывать прицел и меню; mouse ignore.

### 7.9. Performance overlay

- Позиция (20, 84), ширина 330.
- Строки: FPS; `Полигоны: N`; `Объекты: N в кадре / N на карте`.
- Line height 22, padding 8, фон `(0.008,0.02,0.035,0.78)`, рамка cyan.
- Обновление 0.25 с.
- Показывать только если включён хотя бы один тоггл: `show_fps`, `dev_show_polygons`, `dev_show_objects`.
- Unity: FPS — `1/Time.unscaledDeltaTime` (сглаживать), полигоны — `ProfilerRecorder`/`MeshFilter` кэш, объекты — кэш активных `Renderer`/`GameObject` (не `FindObjectsOfType` каждый кадр).
- Числа форматировать с пробелами тысяч.

### DoD модуля 7

- HUD полностью читаем на 1280×720, 16:9, 20:9 и 4:3.
- Три пальца одновременно: движение + обзор + огонь.
- FIRE + drag вращает камеру, огонь не прерывается.
- JUMP и FIRE не перекрывают хотбар и не срабатывают над UI.
- Смерть/респавн корректно скрывают/показывают HUD.
- Виньетка появляется с 50 HP.
- Хотбар показывает 8 слотов, активный/неактивный/unowned, патроны.
- Позиции кнопок сохраняются и восстанавливаются при смене разрешения.
- Safe area учитывается; на вырезе ничего не обрезается.
- Нет GC-alloc в HUD каждый кадр.

**Не входит:** главное меню, настройки, качество, арсенал-UI.

---

## Модуль 8. Меню, настройки и мета-UI

**Цель:** главное меню с живой 3D-сценой, все настройки, панель разработчика, редактор кнопок, баннеры бенчмарка и корректное применение качества/звука/FPS.

**Источники:**
- `scripts/ui/main_menu.gd`
- `scripts/ui/settings_panel.gd`
- `scripts/ui/menu_style.gd`
- `scripts/ui/developer_panel.gd`
- `scripts/ui/control_layout_editor.gd`
- `scripts/game_settings.gd` — качество, звук, FPS, автоопределение.
- `scenes/main_menu.tscn`
- `README.md` — «Главное меню и настройки», «Оптимизация».

### 8.1. Главное меню

3D-сцена:

- `arena_bits` как фон.
- Потолок `MenuCeiling`: Box 20×0.18×20, pos y=4.1, material `(0.16,0.17,0.19)`, no shadow.
- `HeroPlatform` в `(2.8, 0, 1.35)`:
  - Base cylinder top 1.18 / bottom 1.3 / height 0.16, pos y=0.08, material metallic 0.5 / rough 0.32;
  - Ring torus inner 1.12 / outer 1.23, pos y=0.165, emission cyan energy 3.4;
  - PlatformLight omni `(0.12,0.82,1.0)`, energy 1.8, range 3.2.
- Hero: player prefab, `(2.8,0.16,1.35)`, scale 1.08, team blue, weapon A, `local_controller=false`, collision off, `set_display_pose`.
- HeroKeyLight: `(4.2,3.1,3.5)`, color `(0.72,0.9,1.0)`, energy 2.2, range 5.5, shadows.
- HeroRimLight: `(1.2,2.2,-0.4)`, color `(0.16,0.68,1.0)`, energy 2.6, range 4.5.
- MenuCamera: `(5.8,1.8,5.3)`, fov 46, near 0.05, far 60, look at `(1.85,1.15,1.35)`.
- Убрать pickup A/C из меню, чтобы они не выглядели дронами.

UI (программно в оригинале, в Unity — префабы):

- Фон: затемнение 0.08 + горизонтальный градиент navy.
- Eyebrow `ARENA COMBAT PROTOCOL`, 15, cyan.
- Логотип `QBLASTER`, 82, gold, outline navy 13, shadow.
- Верхняя панель справа: emblem `⬡`, `[LV. 08] BLUE UNIT`, XP bar 72/100, coins `⚙ 0`, energy `ϟ 0`.
- Кнопки:
  - `ИГРАТЬ` + `DEATHMATCH ›` — большая оранжевая, слева;
  - `▰ АРСЕНАЛ`;
  - `⚙ НАСТРОЙКИ`;
  - `●● ДРУЗЬЯ`;
  - `↪` выход;
  - футер `VERSION 2.0 // READY TO BATTLE`.
- Стиль: cyan/gold/navy, скосы/рамки 1–3 px, радиус 6–14, hover.
- Друзья — модальное окно с текстом «Список друзей появится в следующем обновлении.» и кнопкой НАЗАД.
- `Esc`: если открыты настройки — назад; если друзья — закрыть; иначе ничего.
- Переходы: ИГРАТЬ → main; АРСЕНАЛ → arsenal; ВЫЙТИ → quit.
- Не добавлять анимацию камеры/переходы, которых нет.

### 8.2. Настройки

Четыре вкладки: `ЗВУК`, `ИГРА`, `ГРАФИКА`, `СЕТЕВОЙ РЕЖИМ`.

**ЗВУК:**

- Общая громкость 0..1, шаг 0.01, отображение `%`.
- Применяется к Master, сохраняется.
- Поясняющий текст.

**ИГРА:**

- `Счётчик FPS`: живой FPS + тоггл ВКЛ/ВЫКЛ.
- `РЕЖИМ РАЗРАБОТЧИКА`.
- Чувствительность 0.25..2.5, шаг 0.05, `%`.
- Длина прицела 3..24, толщина 1..8 (шаг 0.5), зазор 0..24.
- Цвет прицела (без alpha), живой preview.
- Кнопка `ПЕРЕМЕСТИТЬ КНОПКИ УПРАВЛЕНИЯ`.
- Все изменения — сразу в SettingsService.

**ГРАФИКА:**

- FPS-лимит: 30 / 60 / 90 / БЕЗ ОГРАНИЧЕНИЙ.
- Тени: ВЫКЛ / НИЗКИЕ / СРЕДНИЕ / МАКС.
- Сглаживание: ВЫКЛ / FXAA / MSAA 2x / MSAA 4x.
- Пресеты: МИН / СРЕДНИЕ / МАКС.
- Качество разрешения 0..3: Низкое / Среднее / Высокое / Максимальное.
- Показ фактического масштаба и размера 3D-буфера.
- Устройство: GPU + количество потоков CPU.
- Авторекомендация.
- Кнопка `ВЫБРАТЬ АВТОМАТИЧЕСКИ`.
- Пояснение.

**СЕТЕВОЙ РЕЖИМ:** пустая вкладка, как в оригинале. Не придумывать функциональность.

Поведение:

- Открывается на вкладке «ИГРА».
- Закрытие блокируется, если открыт редактор кнопок или панель разработчика.
- `Esc`/`handle_back` закрывает дочерние панели первыми.
- Все настройки сохраняются сразу, без кнопки «Применить».

### 8.3. Качество и рендер

Портировать `GameSettings`:

| Параметр | Значение |
|---|---|
| `QUALITY_SCALES` | 0.55, 0.70, 0.85, 1.0 |
| `MOBILE_MAX_HEIGHTS` | 540, 640, 720, 900 |
| `ADAPTIVE_MIN_FACTOR` | 0.75 |
| `ADAPTIVE_STEP` | 0.05 |
| `FPS_LIMITS` | 0, 30, 60, 90 |
| `MOBILE_TUNING_VERSION` | 1 |
| Render scale | `clamp(min(QUALITY_SCALES[q], maxHeight / screenHeight), 0.25, 1.0) * adaptiveFactor` на mobile; на desktop — `QUALITY_SCALES[q]` |
| Render size | screenSize * renderScale |

Адаптивное разрешение:

- Только mobile, только если `adaptive_resolution` и `fps_limit != 30`.
- Раз в 1 с:
  - FPS < 50 → factor −0.05 (не ниже 0.75);
  - FPS > 58 → factor +0.05 (не выше 1.0).
- При смене качества/предела — factor = 1.0.
- Бенчмарк отключает адаптацию.

Тени:

- 0 — off.
- 1 — 2 каскада, 30 м, atlas 1024.
- 2 — 2 каскада, 60 м, atlas 2048 mobile / 4096 desktop.
- 3 — 4 каскада, 120 м, atlas 2048 mobile / 4096 desktop.
- В URP: main light shadows, shadow resolution, cascade count, max distance; менять через Quality-ассеты или runtime-настройки URP Asset. Если runtime-смена невозможна без пересоздания ассета — создать 4 готовых URP Asset и переключать.

Сглаживание:

- 0 — off.
- 1 — FXAA (URP Volume).
- 2 — MSAA 2x.
- 3 — MSAA 4x.
- MSAA задаётся в URP Asset; проще 4 варианта ассетов или 2 (off/2x/4x).
- FXAA включать/выключать через Volume.

FPS:

- `Application.targetFrameRate = 0`? В Unity «unlimited» = `-1`; для 30/60/90 — соответствующее число.
- `QualitySettings.vSyncCount = 0`.
- На мобильном дефолт 60; на desktop — unlimited.

Автоопределение качества:

1. Если GPU-строка содержит `llvmpipe`, `softpipe`, `software`, `swiftshader` → 0.
2. `mali-g52`, `mali-g51` → 1.
3. `mali-g31`, `mali-t`, `powervr` → 0.
4. Любая другая `mali` → 1.
5. Mobile:
   - RAM < 4 GB → 0;
   - CPU ≥ 8 и RAM ≥ 8 GB → 2;
   - иначе 1.
6. Desktop discrete:
   - CPU ≥ 8 и (RAM ≤ 0 или ≥ 8 GB) → 3;
   - иначе 2.
7. Desktop integrated: RAM ≥ 8 GB → 2, иначе 1.
8. Иначе 1.

В Unity `SystemInfo.graphicsDeviceName`, `processorCount`, `systemMemorySize` (MB), `graphicsDeviceType`; тип GPU (discrete/integrated) Unity напрямую не даёт — использовать эвристику по имени/вендору и задокументировать.

Одноразовая миграция mobile-настроек:

- Если `tuningVersion < 1`:
  - `graphicsQuality = min(current, recommended)`;
  - `shadowQuality = min(current, 1)`;
  - `antialiasing = 0`;
  - `fpsLimit = 60`, если 0 или > 60;
  - сохранить `tuningVersion = 1`.

### 8.4. Панель разработчика

- Модальное окно 600×470.
- Тогглы: `Полигоны в кадре`, `Объекты в кадре и на карте`.
- Кнопка `▶ ЗАПУСТИТЬ БЕНЧМАРК`.
- Кнопка `ЗАКРЫТЬ`.
- Тогглы сохраняются в настройках и управляют overlay из модуля 7.
- Бенчмарк: закрыть панель и настройки, запустить runner, показать progress overlay, затем results plate.

### 8.5. Редактор положения кнопок

- Полноэкранный overlay.
- Preview `MobileControls` без ввода.
- Заголовок `РАСПОЛОЖЕНИЕ КНОПОК`.
- Подсказка `Перетаскивай джойстик, JUMP и FIRE в удобное место`.
- Кнопки `ОТМЕНА`, `СБРОСИТЬ`, `СОХРАНИТЬ`.
- Drag мышью/тачем; clamp `radius + 8`.
- Нормализованные координаты.
- При сохранении — `SettingsService.SetControlPositions`, закрыть.
- При отмене — не сохранять.
- При сбросе — `(-1,-1)`.

### DoD модуля 8

- Меню выглядит как оригинал, кнопки работают, герой анимирован, камера правильная.
- Все 4 вкладки открываются; сетевая пустая.
- Настройки сохраняются и применяются после перезапуска.
- FPS-лимит, тени, AA, качество и адаптивное разрешение работают.
- Автоопределение качества выдаёт разумный пресет.
- Редактор кнопок сохраняет и сбрасывает позиции.
- Панель разработчика включает overlay.
- Бенчмарк можно запустить из меню.
- Шрифты/кириллица без квадратов.

**Не входит:** main/arsenal сцены, финальная сборка.

---

## Модуль 9. Сцены и игровые режимы

**Цель:** собрать полноценный игровой цикл: меню → main → выбор команды → бой → смерть/респавн → выход; меню → арсенал → назад. Перенести уровни, свет, расстановку и flow.

**Источники:**
- `scenes/main.tscn`
- `scenes/main_menu.tscn`
- `scenes/arsenal.tscn`
- `scenes/levels/arena_bits.tscn`
- `scenes/levels/arena.tscn` (legacy, не использовать)
- `scripts/main.gd`
- `scripts/ui/arsenal.gd`
- `scripts/ui/main_menu.gd` — переходы.
- `scripts/props/mannequin_manager.gd`
- `README.md` — «Арсенал», «Что уже есть».

### 9.1. Активная арена `arena_bits`

Геометрия 20×20 м:

- Пол: коллизия 20×0.5×20, центр y=−0.25; 25 плит 4×4 м в точках X/Z от −8 до +8 с шагом 4, y=−0.5.
- Стены: 4 стороны, по 5 сегментов 4×4 м:
  - north z=−10, south z=+10, east x=+10, west x=−10;
  - коллизия стены 4×4×0.53, центр y=2;
  - север: Wall, Decorated, Decorated, Decorated, Wall;
  - юг: Decorated, Wall, Wall, Wall, Decorated;
  - восток/запад: Wall, Wall, Decorated, Wall, Wall;
  - все стены — `bullet_decal`.
- Колонны `Pillar_B`: `(±7, 0, ±7)`, коллайдер 1×4.1×1, центр y=2.05.
- Кубы `Primitive_Cube_Small`: `(±6,0,−4.5)` и `(±6,0,5)`, коллайдер 2×2×2, центр y=1.
- Паллеты: `(−3.5,0,−7)`, `(3.5,0,−7)`, `(−8.2,0,2.5)`, `(8.2,0,2.5)`, коллайдер 2×1.5×2, центр y=0.75.
- `WeaponPickupA` `(3.6,0,4)`, `WeaponPickupC` `(−3.6,0,4)`.
- Spawn `(0,0,6)`.
- `CameraCeiling`: StaticBody, слой camera_blocker, Box 60×0.2×60, y=3.9, без меша. См. 9.2.
- Свет:
  - environment: background `(0.025,0.035,0.055)`, ambient `(0.55,0.66,0.82)`, energy 0.9;
  - Sun: rotation −48/−35/0, color `(1,0.95,0.82)`, energy 1.35, 2 каскада, shadows;
  - CyanLight `(−6,3.3,−6)`, color `(0.3,0.75,1)`, energy 1.1, range 8;
  - WarmLight `(6,3.3,5.5)`, color `(1,0.55,0.25)`, energy 1.0, range 8.
- Потолка нет; не добавлять.
- Пол не отбрасывает тени.

### 9.2. Решение по CameraCeiling

В коде:

- `CameraCeiling` — слой `camera_blocker` (4).
- `Player/_setup_camera()` ставит `_camera_shape.collision_mask = 2`, backstop-луч тоже маска 2.
- Следовательно, **камера не видит CameraCeiling**, хотя README утверждает, что видит (`2 | 4`).

Это расхождение. Для миграции:

- **Вариант A (паритет текущего поведения):** камера сталкивается только с World, потолок не работает.
- **Вариант B (замысел README):** камера сталкивается с World + CameraBlocker и не поднимается выше 4 м.

Рекомендация: реализовать вариант B как исправление, но зафиксировать в QA, что это отличие от текущей сборки. Если нужен строгий паритет — вариант A, но тогда убрать CameraCeiling из сцены, чтобы не было мёртвого объекта.

### 9.3. Main scene и flow

Состав:

```text
Main
├─ Arena (arena_bits)
├─ Player
├─ MannequinManager
├─ WallGun
├─ DeathCamera
├─ HUD (Canvas)
│  ├─ LowHealthVignette
│  ├─ MobileControls
│  ├─ Crosshair
│  ├─ WeaponHotbar
│  ├─ TeamSelect
│  └─ HealthBar
└─ DeathOverlay
   └─ DeathTimer
```

Старт:

1. Игрок появляется на `Arena/Spawn` `(0,0,6)`.
2. Применить настройки: sensitivity ×, crosshair, HUD.
3. Подключить mobile controls к игроку.
4. Подключить HUD к инвентарю/health.
5. Игрок: физика выключена, VisualRoot скрыт, коллайдер отключён.
6. Показать TeamSelect.
7. WallGun молчит, пока player physics disabled.
8. MannequinManager ждёт команду.

После выбора команды:

- `player.SetTeam(team)`;
- `healthBar.SetTeam(team)`;
- `player.SetPhysicsEnabled(true)`;
- `player.SetSelectionHidden(false)`;
- `mannequinManager.StartWithTeam(team)`;
- скрыть TeamSelect;
- включить мобильные контролы.

Смерть:

- HUD скрыть;
- DeathCamera включить;
- DeathTimer показать;
- управление отключить.

Респавн:

- HUD показать;
- PlayerCamera включить;
- DeathCamera выключить;
- DeathTimer скрыть;
- здоровье 100, позиция spawn, патроны не меняются.

Выход:

- `Esc` в main — quit приложение (как в оригинале). На Android back — тоже quit; лучше добавить подтверждение, но это изменение поведения.
- В арсенале `Esc` — назад в меню.

DeathCamera main:

- позиция `(-8.8, 6.2, 8.8)`;
- look at `(0, 0.3, -0.5)`;
- fov 68, near 0.05, far 80.

WallGun main:

- позиция `(-9.55, 1.35, -3)`;
- ствол в комнату;
- setup(player).

### 9.4. Arsenal scene

Геометрия:

- 32×20 м: X −16..+16, Z −10..+10.
- Пол: 8×5 плит 4×4, X −14..+14, Z −8..+8; y=−0.5; коллизия 32×0.5×20, центр −0.25.
- Стены: north/south по 8 сегментов (32 м), east/west по 5 (20 м), все `Wall`, коллизия 4×4×0.53, центр y=2.
- Колонны: `(±15,0,8.5)`.
- Кубы: `(±14,0,4)`.
- Паллеты: `(±9,0,8.3)`.
- Потолок-меш 36×0.2×24, y=5.7, no shadow; 6 световых панелей 2.4×0.06×0.6.
- CameraCeiling 80×0.2×80, y=3.9, слой camera_blocker.
- Свет: environment ambient 1.12; Sun 1.3; Cyan/Warm по 18; TargetLightWest/East 14; CenterFill 1.15/20.
- Дисплеи: X `−14,−10,−6,−2,2,6,10,14`.
  - Target: pos `(0,2.4,−9.72)`, slot 1..8.
  - Pedestal: pos `(0,0,−7)`, scale 1.3.
  - B/A/C — с оружием, буквой, светом, pickup trigger.
  - D–H — пустые, серое кольцо `(0.2,0.36,0.46)`, без триггера.
- Player `(0,0,6)`, blue, pitch 2°.
- DeathCamera `(0,7.5,13)`, fov 68, far 100.
- WallGun `(15.706,1.428,5.999)`.
- HUD такой же, но без TeamSelect; добавляется Arsenal UI:
  - title `АРСЕНАЛ`, 30, gold, top center;
  - subtitle `8 МИШЕНЕЙ  //  3 ПУШКИ`, 12, cyan;
  - back button `← НАЗАД` справа сверху;
  - hint `ESC — В МЕНЮ`;
  - back button — UI blocker.
- `Esc` — назад.

Арсенал-логика:

- Player сразу активен, team blue.
- Мишени 8, HP 100, DOWN 5 с.
- Pickup A/B/C: 30 патронов, 8 с, принудительная экипировка.
- D–H — пустые пьедесталы, но мишени над ними стреляются.
- WallGun стреляет, если игрок на линии.

### 9.5. Legacy arena

`scenes/levels/arena.tscn` — старая комната 20×20:

- кастомные шейдеры `grid_floor`, `wall_panel`, `crate`;
- платформа, рампа, ящики, колонны, вывески `Q // ARENA 01` / `SMALL ROOM // MOBILE BUILD`;
- один манекен и один pickup A;
- Spawn `(0,0,6.5)`;
- туман.

Ни одна активная сцена её не инстансит. В MVP **не переносить**. Она полезна как референс для 3 spatial-шейдеров и старого освещения. Если понадобится — вне текущего плана (после завершения игры).

### 9.6. SceneLoader

- Асинхронная загрузка без фейда (оригинал меняет сцену мгновенно).
- При выгрузке: освободить эффекты, отменить корутины, скрыть/уничтожить HUD.
- `GameServices` не уничтожать.
- `AudioListener` — один на активную камеру.
- `Time.timeScale = 1` при загрузке.

### DoD модуля 9

- Полный цикл: меню → main → выбор команды → бой → смерть → респавн → выход.
- Меню → арсенал → назад.
- Все три пушки работают в main и арсенале.
- Турель работает в обеих сценах.
- 8 мишеней и 3 пьедестала в арсенале.
- HUD/мобильное управление не остаются от предыдущей сцены.
- Нет missing references, дублей AudioListener, утечек эффектов.
- CameraCeiling решение зафиксировано.

**Не входит:** бенчмарк, сборка, оптимизация, сеть.

---

## 11. Общая Definition of Done

Перенос считается завершённым, когда:

1. Все 9 модулей приняты.
2. Игровой цикл полностью проходим без Godot.
3. Все числа и тайминги совпадают с оригиналом, кроме явно принятых отклонений.
4. Три оружия, три манекена, турель, арсенал и HUD работают.
5. Настройки сохраняются и применяются.
6. Мобильное управление работает тремя пальцами.
7. Reference-устройство держит целевой FPS.
8. Сборки Windows/Android собраны и проверены.
9. Лицензии и known issues оформлены.
10. Godot-проект остаётся доступным как эталон, но не является зависимостью Unity-билда.

---

## 12. Риски и как их снижать

| Риск | Проявление | Снижение |
|---|---|---|
| Оси/масштаб | оружие в спине, стены не 4 м, камера смотрит назад | `AxisProbe`, ручная проверка каждого префаба, не копировать Transform3D |
| Отрицательный масштаб | инвертированные нормали, невидимые модели | убрать `(-1,1,-1)`, разворачивать пивот/модель |
| Скелет/Avatar | анимации не играют, сокет не в руке | Generic rig, один Avatar, тест Idle_A |
| Маркеры оружия | ствол вбок, рукоять не в кисти | калибровочная сцена, B эталон, A/C проверить |
| Поза стрельбы | рывок руки, оружие смотрит вбок | Animator Layer или процедурный LateUpdate, тест на бегу/прыжке |
| CameraCeiling | камера за стеной/над стеной | решение A/B, тест у всех стен |
| 3D-иконки | 8 RenderTexture каждый кадр | запечь иконки, уничтожить камеры |
| UI-слой | HUD перекрывает кнопки, тач не доходит | UI-блокеры, safe area, event system |
| Шрифты | квадраты в русском тексте | TMP fallback, глиф-тест |
| Качество/AA | runtime-смена URP Asset ломается | 4 Quality Asset, тест на устройстве |
| Аудио | два AudioListener, звук не 3D | один listener, spatialBlend, тест |
| Бенчмарк | манекены без команды не получают урон | решить: паритет или red team |
| Сеть | `CharacterController` не детерминирован | изолировать Simulate, не обещать netcode |
| README устарел | неверные тайминги C/камеры | код — источник истины, раздел 13 |

---

## 13. Расхождения, баги и решения

Это важно: README и код местами расходятся. Перед портом нужно принять решение по каждому пункту.

### 13.1. `arena.tscn` — мёртвая сцена

`scenes/levels/arena.tscn` не инстансится ни в `main.tscn`, ни в `main_menu.tscn`, ни в `arsenal.tscn`. Активная арена — `arena_bits.tscn`. Не тратить время на legacy-арену в MVP.

### 13.2. CameraCeiling не работает

Код ставит маску камеры `2` (World), а `CameraCeiling` — слой 4 (CameraBlocker). README утверждает `2 | 4`. Решение: 13.2 A/B. Рекомендуется исправить на B и записать отклонение.

### 13.3. Темп C

README в одном месте говорит `0.12 с`, в другом — `0.12` для «остальных». Код:

- `WEAPON_FIRE_INTERVALS["c"] = 0.5`;
- `WEAPON_BURST_COUNTS["c"] = 3`;
- `WEAPON_BURST_SHOT_INTERVALS["c"] = 0.08`.

То есть C стреляет очередью 3 выстрела с интервалом 0.08, затем пауза 0.5. **Код — истина.** Не переносить 0.12.

### 13.4. README говорит, что урон не реализован

Раздел «Pickup, инвентарь и панель оружия» содержит устаревшую строку «Логика урона пока не реализована». Фактически урон реализован в `player.gd` и манекенах. Код — истина.

### 13.5. Headshot — только косметика

`is_headshot` влияет на цвет прицела (0.03 с), но не на урон. Не добавлять множитель урона без отдельного решения.

### 13.6. Только B имеет звук

A, C, турель, попадания, смерть и UI без звука. Это не баг, а текущее состояние. Не добавлять звуки «для полноты» в паритетную ветку.

### 13.7. D–H — заглушки

Сцены оружия D–H существуют и рендерятся в хотбаре, но не открыты и не имеют уникальных статов. Не придумывать им геймплей.

### 13.8. Бенчмарк-манекены без команды

12 дополнительных манекенов в бенчмарке не получают team, поэтому не считаются врагами и не получают урон. Если это нежелательно — назначить red и зафиксировать отклонение.

### 13.9. Ориентация не задана в project.godot

README говорит landscape, но в `project.godot` нет `display/window/handheld/orientation`. В Unity явно выставить landscape.

### 13.10. Шрифты

Основной шрифт проекта — Lilita One, но в репозитории нет файла его лицензии. Russo One — OFL. HUD/меню в разных местах используют разные шрифты и fallback. В Unity centralize: Lilita для логотипа/крупных цифр, Russo для русского UI, TMP fallback. Проверить лицензию Lilita One перед релизом.

### 13.11. Release keystore

`export_presets.cfg` использует debug-keystore и пароли для release. Файл в `.gitignore`, но если он попал в артефакты — не переносить. В Unity создать нормальный release keystore, хранить в CI secrets.

### 13.12. Два независимых таймера респавна

`HealthBar` и `DeathTimer` оба считают 5 секунд независимо, могут расходиться. В Unity использовать единый `PlayerLifecycle.RespawnRemaining`.

### 13.13. Friendly fire impact flash

При попадании в союзника `_spawn_impact` всё равно срабатывает (до проверки врага), но цифры/искры нет. Решить, сохранять ли этот мелкий эффект.

### 13.14. Safe area

Оригинал не учитывает вырезы/скругления. В Unity добавить safe area — это улучшение, не ломающее геймплей.

### 13.15. Комментарии README про «8 пушек»

В меню/хотбаре 8 слотов, но реально работают 3. Не confusing: D–H — future placeholders.

---

## Приложение A. Быстрый справочник чисел

### Игрок

- HP 100; respawn 5 с.
- Run 6.5; back 0.55×; accel 42; decel 55; air 14.
- Jump 7; gravity 18; coyote 0.12; buffer 0.15.
- Camera fov 84; near 0.05; far 80; shoulder 1.25; height 0.35; distance 3.3; hide 1.5.
- Pitch −62..52; start −15; sens 0.0042 rad/px.
- Shake 0.22 s; 0.0825; roll 0.75°.

### Оружие

- B: 5 dmg; 0.24 s; ∞; spread 3.6°; blue; 3 sounds.
- A: 6 dmg; 0.08 s; 30/60; spread 3.6°; yellow.
- C: 10 dmg; burst 3 × 0.08; cooldown 0.5; 30/60; no spread; green.
- D–H: 10 dmg; 0.12 s; burst 1; no spread.
- First delay 0.1; fire hold 0.18; raise 0.08; lower 0.14.
- Tracer 70; range 100; delay clamp 0.015..0.7.
- Weapon scale 1.35.
- Pickup respawn 8; ammo 30; max 60.

### Цели

- Mannequin 100 HP; flash 0.1; head 1.72; respawn 10; robot center +1.1.
- Arsenal target 100 HP; flash 0.1; respawn 5.
- Wall gun 3 s; 21 dmg; 60 m; tracer 55; flash 0.09.
- Player death 5 s.

### UI

- Reference 1280×720.
- Crosshair gap 7; length 7; thickness 2; dot 1.8; hit 0.2; headshot 0.03.
- Health bar 270×56 at (20,20).
- Hotbar icons 34–96; 8 slots; textures 192.
- Joystick 78–132; jump 48–80; fire 46–72; margin 16–40.
- Death panel 380×132 at 72%.
- Performance overlay 330 wide; 22 line; (20,84).
- Vignette start 50; intensity 0.09..0.82.

### Качество

- Scales 0.55/0.70/0.85/1.0.
- Mobile heights 540/640/720/900.
- Adaptive 0.75..1.0; step 0.05; <50 down; >58 up; 1 s.
- FPS 0/30/60/90; vsync off.
- Shadows 0/1/2/3 with 30/60/120 m.
- AA 0/1/2/3.
- Mobile defaults: shadow 1, AA 0, FPS 60.
- Desktop defaults: shadow 2, AA 1, FPS 0.

### Бенчмарк

- Warmup 2 s; duration 12 s; 12 dummies; camera orbit radius 9; y 3.6; speed 0.45; fov 78.

---

## Приложение B. Инвентарь сцен и ассетов

### Сцены

| Сцена | Назначение | Статус |
|---|---|---|
| `main_menu.tscn` | меню, герой, настройки | активна |
| `main.tscn` | игровая арена | активна |
| `arsenal.tscn` | галерея-тир | активна |
| `levels/arena_bits.tscn` | геометрия арены | инстансится |
| `levels/arena.tscn` | старая арена | не используется |
| `player/player.tscn` | игрок | активна |
| `props/mannequin.tscn` | серый манекен | для бенчмарка/легаси |
| `props/mannequin_blue.tscn` | blue-манекен | активна |
| `props/mannequin_red.tscn` | red-манекен | активна |
| `props/wall_gun.tscn` | турель | активна |
| `arsenal/target.tscn` | мишень арсенала | активна |
| `pickups/weapon_pickup_a.tscn` | pickup A | активна |
| `pickups/weapon_pickup_c.tscn` | pickup C | активна |
| `weapons/blaster_a..n.tscn` | 14 оружий | A–H в инвентаре, I–N не используются |
| `effects/*.tscn` | 7 эффектов | активны |

### Оружие

| Файл | Использование |
|---|---|
| `blasterA` | A, подбор, меню, арсенал |
| `blasterB` | стартовое, арсенал |
| `blasterC` | C, подбор, арсенал |
| `blasterD..H` | слоты D–H, хотбар; не открыты |
| `blasterI..N` | не используются |
| `clipA` | не используется |
| `foamBulletA/B` | не используются |
| `targetA/B` | не используются |

### Окружение

| Ассет | Использование |
|---|---|
| `Floor` | 25 плит арены / 40 плит арсенала |
| `Wall` | стены |
| `Wall_Decorated` | стены |
| `Pillar_B` | 4 колонны |
| `Primitive_Cube_Small` | 4 куба |
| `Pallet_Small_Decorated_A` | 4 паллета |
| `target_wall_large_A` | 8 мишеней арсенала |

### Эффекты

| Файл | Кадры | FPS | Время |
|---|---|---|---|
| muzzle flash | 8 (4×2) | 60 | 0.133 |
| impact sparks | 30 (6×5) | 60 | 0.5 |
| robot blow | 54 (9×6) | 60 | 0.9 |

### Звук

| Файл | Назначение |
|---|---|
| `shotB1.wav` | B, вариант 1 |
| `shot2B.wav` | B, вариант 2 |
| `shot3B.wav` | B, вариант 3 |

---

## Приложение C. Ключи настроек

Оригинал: `user://settings.cfg` (Godot `ConfigFile`).

```ini
[game]
look_sensitivity = 1.0

[crosshair]
length = 7.0
thickness = 2.0
gap = 7.0
color = Color(0.85, 0.98, 1.0, 0.8)

[graphics]
quality = 2
shadow_quality = 2
antialiasing = 1
fps_limit = 0
tuning = 1

[audio]
master_volume = 1.0

[hud]
show_fps = false

[developer]
show_polygons = false
show_objects = false

[controls]
joystick = Vector2(-1, -1)
jump = Vector2(-1, -1)
fire = Vector2(-1, -1)
```

Unity JSON должен сохранить те же смыслы; имена можно сделать camelCase, но добавить `schemaVersion`. Цвет — RGBA float или hex. Позиции — normalized `Vector2`.

---

## Приложение D. Сигналы и API-контракты

### Godot → Unity

| Godot | Unity |
|---|---|
| `signal target_hit(headshot)` | `event Action<bool> TargetHit` |
| `signal health_changed(current,max)` | `event Action<int,int> HealthChanged` |
| `signal died` | `event Action Died` |
| `signal respawned` | `event Action Respawned` |
| `signal changed` (inventory) | `event Action InventoryChanged` |
| `signal active_changed(index)` | `event Action<int> ActiveChanged` |
| `signal team_selected(team)` | `event Action<string> TeamSelected` |
| `signal destroyed/restored` | `event Action Destroyed/Restored` |
| `signal finished` (effect) | `event Action Finished` |
| `signal benchmark_requested` | `event Action BenchmarkRequested` |
| `signal closed` | `event Action Closed` |

### Player API

- `Simulate(PlayerInputFrame, dt)`
- `SetMoveInput(Vector2)`
- `AddLookInput(Vector2 pixels)`
- `RequestJump()`
- `StartFiring()` / `StopFiring()`
- `SetSpawnTransform(Transform)`
- `SetAimPitchDegrees(float)`
- `SetTeam(string)` / `GetTeam()`
- `SetSelectionHidden(bool)`
- `CollectWeapon(string, int)`
- `EquipWeaponScene(WeaponView)`
- `TakeDamage(int, string)`
- `GetHealth()` / `IsAlive()`
- `Respawn()`

### Target API

- `TakeDamage(int amount, Vector3 hitPoint, string attackerTeam)`
- `FlashHit()`
- `IsEnemyOf(string otherTeam)`
- `IsHeadshot(Vector3 hitPoint)`
- `IsAlive`

### Inventory API

- `Collect(string id, int amount)`
- `EquipSlot(int index)`
- `FindSlot(string id)`
- `ActiveSlot()`
- `ConsumeAmmo(int amount)`
- `AddAmmo(string id, int amount)`

---

## Приложение E. Что можно не переносить

- `.godot/`, `.import`, UID, editor state.
- `assets/player_animations.res` — генерируется из FBX.
- `export_presets.cfg` — пересоздать.
- `tools/build_weapon_scenes.gd`, `build_animations.gd`, `build_arsenal.gd`, `build_prototype_arena.gd` — редакторные генераторы Godot; в Unity не нужны. При желании заменить Editor-скриптами.
- `scenes/levels/arena.tscn` — legacy.
- `blastersModel` форматы DAE/OBJ/STL/GLTF, если используете FBX.
- `KayKit` FBX/GLB дубликаты, кроме выбранных.
- `2deffects` листы, кроме трёх используемых; JSON — архив.
- `Isometric/Side` рендеры — только референс/иконки.
- `docs/` — не входит в билд.

---

## Приложение F. Порядок промптов (кратко)

1. **Модуль 1:** Unity-проект, слои, ввод, SettingsService, AudioMixer, Boot.
2. **Модуль 2:** импорт FBX/анимаций/шрифтов/спрайтов/звука, префабы.
3. **Модуль 3:** PlayerMotor, камера, анимации, team, health/death/respawn, debug-сцена.
4. **Модуль 4:** WeaponDefinition, inventory, mount, fire, burst, hitscan, B sounds.
5. **Модуль 5:** mannequin, manager, wall gun, arsenal target, pickups.
6. **Модуль 6:** EffectPool, tracer, muzzle, sparks, flash, hole, damage number, robot blow, audio.
7. **Модуль 7:** HUD, crosshair, health, hotbar, mobile controls, team select, death timer, vignette, perf overlay.
8. **Модуль 8:** main menu, settings, quality, developer panel, layout editor, benchmark UI.
9. **Модуль 9:** main scene, arsenal scene, flow, scene loader, legacy decision.

---

## 14. Итог

Текущий проект — это **локальный мобильный тренировочный шутер с тремя рабочими пушками, манекенами, турелью, арсеналом и развитым HUD/настройками**, а не сетевая игра. При переносе важно не потерять:

- ощущение камеры и движения;
- тайминги оружия (особенно C-burst);
- привязку оружия к руке и позу стрельбы;
- команды и friendly fire;
- пул эффектов и мобильную производительность;
- сенсорное управление тремя пальцами;
- сохранение настроек.

Всё остальное — вторично. Если в ходе порта возникает конфликт между README и кодом, **код текущей сборки важнее**, а отклонение фиксируется в разделе 9.
