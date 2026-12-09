# 02 — Обзор сцен

Разобраны только 5 сцен игрового цикла. Для каждой: назначение → ключевые объекты → «мозг» → подключённые скрипты → внешние ассеты → вход/выход → заметки.

---

## 1. `Boot.unity` (~25 КБ)

**Назначение:** техническая сцена-загрузчик. Не содержит игрового контента, живёт один кадр (пока грузится `MainMenu`).

**Ключевые объекты:**

| Объект | Компоненты | Роль |
|---|---|---|
| (объект с `Bootstrapper`) | `Bootstrapper` | Поднимает сервисы и запускает переход в меню |
| `SceneLoader` | `SceneLoader` (singleton, `DontDestroyOnLoad`) | Грузит `MainMenu`, держит экран загрузки |
| Canvas + `CanvasGroup` | `Canvas`, `CanvasScaler`, `GraphicRaycaster`, `CanvasGroup` | Экран загрузки (alpha 0→1) |
| Camera | `Camera` | Пустая сцена |
| EventSystem | `EventSystem`, Input System UI module | UI-события |

**«Мозг» сцены:** `Bootstrapper` (`Assets/Scripts/Core/Bootstrapper.cs`, 22 строки).

**Скрипты:** `Bootstrapper`, `SceneLoader`.
**Ассеты:** шрифт TMP `LiberationSans SDF`, стандартные URP-материалы UI.

**Вход:** индекс 0 в Build Settings (старт игры).
**Выход:** всегда `MainMenu` (`GameStateMachine.Boot → MainMenu`).

**Заметки:**

* `Bootstrapper` имеет сериализованное поле `MissionRegistry missionRegistry` с комментарием «чтобы грузился раньше UI», но поле нигде не используется — сам реестр грузится позже через `Resources.Load` в `MissionMenuController`.
* `EnsureService<T>` использует `FindFirstObjectByType<T>()` — если сервис уже есть в сцене, дубликат не создаётся.

---

## 2. `MainMenu.unity` (~77 КБ)

**Назначение:** главное меню: видео-фон, три кнопки, панель настроек и (фактически неиспользуемая) панель выбора миссии.

**Ключевые объекты:**

| Объект | Компоненты | Роль |
|---|---|---|
| `MainMenuController` | `MainMenuController` | «Мозг» меню: навигация по панелям, запуск бункера, выход |
| `Canvas` (Screen Space Overlay) | `Canvas`, `CanvasScaler`, `GraphicRaycaster` | Корневой UI |
| `MainPanel` | `SimpleUIScreen` + `CanvasGroup` | Главная панель |
| `PlayButton` / `ContinueButton` / `NewGameButton` / `SettingsButton` / `ExitButton` | `Button`, `Image`, `TMP_Text`, `LayoutElement` | Кнопки старта и настройки: `OnOpenMissions`, `OnContinueGame`, `OnNewGame`, `OnOpenSettings`, `OnExit` |
| `MissionSelectPanel` (prefab instance) | `MissionSelectScreen` | Панель миссий; **в меню не открывается** |
| `SettingsPanel` (prefab instance) | `SettingsPanel`, `SettingsListBuilder` | Панель настроек |
| `VideoBackground` | `VideoPlayer` + `RawImage` → `MenuVideoRT` | Видео-фон (`Art/Videos/24e0aa0c-….mp4`) |
| `MenuCamera` | `Camera` | Камера (в сцене только UI) |
| `EventSystem` | `EventSystem` + `InputSystemUIInputModule` | UI-события |

**«Мозг» сцены:** `MainMenuController` (`Assets/Scripts/MainMenu/MainMenuController.cs`).

**Скрипты:** `MainMenuController`, `SimpleUIScreen`, `MissionSelectScreen` (+ `MissionDetailsPanel` внутри префаба), `MissionCardView` (внутри `MissionCard.prefab`), `SettingsPanel`, `SettingsListBuilder`.

**Ассеты:** `Resources/MissionRegistry.asset`, `Prefabs/UI/MissionSelectPanel.prefab`, `Prefabs/UI/SettingsPanel.prefab`, `Materials/DefaultUI.mat`, `Art/Videos/MenuVideoRT.renderTexture`, `HUF Pack.png`.

**Вход:** из `Boot` (`SceneLoader.LoadAsync("MainMenu")`).
**Выход:** `ИГРАТЬ` / `ПРОДОЛЖИТЬ` / `НОВАЯ ИГРА` → `Bunker(main)`; `Exit` → `Application.Quit()` (в редакторе — остановка Play).

**Сохранения в меню (09.12.2026).** `MainMenuController.Start()` → `RefreshSaveButtons()` показывает ровно один набор кнопок:

| `GameSave.HasSave()` | Видно | Скрыто |
|---|---|---|
| `false` | `PlayButton` («Играть») | `ContinueButton`, `NewGameButton` |
| `true` | `ContinueButton` («ПРОДОЛЖИТЬ»), `NewGameButton` («НОВАЯ ИГРА») | `PlayButton` |

`PlayButton` и `ContinueButton` грузят бункер одним и тем же `LoadBunker()`. «НОВАЯ ИГРА» требует двойного клика в течение 3 с (подпись меняется на «НОВАЯ ИГРА?») и вызывает `GameSave.ResetAllProgress()` — чистит только игровой прогресс, `settings.json` не трогает. Кнопки собирает идемпотентный билдер `Tools ▸ DroneSimulator ▸ UI ▸ Build MainMenu Save Buttons` (`Assets/Scripts/Editor/MainMenuSaveButtonsBuilder.cs`) клонированием `PlayButton`.

**Заметки (важно):**

* `MainMenuController.OnOpenMissions()` (`MainMenuController.cs:59`) **не открывает** панель миссий — он сразу грузит бункер. Поле `missionSelect` и инстанс `MissionSelectPanel` в меню фактически **мёртвый UI**: они только скрываются в `ShowMainPanel()`.
* Подробная диагностика: `verboseLogging = true`, `DumpFields()`, `OnValidate()` с проверкой наличия `CanvasGroup`.
* `Start()` принудительно ставит `Time.timeScale = 1` и разблокирует курсор — защита от возврата из паузы/миссии.

---

## 3. `Bunker(main).unity` (~3.3 МБ)

**Назначение:** «хаб» между миссиями. Полноценная 3D-сцена от первого лица: игрок ходит по бункеру, садится за стол оператора, заходит в «ОС» компьютера и запускает миссии с рабочего стола.

Сцена тяжёлая из-за запечённого освещения и интерьера (`Scenes/Bunker(main)/LightingData.asset`, `Models/Buildings/Base_v1/source/Bunker07Anim.fbx`).

**Ключевые объекты:**

| Объект | Компоненты | Роль |
|---|---|---|
| `Player` | `PlayerController`, `PlayerInteractionDetector`, `BunkerStateRestorer`, `CharacterController`, `Animator` | Игрок + восстановление позы после миссии |
| `Main Camera` | `Camera`, `CameraFollowHead` | Камера следует за костью головы (`Swat.fbx`) |
| `Chair_Blocker` | `ChairInteractable` (+ `Collider`) | Сесть/встать, телепорт на `sitPosition` / `standPosition` (вставание — **справа** от стула) |
| `Interact_OperatorTerminal` | `ComputerInteractable` | Вход в компьютер (только сидя) |
| `ComputerOS` | `ComputerUIController`, `Image` (пластина фона) (+ `CanvasGroup`, `RectTransform`) | Анимированное окно «рабочего стола»; фон — `Textures/DesktopBackground/DesktopBackground_plate.png` |
| `DesktopSweep` | `Image` (лепесток радара), `DesktopRadarSweep` | Дочерний слой фона (индекс 0): вращающийся сектор радара, крутится и при `Time.timeScale = 0` |
| `Btn_Missions` | `DesktopIcon` + `Button` | Иконка «Миссии» на рабочем столе (в свободной левой зоне фона) |
| `Btn_Shop` | `DesktopShopIcon` + `Button` | Иконка «МАГАЗИН» (`anchoredPos (150, −380)`, спрайт `UI Starter Pack_16`): запускает 3D-витрину дронов, а не плоское окно (см. §3.7) |
| `DroneShop` | `DroneShopController` (+ дочерний `DroneShopUI`) | Состояние витрины: каталог `DroneShopEntry`, переключение камеры, спавн/удаление витринной копии дрона (см. §3.7) |
| `DroneShopCamera`, `DroneShopSpawnPoint`, `DroneShopLight` | `Camera` (без `AudioListener`), `Transform`, `Light` | Камера витрины `(−0.84, −0.19, 2.73)`, Эйлер `(4, 6, 0)`, FOV 48 (с 28.11.2026 — дрон кадрируется в левой свободной зоне); точка спавна над деревянным столом `(−1.25, −0.46, 4.95)`; мягкая подсветка над столом. Все выключены вне магазина |
| `MissionSelectPanel` (prefab instance) | `MissionSelectScreen`, `MissionMenuController` | Меню выбора миссий внутри ОС |
| `InteractionCanvas` | `InteractionUIController` | Подсказки взаимодействия (компактные надписи на 75 % высоты и у нижнего края, без плашек); legacy-окна `ShopWindow` / «карта миссий» удалены 03.12.2026 |
| `PauseManager` | `BunkerPauseController` | Пауза по `Esc`, настройки, выход в главное меню |
| `SettingsPanel` (prefab instance) | `SettingsPanel` | Настройки в паузе |
| `BunkerStoryProps` | — (контейнер) | Сюжетный реквизит: кровать, рация, радио (см. §3.1, §3.2) |
| `BunkerStory` | `BunkerStoryProgress`, `BunkerTimeManager` | Сюжетный прогресс: `CurrentDay`, флаги интро/брифинга, событие `OnDayPassed`; по умолчанию **без сохранения** (`persistProgress = false`). С 25.11.2026 рядом живёт игровое время: `FormattedTime`, `OnMinuteChanged`, смена суток при переходе через `06:00` (см. §3.3) |
| `InteractionCanvas/StorySubtitles` | `BunkerStorySubtitles`, `CanvasGroup` | Канал субтитров: реплики героя и командира, опциональная озвучка (шина `Voice`) |
| `InteractionCanvas/StoryFade` | `CanvasGroup`, `Image`, `ScreenFader` | Затемнение при сне и титры; unscaled-время, последний сиблинг канваса. С 25.11.2026 `ScreenFader.SetMessage` обновляет текст на чёрном экране, `FadeOut(message, holdOverride)` задаёт свою паузу |
| `InteractionCanvas/StoryClockHUD` | `BunkerClockHUD`, `Image`, `TextMeshProUGUI` | Часы HUD `ДЕНЬ 1  \|  06:00` в левом верхнем углу (360×72, акцент `#DB143D`); первый сиблинг канваса — `ComputerOS`/пауза его перекрывают; обновление только по событиям (см. §3.3) |
| `InteractionCanvas/CenterReticle` | `CenterReticleController`, `CanvasGroup`, два `Image` (`Shadow`, `Dot`) | **Новое (27.11.2026).** Точка-прицел в центре экрана: круг **7 px** (`alpha 0.55`) с тёмной подложкой **11.5 px**; при наведении на доступный `IInteractable` плавно растёт до ≈11.6 px и `alpha 0.95` (unscaled-время). Сиблинг 1 — под подсказками, субтитрами и всеми модалками; скрывается при `BunkerModalStack.AnyOpen` и разблокированном курсоре. Спрайт `Textures/UI/ReticleCircle.png` (процедурный круг 64×64), у обоих `Image` `raycastTarget = false` (см. §3.8) |
| `InteractionCanvas/ComputerOS/TerminalFooter` | `Image` (фон футера), TMP `Left`, TMP `Center`, `DesktopClock` | Нижняя панель 0…48 px. Слева — `ВЫБЕРИТЕ РАЗДЕЛ` (без изменений), по центру — `Esc / E — выйти` (`anchor/pivot (0.5, 0.5)`, `anchoredPos (0, 0)`, `MidlineCenter`), справа — часы `ДЕНЬ N  \|  ЧЧ:ММ` одной строкой прямо на фоне футера (см. §3.8) |
| `InteractionCanvas/ComputerOS/TerminalFooter/DesktopClock` | `ComputerDesktopClock`, `CanvasGroup`, TMP `Label` | **Новое (27.11.2026).** Часы рабочего стола в правом краю футера: `anchor (1, 0)–(1, 1)`, `pivot (1, 0.5)`, `anchoredPos (−24, 0)` — тот же отступ 24 px, что у `TerminalHeader/Right`; TMP 12 pt `LiberationSans SDF`, белый `alpha 0.45`, `characterSpacing 1.5`, `MidlineRight`, без плашки, красных полос и `Outline`. Источник — `BunkerTimeManager`/`BunkerStoryProgress`, как у `StoryClockHUD`; видны только на рабочем столе (см. §3.8) |
| `Player/Visual/SWAT` | `Animator` (`PlayerAnimator.controller`: `Base Layer` + слой **`WalkieArmLayer`** с `AvatarMask` `Animations/Player/RightArmOnly.mask`, `Override`, `weight 0`), `Geo/Soldier_body` (слой `Default`), `Geo/Soldier_head` (слой 6 `PlayerBody` — камера его не видит), скелет `mixamorig:*` | Основной персонаж от первого лица: родная правая рука поднимается слоем `WalkieArmLayer` (состояния `Empty` / `WalkieReach` / `WalkieHold`), остальное тело остаётся под `Base Layer`; отдельной руки на камере больше нет (см. §3.5) |
| `Player/Visual/SWAT/…/mixamorig:RightHand/WalkieTalkieHandAnchor` | — (Transform внутри родной кости кисти) | Точка хвата рации: `localPos (0.004, 0.085, 0.038)` — карман ладони между большим и согнутыми пальцами; рация доворачивается антенной вверх/панелью к игроку один раз при захвате и дальше жёстко следует за кистью |
| `Main Camera/FillLight` | `Light` (Point, **0.3 / 1.0 м**, без теней) | Мягкая подсветка кисти и рации; `localPos (0, 0.16, 0.26)` — то же место, где раньше стоял свет на корне viewmodel-руки |
| `Canvas`, `EventSystem` | — | UI |

**«Мозг» сцены:** единого нет, сцена управляется связкой:

* `BunkerPauseController` — состояние паузы, блокировка ввода, выход в меню;
* `BunkerStateRestorer` — сценарий возврата из миссии;
* `MissionMenuController` — выбор и запуск миссии;
* `ComputerUIController` — открытие/закрытие ОС и таймскейл.

**Скрипты (16 привязок):** `PlayerController`, `PlayerInteractionDetector`, `CameraFollowHead`, `ChairInteractable`, `ComputerInteractable`, `ComputerUIController`, `DesktopIcon`, `DesktopRadarSweep`, `MissionMenuController`, `MissionSelectScreen`, `InteractionUIController`, `BunkerPauseController`, `BunkerStateRestorer`, `SettingsPanel`, `CenterReticleController`, `ComputerDesktopClock`.

**Ассеты:** `Bunker(main)/LightingData.asset`, `Models/Player/Swat.fbx`, `Models/Player/PlayerAnimator.controller` (параметры `Speed`, `Direction`, `Strafe`, `IsGrounded`, `IsSitting`, `IsTyping`, `WalkieSpeed`; слои `Base Layer` и `WalkieArmLayer` с маской `Animations/Player/RightArmOnly.mask`; состояния `Idle`, `Walk`, `WalkBackward`, `StrafeLeft`, `StrafeRight`, `SitDown`, `SitIdle`, `SitTyping`, `Empty`, `WalkieReach`, `WalkieHold`), клипы `WalkieReach`/`WalkieHold` в `Models/Player/Animations/*.fbx`, `Materials/Soldier_body1.mat`, `Soldier_head6.mat`, `Textures/DesktopBackground/DesktopBackground_plate.png` (статичная пластина рабочего стола), `Textures/DesktopBackground/DesktopBackground_sweep.png` (вращаемый лепесток радара), `Models/Props/Bunker/Asylum_Bed_*.glb` / `Military_Radio_Transceiver_*.glb` / `Citizen_Radio_*.glb` (реквизит `BunkerStoryProps`, см. §3.1).

**Вход:** из `MainMenu` (Play) и из `Debrief` («Вернуться на базу»).
**Выход:** `MissionMenuController.StartMission` → сцена миссии; `BunkerPauseController.ExitToMainMenu` → `MainMenu`.

**Заметки:**

* Здесь **нет** `DroneManager` → `SettingsScope.IsMission == false` → применяются «бункерные» настройки графики.
* `MissionMenuController.Awake()` содержит костыль: если FSM в состоянии `Boot`, он переводит в `MainMenu` (иначе `OpenMissionMenu` не сможет перейти в `MissionSelect`).
* `MissionMenuController.FindBackButton()` ищет кнопку по имени `BackButton` среди всех `Button` в детях, иначе берёт первую попавшуюся — хрупкая привязка.
* `BunkerPauseController` держит **10** сериализованных ссылок и вручную выключает `PlayerInteractionDetector` и `ChairInteractable` (`BlockInput()` / `ReleaseInput()`).
* `BunkerStateRestorer` — единственное место, где «сцена» знает о возврате из миссии; `SceneLoader` её явно ищет и **ждёт** до 3 секунд (`restoreWaitTimeout`).

### 3.1 Реквизит сюжетной ветки: контейнер `BunkerStoryProps` (25.11.2026)

В корне сцены появился пустой контейнер `BunkerStoryProps` (позиция `0,0,0`, без скриптов), в котором лежит весь сюжетный реквизит бункера. Кровать, рация и радио заменены на новые модели из Sketchfab (CC-BY, см. `CREDITS.md`), старые `.glb` удалены.

| Объект | Модель | Мировая позиция (AABB center) | Поворот | Масштаб | Габариты AABB, м | `BoxCollider` (world) |
|---|---|---|---|---|---|---|
| `Prop_MilitaryBed` | Asylum Bed | `(-1.650, -1.035, -3.520)` | `(270, 0, 0)` | `(0.082, 0.1061, 0.1061)` | `1.090 × 1.098 × 2.051` | `1.090 × 1.098 × 2.051` |
| `Prop_WalkieTalkie` | Military Radio Transceiver | `(2.632, -0.121, 0.791)` | `(270, 270, 0)` | `0.0264` (uniform) | `0.053 × 0.300 × 0.083` | `0.053 × 0.300 × 0.083` |
| `Prop_RadioReceiver` | Citizen Radio | `(2.947, -0.376, 3.617)` | `(270, 270, 0)` | `0.713` (uniform) | `0.236 × 0.232 × 0.380` | `0.236 × 0.232 × 0.380` |

Привязка к геометрии (проверено рейкастами по мешам `Bunker07Anim`):

* **Кровать** — низ ножек `y = -1.5844` (визуальный пол), западная стена `x = -2.200` (зазор 4.8 мм), южная стена `z = -4.550` (зазор 4.5 мм). Стоит в углу рядом с `Door1`, ориентация — изголовьем к южной стене, ножками вниз.
* **Рация** — висит на передней панели шкафа `ControlPanel` (плоскость `x = 2.658`), задняя стенка модели прижата вплотную (`max.x = 2.658`), антенной вверх, лицевой панелью в комнату (`-X`). Заменила старый настенный `Prop_FieldTelephone` на том же месте.
* **Радио** — стоит на столешнице консоли (`y = -0.497`), низ модели `y = -0.492` (зазор 5 мм), задняя стенка `x = 3.0656` вплотную к панели индикаторов, передняя панель с верньером развёрнута к оператору. Мониторы (`BigScreenAnim02`, `AVGScreenAnim04`) не перекрываются.

У всех трёх объектов **по одному простому `BoxCollider`** на корне (центр/размер совпадают с AABB рендереров), `MeshCollider` и дочерних коллайдеров нет. С 25.11.2026 на объектах висят сюжетные скрипты, все три переведены на слой **`Interactable` (7)** — иначе raycast-детектор игрока (`interactableLayer = 128`) их не видит (см. §3.2).

### 3.2 Сюжетная интерактивность бункера (25.11.2026)

Спавн игрока перенесён к кровати: `Player.position = (-0.55, -1.60, -3.40)`, `rotation.y = 10°`, лицом в комнату (пересечений с коллайдерами нет — проверено `OverlapCapsule`). `BunkerStateRestorer` эту позицию **не перезаписывает**: он запускает восстановление позы только при `MissionContext.ReturnedFromMission == true` (возврат из миссии), а `MainMenuController.OnOpenMissions()` явно ставит флаг в `false`.

| Объект | Скрипт | Поведение |
|---|---|---|
| `Prop_MilitaryBed` | `BunkerBedInteractable` | Подсказка `E — Спать`; затемнение через `ScreenFader`, на чёрном экране — ускоренная прокрутка часов до `06:00` (`BunkerTimeManager`), управление отключается только на время перехода, затем `BunkerStoryProgress.AdvanceDay()` → `OnDayPassed(newDay)` и субтитр «День N.» (см. §3.3) |
| `Prop_WalkieTalkie` | `BunkerWalkieTalkieEvent` | Первый запуск: реплика героя «Я в бункере, что мне делать?» → звонок (луп) + пульсирующий `Point Light`; `E — Взять рацию` → вес слоя `WalkieArmLayer` у родной правой руки `SWAT` плавно растёт `0 → 1` за 0.2 с, в слое играет обрезанный `WalkieReach`, захват срабатывает по фактическому концу клипа (`normalizedTime ≈ 1`) → рация переносится в `WalkieTalkieHandAnchor` (родная кость `mixamorig:RightHand`) → `CrossFade` в застывшую позу `WalkieHold` и удержание под двухстрочную реплику командира «Ну что, салага, готов к службе?\nСадись за терминал — начни с инструктажа.» (`duration = 7` с) → рука с рацией снова протягивается к панели (`WalkieReach 0 → 1`), в точке максимального выноса рация возвращается на стену, и только потом пустая рука опускается (`WalkieReach 1 → 0` + вес слоя `1 → 0`) → `OnCommanderBriefingFinished` (см. §3.6). **С 09.12.2026** после прохождения «Тренировки» рация звонит **второй раз** (`combatBriefingLine`, `duration = 7` с): «Хорош, солдат, теперь ты готов к боевым действиям.\nДля тебя есть задание — пройди первую миссию.»; ответ на этот звонок открывает `FirstMission(Forest)` (см. §3.10) |
| `Prop_RadioReceiver` | `BunkerRadioController` | `E` — вкл/выкл с плавным фейдом и подсветкой шкалы; `R` / колесо мыши — переключение волны по кругу со щелчком; пустой список треков → процедурный радиошум без ошибок. Одноразовая реплика-подсказка о приёмнике после интро **отключена** (`showFirstEntryHint = false`, `firstEntryLine.text` пуст) — сам объект, коллайдер и интерактив не менялись |

Дети пропсов, созданные в сцене: `RingAudio` (`AudioSource`, шина `SFX`), `GlowLight` (`Point Light`) у рации; `RadioSpeaker` (`AudioSource`, шина `RadioMusic`), `SwitchClick` (`AudioSource`, шина `SFX`), `DialLight` (`Point Light`) у радио.

UI: `StoryClockHUD` (часы, см. §3.3) стоит первым сиблингом канваса, `StorySubtitles` (тёмная плашка + красный акцент + `Speaker` 26 / `Line` 30 с `Outline`) — четвёртым: над подсказками, под модалками; `StoryFade` — последний сиблинг, у всех графиков `raycastTarget = false`. С 25.11.2026 плашка субтитров стоит на `anchoredPosition (0, 64)` при `pivot (0.5, 0)` — 64…196 px от нижнего края, над `SittingHint` (12…48 px); раньше `pivot` внизу + `y = −365` уводили её целиком за нижнюю границу экрана (см. §3.4).

Аудио: в `Resources/Audio/MainMixer.mixer` добавлена группа **`RadioMusic`** (ребёнок `Master`) и Exposed Parameter **`RadioVolume`**; `AudioBus.RadioParameter`/`AudioBus.Radio`, в `AudioApplier` радио идёт по громкости музыки (с учётом `duckOnMenus`).

### 3.3 Игровое время, HUD часов и сон (25.11.2026)

| Объект / скрипт | Что делает |
|---|---|
| `BunkerStory` → `BunkerTimeManager` | Игровое время: старт `06:00` (`startHour = 6`, `startMinute = 0`), ход `1 реальная секунда = 1 игровая минута` (`minutesPerRealSecond = 1`). Тикает по `Time.deltaTime` и с 28.11.2026 **идёт в `ComputerOS`, «Миссиях» и «Магазине»** (`BunkerModalStack.FreezesTime` выключает время только для паузы и настроек) |
| `InteractionCanvas/StoryClockHUD` | Плашка 360×72 в левом верхнем углу (`anchoredPosition 32, −28`), красный акцент `#DB143D` 4 px, разделитель `(1,1,1,0.16)`, TMP 22 с `Outline`; первый сиблинг канваса — `ComputerOS`/`PausePanel` её перекрывают. Текст `ДЕНЬ N  \|  HH:mm`, у всех графиков `raycastTarget = false` |
| `Prop_MilitaryBed` | Сон: блокировка управления → `ScreenFader.FadeOut` с паузой `0.25 с` на чёрном экране → прокрутка `3 с` (`Time.unscaledDeltaTime`, smoothstep) → ровно `06:00` + `AdvanceDay()` → пауза `0.4 с` с текстом `День N — 06:00` → `FadeIn` |
| `StoryFade` → `ScreenFader` | `SetMessage(string)` обновляет текст без перезапуска корутины; `FadeOut(message, holdOverride)` задаёт собственную паузу после полного затемнения (кровать передаёт `0.25`) |

API `BunkerTimeManager`: свойства `CurrentHour`, `CurrentMinute`, `TotalMinutesFromMidnight`, `FormattedTime`, `IsSleeping`; методы `SetTime(hour, minute)`, `AddMinutes(delta)` (переход `23:59 → 00:00`), `GetMinutesUntilMorning(morningHour = 6)` (`06:30 → 1410`, `02:15 → 225`, ровно `06:00 → 1440`), `SetSleeping(bool)`; события `OnMinuteChanged(hour, minute)` и `OnHourChanged(hour)`.

* **Смена суток.** `absoluteMinutes` — монотонные игровые минуты от старта; индекс утра считается как `floor((absolute − 360) / 1440)`, и на каждом его приросте вызывается `BunkerStoryProgress.AdvanceDay()` **один раз**, поэтому игрок, дождавшийся `06:00` без сна, тоже проживает сутки. Во время сна автопереход подавлен (`IsSleeping`) — день двигает кровать, иначе было бы два `AdvanceDay` на одном переходе.
* **Без сохранения.** Время не пишется в `PlayerPrefs`: при первом входе в сессии `BunkerTimeManager` ставит `06:00`, а `BunkerStoryProgress.persistProgress = false` держит `CurrentDay = 1`; каждый запуск `Boot → MainMenu → Bunker(main)` — `День 1, 06:00`. **С 03.12.2026** состояние часов живёт в сессионной статике и двигается `BunkerTimeTicker` (см. §8): время идёт и в `PreparingDemo` / `FirstMission(Forest)`, а при возврате в бункер HUD показывает уже продвинувшиеся часы (сброс — только на новом запуске Play Mode/игры).
* **HUD без `Update`.** `BunkerClockHUD` подписан на `OnMinuteChanged`/`OnDayPassed` и собирает строку только по событиям (раз в игровую минуту).

Проверка (Play Mode 25.11.2026): старт `06:00` и HUD `ДЕНЬ 1  |  06:00`; `05:59 + 1 мин → 06:00` даёт `День 2`; сон с `06:30` прокручивает `1410` минут, фиксируется на `06:00`, подпись `День 2 — 06:00`, управление возвращается, HUD `ДЕНЬ 2  |  06:00`; консоль — 0 ошибок.

### 3.4 Исправление субтитров и рука от первого лица (25.11.2026)

**Симптом.** При входе в бункер и при взятии рации субтитры не появлялись, хотя `CanvasGroup.alpha` доходил до 1.

**Причина.** У `InteractionCanvas/StorySubtitles` стояли `anchorMin/Max = (0.5, 0)`, `pivot = (0.5, 0)` и `anchoredPosition = (0, −365)`: нижняя кромка плашки висела на 365 px ниже нижней границы канваса, верхняя — на 233 px ниже. Плашка целиком была за экраном; очередь реплик, привязки текстов и корутина показа работали.

**Исправление.**

| Что | Значение |
|---|---|
| `StorySubtitles` RectTransform | `anchorMin/Max (0.5, 0)`, `pivot (0.5, 0)`, `anchoredPosition (0, 64)`, `sizeDelta (1120, 176)`, сиблинг-индекс 3 (с 09.12.2026 высота 176 вместо 132 — под двухстрочные реплики; `BunkerStorySubtitles.FitPlateToText()` дополнительно растит плашку под фактический текст) |
| Страховка | `BunkerStorySubtitles.EnsureOnScreenLayout()` в `Start()`: если bounds плашки вышли за канвас, она возвращается к `defaultBottomOffset = 64` с записью в консоль |
| Реплики | `firstRunLine` — `Персонаж / «Я в бункере, что мне делать?» / 4 с`; `briefingLine` — `Командир / «Ну что, салага, готов к службе?» / 5 с` (и дефолты в коде, и значения в сцене) |

**Рука от первого лица.** Отдельной руки на камере больше нет: рацию держит родная правая рука основного персонажа (`Player/Visual/SWAT`), а поднимает её слой `WalkieArmLayer` с маской только на правую руку — см. §3.5. `Main Camera/FirstPersonPlayerArm`, меш `PlayerRightArm.asset` и `PlayerArmViewmodel.controller` удалены.

**Проверка (Play Mode, 25.11.2026).** Плашка: `alpha = 1.00`, 64…196 px от низа, текст героя; после `E` — реплика командира при `alpha = 1.00`, кисть с рацией в кадре (вьюпорт `x 0.67…0.69`, `y 0.29…0.39`); после брифинга рация на стене, субтитры `alpha = 0`. Консоль — 0 ошибок и 0 предупреждений. (Актуальные замеры руки и рации — §3.5.)

### 3.5 Рация в родной руке `SWAT`: AvatarMask + слой аниматора (26.11.2026)

Отдельная viewmodel-рука на камере удалена. Рацию держит **родная правая рука основного персонажа**: анимация поднимает её отдельным слоем `PlayerAnimator`, а маска не даёт слою трогать ноги, туловище, голову и левую руку.

| Что | Решение |
|---|---|
| Маска | `Assets/Animations/Player/RightArmOnly.mask` — humanoid-маска (`transformCount = 0`), включены только `RightArm` + `RightFingers`; плечо `mixamorig:RightShoulder` входит в группу `RightArm`. Маска generic-типа (с transform-путями) здесь не годится: мышечные каналы humanoid-клипов на неё не мапятся |
| Слой | `PlayerAnimator.controller`, слой **`WalkieArmLayer`** (индекс 1): `Override`, `defaultWeight = 0`, `IK Pass` off, маска `RightArmOnly`. В покое вес `0` — рука живёт под `Base Layer` и спокойно висит вдоль тела |
| Состояния | `Empty` (без клипа, `writeDefaultValues = false`, дефолтное), `WalkieReach`, `WalkieHold`; переходов нет — переключение кодом (`Play` / `CrossFadeInFixedTime`). Скорость клипов слоя масштабируется параметром **`WalkieSpeed`**, а не глобальным `Animator.speed` (иначе замедлялась бы и ходьба) |
| Клипы | `Models/Player/Animations/Button Pushing.fbx` → **`WalkieReach`** (кадры **0…34** = 1.13 с, без лупа); `Texting.fbx` → **`WalkieHold`** (кадры **29…30** = 0.033 с, `loopTime = true`). Оба FBX — `Humanoid` + `avatarSetup = CopyFromOther` c `sourceAvatar = SwatAvatar`, т.е. тот же аватар, что у `Animator` персонажа |
| Анкер | `Player/Visual/SWAT/…/mixamorig:RightHand/WalkieTalkieHandAnchor`, `localPos (0.004, 0.085, 0.038)` — карман ладони между её поверхностью (`z ≈ 0.023`) и согнутыми пальцами (`z ≈ 0.045`); `gripLocalOffset (−0.026599, 0.009152, 0.046776)` садит в ладонь середину корпуса рации, а не центр полного AABB |
| Коррекция позы | Клипы Mixamo ставят кисть в позу удержания сама по себе, поэтому в `LateUpdate` доворачивается **только верхняя часть руки**: `mixamorig:RightArm (0, 0, 20)`; плечо `mixamorig:RightShoulder (0, 0, 0)` (ключицу не трогаем — иначе ломается куртка), предплечье `(0, 0, 0)`, кисть `(0, 0, 0)`. Угол масштабируется текущим весом слоя, поэтому коррекция плавно вводится и снимается. Без правки кисть в `WalkieHold` уходит под кадр (`vp.y = −0.286`), с 20° — поднимается к нижней кромке (`vp.y ≈ 0.03`) без выворота локтя/кисти (см. §3.6) |
| Ориентация рации | «Антенна вверх, панель к игроку» считается **один раз** (при захвате и после `CrossFade` в `WalkieHold`); дальше `localRotation` фиксируется, и рация жёстко следует за кистью — при опускании руки мировая вертикаль не перезаписывается |
| Масштаб рации | `wallWorldScale × 0.66 = 0.0174` делится на `lossyScale` анкера (`1.2`, скелет `SWAT` отмасштабирован) → локальный масштаб `0.0145` |
| Подсветка | `FillLight` переехал с удаляемой руки на `Main Camera`: `localPos (0, 0.16, 0.26)`, Point **0.3 / 1.0 м**, без теней |
| Удалено | `Main Camera/FirstPersonPlayerArm` (со своей копией скелета), `Models/Player/PlayerRightArm.asset`, `Animations/Player/PlayerArmViewmodel.controller` |
| Сборка | `Tools ▸ DroneSimulator ▸ Bunker ▸ Build Walkie Arm Assets` (`Scripts/Editor/PlayerWalkieAssetBuilder.cs`: клипы, маска, слой) и `Tools ▸ DroneSimulator ▸ Bunker ▸ Attach Walkie To Player Hand` (`Scripts/Editor/BunkerWalkieHandBuilder.cs`: сцена, анкер, `FillLight`, привязка полей, удаление старых ассетов). Оба идемпотентны |

Проверка (Play Mode, 26.11.2026, игрок стоит в 1.4 м от шкафа лицом к рации): в покое `weight = 0.000` (состояние `Empty`, рация на стене, кисть вне кадра); после `E` вес `0 → 1`, состояние `WalkieReach`, кисть входит в кадр; после субтитров `weight = 0.000`, состояние `Empty`, рация в `BunkerStoryProps` с исходными `localPos/scale`, коллайдер on, `BriefingDone = true`. Консоль — **0 ошибок и 0 предупреждений** (включая выход из Play Mode). Актуальные углы, тайминги и замеры после разбора «перекрученных» смещений — §3.6.

### 3.6 Чистый сток Mixamo, 5 секунд удержания и возврат рации на панель (26.11.2026)

**Симптом.** Рука с рацией в позе `WalkieHold` выглядела вывернутой: локти/кисть ломались офсетными углами `RightShoulder (40, 0, 20)`, `RightArm (−50, −40, 45)`, `RightForeArm (−30, −40, 0)`, которые подбирались численно «чтобы кисть попала в кадр»; в сцене вдобавок лежали другие значения (`(0, −30, 0)`, `(−10, 0, 30)`, `(10, −40, 0)`), а `reachSpeed` был `0.1` — рассинхрон со скриптом и билдером.

**Решение.**

| Что | Значение |
|---|---|
| Офсеты костей | `shoulderLocalEulerOffset (0, 0, 0)`, `foreArmLocalEulerOffset (0, 0, 0)`, `handLocalEulerOffset (0, 0, 0)`; остался **один** лёгкий подъём `upperArmLocalEulerOffset (0, 0, 20)` (см. таблицу замеров ниже) |
| Новые поля компонента | `handBone` (`mixamorig:RightHand`) + `handLocalEulerOffset` — четвёртый слот доворота (`poseStates[4]`); резолвится в `ResolveCharacterArm()` по имени кости |
| Скорости | `reachSpeed = 0.85`, `lowerSpeed = 0.85`, `layerWeightInDuration = 0.2`, `layerWeightOutDuration = 0.25`, `holdBlendDuration = 0.15` |
| Удержание | Новое поле `holdDuration = 5` с: после `CrossFade` в `WalkieHold` рука держит рацию не меньше 5 с (реплика командира идёт параллельно, если она длиннее — ждём и её) |
| Захват | `RaiseArm()` ждёт не расчётное время, а фактический конец клипа: цикл `while (elapsed < reachDuration \|\| GetReachNormalizedTime() < 0.98f)`. Раньше захват срабатывал на `nt = 0.753` — рука не успевала вытянуться |
| Возврат | `ReturnWalkieRoutine()`: `PlayReachToWall()` (`WalkieReach` вперёд `0 → 1` с рацией в руке, вход из `WalkieHold` через `CrossFade` 0.15 с) → **`ReturnToWall()` в точке `t = 1`** → `PlayLowerAndFade()` (`WalkieReach` назад `1 → 0`, вес слоя `1 → 0` за последние `layerWeightOutDuration`, затем `Empty`) |

**Замеры для выбора единственной правки** (Play Mode, поза `WalkieHold`, время заморожено `Time.timeScale = 0`, `Camera.WorldToViewportPoint(WalkieTalkieHandAnchor)`, pitch 15°):

| Офсет верхней руки | `vp.y` кисти | `vp.x` кисти | Комментарий |
|---|---|---|---|
| `(0, 0, 0)` — сток | −0.286 | 0.563 | кисть под нижней кромкой кадра |
| `(20, 0, 0)` | −0.335 | 0.502 | ниже |
| `(−20, 0, 0)` | −0.213 | 0.617 | немного выше, уводит вправо |
| `(0, 20, 0)` | −0.724 | 0.419 | сильно ниже |
| `(0, −20, 0)` | −0.094 | 0.695 | выше, но кисть у правой кромки |
| `(0, 0, 20)` | **−0.023** | **0.490** | лучший вариант: подъём + центрирование |
| `(0, 0, −20)` | −0.674 | 0.666 | сильно ниже |

**Проверка (Play Mode, 26.11.2026, игрок в 1.3 м от панели, взгляд вниз 20°; 4 кадра сняты напрямую с `Main Camera` через `RenderTexture` → `ReadPixels` → PNG):**

| Кадр | Момент | Замер |
|---|---|---|
| `01_reach_mid` | середина потягивания | `WalkieReach nt = 0.453`, вес `1.000`, рация ещё на панели (`inHand = false`), анкер `vp = (0.658, −0.448)` |
| `02_grab_end` | захват | `nt = 0.987` (≈ максимальный вынос), `inHand = true`, анкер `vp = (0.514, 0.260, 0.505)` — кисть с рацией в кадре, запястье без залома |
| `03_hold` | удержание (5 с) | `WalkieHold`, вес `1.000`, анкер `vp = (0.489, 0.035, 0.280)`, `d = 0.338 м` — кисть поднята к нижней кромке, рация (корпус + антенна) видна |
| `04_return_place` | возврат к панели | `WalkieReach nt = 0.860`, `inHand = true`, анкер `vp = (0.488, 0.185)` — рука вытянута к панели с рацией; `ReturnToWall()` сработал на `nt = 0.996` |

Итог прогона: удержание в кадре **5.41 с** (таймер `holdDuration 5.0` + 0.15 с бленда входа + 0.25 с фейдов субтитра), после возврата — `state = Empty`, `weight = 0.000`, рация в `BunkerStoryProps` с исходными `localPos (2.804, −0.492, 1.097)`. Консоль — **0 ошибок и 0 предупреждений**.

### 3.7 Магазин-витрина дронов на рабочем столе (26.11.2026)

Иконка **«МАГАЗИН»** (`ComputerOS/Btn_Shop` — копия `Btn_Missions`: 160×160, `anchoredPos (150, −380)`, спрайт `UI Starter Pack_16` из `HUF Pack.png`, TMP 16 `LiberationSans SDF`) запускает не плоское окно внутри монитора, а **3D-витрину**: `DesktopShopIcon.OnIconClicked()` → `DroneShopController.Open()`.

| Объект сцены | Компоненты | Роль / координаты |
|---|---|---|
| `ComputerOS/Btn_Shop` | `Image`, `Button`, `DesktopShopIcon` | Иконка «МАГАЗИН»; persistent `onClick → DesktopShopIcon.OnIconClicked` |
| `DroneShop` | `DroneShopController` (+ дочерний `DroneShopUI`) | Состояние витрины, каталог из двух `DroneShopEntry`, ссылки на камеру/свет/точку/`ComputerOS`/`StoryClockHUD` |
| `DroneShopUI` | `DroneShopUI` | В `Awake` собирает собственный Canvas (ScreenSpaceOverlay, `sortingOrder = 200`, 1920×1080, ScaleWithScreenSize) — иерархию `InteractionCanvas` не трогает |
| `DroneShopCamera` | `Camera` + `UniversalAdditionalCameraData`, **без `AudioListener`**, `enabled = false` | С 28.11.2026: позиция `(−0.84, −0.19, 2.73)`, Эйлер `(4, 6, 0)` (наклон 4° вниз, 6° вправо — дрон уходит в левую зону кадра); FOV 48, near 0.05, far 60, `cullingMask` как у `Main Camera` |
| `DroneShopSpawnPoint` | — (Transform) | `(−1.25, −0.46, 4.95)` — 0.30 м над столешницей деревянного стола (`y = −0.758`, прямоугольник `x −2.0…0.0`, `z 4.3…5.6`); по X сдвинут влево, чтобы дрон центрировался в свободной зоне |
| `DroneShopLight` | `Light` (Point), `enabled = false` | `(−0.60, 0.60, 4.60)`, intensity 2.2, range 3, мягкие тени — дрон читается на тёмной стене |

**Поток:**

1. Клик по иконке → `Open()`: рабочий стол остаётся **логически открытым** (`IsOpen = true`), но `ComputerUIController.HideForShop()` ставит `CanvasGroup.alpha = 0` и `blocksRaycasts = false`; скрывается `StoryClockHUD`; `Main Camera` выключается, `DroneShopCamera` и `DroneShopLight` включаются; показывается HUD; спавнится дрон №1. Магазин зарегистрирован в `BunkerModalStack`: с 28.11.2026 это модальное окно **без остановки времени** (`Time.timeScale = 1`, игровые часы идут), курсор свободен, пауза по `Esc` не открывается. Подсказки взаимодействия, включая «Встать [Пробел]», на время витрины скрываются (`HideHint()` / `HideSittingHint()`).
2. Листание: `A`/`D`, `←`/`→` или кнопки `◄`/`►` — HUD перерисовывает карточку и счётчик `1 / 2`, копия дрона пересобирается.
3. Вращение — **полные 360° по всем осям без ограничений** (в том числе «вверх ногами»): поворот накапливается кватернионом `AngleAxis(−Δx·sens, camUp) · AngleAxis(Δy·sens, camRight) · target`, поэтому нет gimbal lock и инверсии управления после переворота. `R` или «СБРОСИТЬ РАКУРС» — плавный `Slerp`-возврат к `Quaternion.identity`.
4. `Esc` или «НАЗАД» → `CloseShop()`: копия **уничтожается** (`Destroy`, на столе `0` объектов `DroneShopStage`), HUD скрывается, камера и свет выключаются, `Main Camera` включается, `ComputerUIController.ShowAfterShop()` возвращает рабочий стол, а если игрок всё ещё сидит — возвращается подсказка «Встать [Пробел]».

**Витринная копия** (`DroneShopController.SpawnDrone`):

* префаб инстанцируется под **неактивным** контейнером `DroneShopStage` — `Awake` скриптов полёта не выполняется вообще;
* затем с копии снимаются все компоненты, кроме `Transform`/`MeshFilter`/`MeshRenderer`/`SkinnedMeshRenderer`. Скрипты удаляются **первым проходом и с конца массива**: `UniversalAdditionalCameraData` объявлен с `[RequireComponent(typeof(Camera))]` и мгновенно возвращает удалённую камеру, `DroneFlightController` → `DroneMotors` → `Rigidbody` — та же цепочка (иначе Unity пишет «Can't remove … depends on it»). После этого удаляются `Rigidbody`, `Collider`, `Camera`, `AudioListener`, `AudioSource`, свет, партиклы;
* корневой узел модели принудительно включается (у `ReconDrone.prefab` он выключен, поэтому запись разведчика переведена на `GimbalDrone Variant.prefab` — именно он используется в миссиях), масштаб нормируется по `Renderer.bounds` под `displaySize` (0.62 м разведчик, 0.55 м страйк-дрон), модель центрируется в точке спавна;
* иерархия витрины: `DroneShopStage → YawPitch → Hover → модель`. `DroneShopShowcase` вращает `YawPitch` (yaw и pitch без ограничений, ЛКМ + мышь вне кнопок UI), `Hover` качается по синусоиде ±0.015 м с микро-креном; `DroneShopPropellers` вращает 4 ротора в якорях `MotorFl/Fr/Bl/Br` — в префабах лопасти запечены в меш, поэтому строятся процедурные диск сметания и две лопасти.

**Каталог.** «Дрон-разведчик» (`GimbalDrone Variant.prefab`) и «Страйк-дрон» (`StrikeDrone 1.prefab`); у каждой записи — название, класс/назначение, 7 строк ТТХ и блок «Теория и практика применения» (у разведчика — баланс аэродинамики и времени зависания, Li-Ion на малых токах, высота барражирования; у ударного — Acro без автогоризонта, влияние массы БЧ на тяговооружённость, высокотоковые LiPo).

**Проверка (Play Mode, 26.11.2026):** иконка на месте, камера переключается, дрон парит с вращающимися винтами, поворот 360° и `R` работают, `2 / 2` меняет модель и текст; после «НАЗАД» — `stages = 0`, камера компьютера и рабочий стол восстановлены. Консоль — **0 ошибок и 0 предупреждений**.




### 3.8 Точка-прицел и часы рабочего стола (27.11.2026)

Два HUD-элемента бункера, собранные идемпотентным билдером `Assets/Scripts/Editor/BunkerHudExtrasBuilder.cs` (`Tools ▸ DroneSimulator ▸ UI ▸ Build HUD Extras (Bunker)`; отдельно — `Build Center Reticle (Bunker)` и `Build Desktop Clock (Bunker)`).

| Объект | Геометрия | Поведение |
|---|---|---|
| `InteractionCanvas/CenterReticle` | Корень 24×24 в центре (`anchor/pivot 0.5`, `anchoredPos 0`); `Shadow` **11.5×11.5** `(0, 0, 0, 0.5)`, `Dot` **7×7** `(1, 1, 1, 0.55)`; спрайт `Textures/UI/ReticleCircle.png` (64×64, AA-круг, Sprite, Bilinear, Uncompressed); сиблинг **1** | `CenterReticleController` читает `PlayerInteractionDetector.HasInteractable` (своего рейкаста нет): в покое масштаб 1.0 / `alpha 0.55`, при наведении — 1.65 (`Dot` ≈ 11.6 px) / `alpha 0.95`; сглаживание `1 − exp(−lerpSpeed·Time.unscaledDeltaTime)`. Скрывается сразу (`CanvasGroup.alpha = 0`, масштаб сбрасывается) при `BunkerModalStack.AnyOpen` (ComputerOS, миссии, магазин, пауза, настройки) и при `Cursor.lockState != Locked`; возвращается в тот же кадр, когда окно закрыто и курсор снова захвачен |
| `ComputerOS/TerminalFooter/DesktopClock` | `anchor (1, 0)–(1, 1)`, `pivot (1, 0.5)`, `anchoredPos (−24, 0)`, ширина 300 — правый отступ 24 px, как у `TerminalHeader/Right`; по высоте занимает весь футер (0…48), поэтому радар `SONAR/ONLINE` не перекрывает; один TMP `Label` 12 pt `LiberationSans SDF`, белый `alpha 0.45`, `characterSpacing 1.5`, `MidlineRight`, `NoWrap`, без плашки, акцента `#DB143D`, разделителя и `Outline`; последний ребёнок футера | `ComputerDesktopClock`: `Refresh()` собирает одну строку `lineFormat = «ДЕНЬ {0}  \|  {1}»` из `BunkerTimeManager.FormattedTime` и `BunkerStoryProgress.CurrentDay`, подписан на `OnMinuteChanged`/`OnDayPassed` плюс `Refresh()` в `OnEnable`/`Start`/при показе. Видимость (`LateUpdate`): `computerUI.IsOpen && !missionMenu.IsOpen && !droneShop.IsOpen`; иначе `CanvasGroup.alpha = 0` (объект остаётся активным, подписки живут). В магазине рабочий стол скрыт целиком (`ComputerUIController.HideForShop`), при миссиях скрыт только виджет — сам рабочий стол остаётся за панелью |

Проверка (Play Mode, 27.11.2026 — после перевёрстки футера): в покое `reticleAlpha 1.00 / scale 1.000 / dot alpha 0.550`, `Dot = 7.0×7.0`, `Shadow = 11.5×11.5`; при `HasInteractable = true` (контролируемая установка свойства) — `scale 1.642` (цель 1.65), `dot alpha 0.945`, после сброса — `scale 1.008` (возврат). При открытии `ComputerOS`: `reticleAlpha = 0`, `desktopAlpha = 1`, часы `alpha = 1` и текст `ДЕНЬ 1  \|  06:15` совпадает с `BunkerTimeManager.FormattedTime`; `Left = ВЫБЕРИТЕ РАЗДЕЛ`, `Center = Esc / E — выйти` (`anchoredPos (0, 0)`, `Midline`); правый отступ часов **24.0 px**, верх/низ `48.0 / 0.0` совпадают с границами футера — радар `SONAR/ONLINE` не перекрыт. При открытии «Миссий» `clockAlpha = 0`, после закрытия — снова `1` с актуальным временем; после закрытия `ComputerOS` `clockAlpha = 0`, `reticleAlpha = 1`, `timeScale = 1`, курсор `Locked`. Консоль — **0 ошибок** после компиляции и после Play-прогона.

---

### 3.9 Время, пауза, субтитры, атмосфера и уведомления (28.11.2026)

Комплекс точечных правок бункера. Свет (`Light_Lamp_01…06`, `DroneShopLight`, `FillLight`) **не менялся**: снимок полей `intensity/range/color/shadows/transform` до и после правок совпадает (13 источников, устойчивый хеш `FE94CEF772BDE2C2`).

| Область | Решение |
|---|---|
| Время в модалках | `BunkerModalStack` разделён на `AnyOpen` (курсор, скрытие прицела/подсказок, блокировка рейкаста) и `FreezesTime` (`pause.IsOpen \|\| settings.IsOpen`). `Apply()` ставит `Time.timeScale = AnyOpen && FreezesTime ? 0 : 1` — в `ComputerOS`, «Миссиях» и магазине часы идут, `DesktopClock` тикает синхронно с `BunkerTimeManager` |
| `Alt+Tab` | `PlayerController.OnApplicationFocus()` начинается с `if (BunkerModalStack.AnyOpen) return;` — возврат фокуса при открытом терминале/магазине не захватывает курсор |
| Пауза и звук | `BunkerPauseController.OpenPause()` → `AudioListener.pause = true`; `Resume()`, `ExitToMainMenu()`, `OnDisable()` и выход в другую сцену → `false`. Клики UI слышны благодаря `ignoreListenerPause = true` в `UISoundService` |
| Пауза во сне | `BunkerPauseController.Update()` игнорирует `Esc`, пока `BunkerBedInteractable.IsSleeping` |
| Субтитры | `BunkerStorySubtitles` переведён на scaled-время (`useUnscaledTime = false`), поэтому пауза синхронно замораживает реплику, фейд и анимацию руки. `ShowLine(line, onFinished, interrupt)` с `interrupt: true` мгновенно снимает старую строку и очередь (рация при взятии, реплика нового дня); `Hide()` завершает callback текущей реплики, чтобы корутины рации не зависали. Тайминги: `firstRunLine 4 с`, `briefingLine 5 с`, «День N.» `2.5 с` |
| Подсказки магазина | `DroneShopController.Open()` вызывает `HideHint()` / `HideSittingHint()`; `CloseShop()` возвращает «Встать [Пробел]», если игрок всё ещё сидит |
| Прицел | `CenterReticleController.HideImmediate()` + подписка на `BunkerModalStack.StateApplied` убирают однокадровый «проблеск» точки при открытии окна или паузы |
| Футер паузы | `PausePanel/Plate/Footer` — `512×28` (было `512×18`), TMP **15 pt** (было 25): предпочтительный размер текста `131.6×16.8` полностью влезает |
| Панель миссий | `MissionSelectPanel` root `Image.color.a` поднят `0.985 → 1.0` — радар рабочего стола не просвечивает |
| Пылинки | Root-объект `BunkerDustParticles`: `ParticleSystem` (Box `5.2×2.2×9.4` вокруг зала, `maxParticles 80`, `rateOverTime 2.2`, `lifetime 22–40 с`, `size 0.006–0.018`, `alpha 0.05–0.16`, `simulationSpace World`, `prewarm`, лёгкий `Velocity`/`Noise`). Материал `Assets/Materials/BunkerDust.mat` (`Sprites/Default` — тот же unlit-шейдер, что у процедурных винтов; текстура `Assets/Textures/UI/DustParticle.png`, мягкий радиальный градиент 64×64). В Play Mode — **70** живых частиц |
| Мерцание ламп | `BunkerLampFlicker` на `Lamps/Light_Lamp_04` (дальняя зона у кровати) и `Lamps/Light_Lamp_02 ` (проход у стола; над экраном `Light_Lamp_03` мерцания нет). Скрипт пишет **только** `light.intensity`: `baseIntensity` в `Awake()`, пауза `8–22 с`, серия `2–4` просадок `35–70 %` по `0.04–0.12 с`, гарантированный возврат ровно к `baseIntensity`, `OnDisable/OnDestroy` восстанавливают яркость. На паузе (`Time.deltaTime = 0`) мерцание замирает |
| Бейдж «непрочитано» | `ComputerOS/Btn_Missions/Badge` — `DesktopIconBadge`: `Outline` 20×20 `(0.05, 0.05, 0.06, α0.92)` + `Dot` 16×16 `#DB143D`, `raycastTarget = false`, спрайт `ReticleCircle`, пульсация масштаба ±4 % на unscaled-времени. Загорается по `OnCommanderBriefingFinished` и `OnDayPassed`, гаснет по `MissionMenuController.Opened` |

**Сборка.** `Tools ▸ DroneSimulator ▸ Bunker ▸ Build Atmosphere and Badge (Bunker)` (`Assets/Scripts/Editor/BunkerPolishBuilder.cs`) — идемпотентно создаёт пылинки, вешает мерцание на две лампы и собирает бейдж; отдельные пункты для пылинок/ламп/бейджа. Правки футера, панели миссий и кадрирования витрины внесены в сцену напрямую и описаны в этой таблице.

**Проверка (Play Mode, 28.11.2026):** `ComputerOS` → `timeScale 1`, время `06:07 → 06:14`, `DesktopClock alpha 1`; `Alt+Tab` при открытом столе — курсор остаётся `None`; пауза → `timeScale 0`, `AudioListener.pause = true`, субтитр заморожен на `alpha 0.044` и время стоит на `06:05`, после `Resume()` — `1 / false`; `Esc` при `bed.IsSleeping = true` не открывает паузу (при `false` — открывает); `interrupt` оставляет на экране только новую реплику; бейдж: `0 → 1` после брифинга, `0` после открытия «Миссий», `1` после `AdvanceDay`; магазин: подсказки `alpha 0`, дрон-разведчик вьюпорт `(0.314, 0.440)`, ширина `0.209`, правый край `0.419` (< `0.615`), `min.y = −0.565` (19.3 см над столом), страйк — `(0.314, 0.436)`, `min.y = −0.650` (10.8 см); после закрытия `DroneShopStage = 0`; мерцание: `baseIntensity = 4`, просадки `0.610 / 0.584`, возврат ровно `4.000`; прицел снова `alpha 1` после закрытия ОС. Консоль — **0 ошибок** после компиляции и после прогона.

---

### 3.10 Сохранения игры и второй звонок командира (09.12.2026)

Сюжет бункера стал персистентным: `ProgressPolicy.PersistProgress = true`, у `BunkerStoryProgress` в сцене `persistProgress: 1`, день/интро/брифинги/бейджи и игровое время пишутся на диск через `GameSave.SaveAll()` (переход между сценами, сон, конец миссии, выход в меню, `OnApplicationQuit`/`OnApplicationPause`, раз в 12 с геймплея).

| Что | Где хранится | Ключи / поля |
|---|---|---|
| Миссии, очки, рекорды, разблокировки | `progress.json` | `ProgressService` (`completedMissionIds`, `unlockedMissionIds`, `totalScore`, `records[]`) |
| Сюжет бункера | PlayerPrefs | `BunkerStory.Day/IntroSeen/BriefingDone/RadioHintSeen`, новые `BunkerStory.CombatBriefingDone/AcknowledgedDay/BriefingAcknowledged/CombatAck` |
| Игровое время | PlayerPrefs | `BunkerTime.AbsoluteMinutes` (`BunkerTimeManager.SaveSession`) |
| Признак «есть сохранение» | PlayerPrefs | `BunkerSave.Exists`, `BunkerSave.Schema` |

**Второй звонок.** `BunkerWalkieTalkieEvent` получил стадию `WalkieCallStage { None, IntroBriefing, CombatBriefing }`. После возврата из «Тренировки» (`ProgressService.IsCompleted("training_mission")`) и пока `CombatBriefingDone == false`, `BunkerWalkieTalkieEvent.Start()` запускает `CombatCallRoutine()`: ждёт завершения `BunkerStateRestorer.IsRestoring`, пауза `combatCallDelay = 1.5` с и обычный звонок рации. По `E` играет `combatBriefingLine`, после чего `BunkerStoryProgress.MarkCombatBriefingDone()` ставит флаг, пишет его на диск и вызывает `ProgressService.UnlockMission("mission_1")`, а `DesktopIconBadge` зажигает бейдж «Миссии».

**Гейт миссии.** У `MissionDefinition` появилось поле `requiresCombatBriefing` (включено у `Resources/Missions/Mission2.asset`): `ProgressService.IsUnlocked()` возвращает `false`, пока `!BunkerStoryProgress.IsCombatBriefingDone`. В `MissionDetailsPanel` для такой миссии выводится «ДОЖДИТЕСЬ ЗВОНКА КОМАНДИРА В БУНКЕРЕ». Проверка — `Tools ▸ DroneSimulator ▸ Missions ▸ 1. Validate Mission Gating` (симулирует три состояния: без тренировки, с тренировкой без звонка, с тренировкой и звонком).

**Сброс.** `Tools ▸ DroneSimulator ▸ Reset Save Progress` и кнопка «НОВАЯ ИГРА» вызывают `GameSave.ResetAllProgress()`: удаляются `progress.json`, все `BunkerStory.*`, `BunkerTime.*` и `BunkerSave.*`. `PlayerPrefs.DeleteAll()` не используется — `settings.json` и настройки игрока остаются нетронутыми.

---

## 4. `PreparingDemo.unity` (~1.78 МБ)

**Назначение:** обучающая миссия из трёх глав (мотор/взлёт/оптика → точность в доме → бронированная техника «мангал»).

**Ключевые объекты:**

| Объект | Компоненты | Роль |
|---|---|---|
| `GameSystems` | `DroneManager`, `TrainingManager` | Пул дронов + «мозг» обучения |
| `MissionManager` | `MissionController` (`autoComplete: 0`), `DebriefController` | Формальное завершение миссии и дебриф |
| `UIManager` | `MissionUIManager` | Пауза (`Esc`), Crash-панель, скрытие HUD |
| `ScreenFader` | `ScreenFader` | Затемнение между главами (титр + 2 с удержания) |
| `InstructionText` | `TMP_Text` | Тексты инструктора из `TrainingManager` |
| `CrashPanel`, `PausePanel`, `DebriefPanel` | UI | Панели состояний |
| `DebriefCamera`, `BackgroundCamera` | `Camera` | Камера дебрифа и фоновая |
| 3 × `TrainingGate` | `TrainingGate` | Кольца полосы препятствий, событие `OnGatePassed` |
| Учебные цели | `TargetObject` + `VehicleHealth` + `VehicleModule` ×N | Дом со складом БК, техника с модулями |
| `Global Volume` | `Volume` (`Scenes/PreparingDemo/Global Volume Profile.asset`) | Постобработка сцены |
| Дроны | `GimbalDrone Variant.prefab`, `StrikeDrone 1.prefab` | Разведчик и ударный FPV |

**«Мозг» сцены:** `TrainingManager` (`Assets/Scripts/Managers/TrainingManager.cs`) — конечный автомат шагов и глав. `MissionController` здесь **не** завершает миссию сам (`autoComplete: 0` в сцене), его вызывает `TrainingManager` в конце.

**Скрипты:** `TrainingManager`, `MissionController`, `DebriefController`, `MissionUIManager`, `ScreenFader`, `DroneManager`, `TrainingGate`, `TargetObject`, `VehicleHealth`, `VehicleModule` + скрипты из префабов дронов (`DroneFlightController`, `DroneCollision`, `DroneMotors`, `DroneCameraModule`, `FPVZoom`, `ReconHUD`, `StrikeHUD`, `TargetDetector`, `TargetLockManager`, `EWReceiver`, `NightVisionController`, `FPVCameraShake`).

**Ассеты:** `House.prefab`, `gateway_arch.glb`, `t-72b3_main_battle_tank.glb`, `generator.glb`, `Warehouse.fbx`, `potujnojet.fbx`, `WildFire.prefab`, `VFX_Fire_01_Medium_Smoke.prefab`, `Sky_Forest.mat`, `DroneConfigs/MavicReconConfig.asset`, `DroneConfigs/SmallFpvHeatConfig.asset`.

**Вход:** `Mission1.asset` (`id: training_mission`, `sceneName: PreparingDemo`).
**Выход:** `Debrief` → «Вернуться на базу» → `Bunker(main)`; либо пауза → «В главное меню».

**Заметки:**

* Главы переключаются вручную: `envChapter1/2/3` — корневые объекты окружения, `spawnPosChapter2/3` — точки респавна ударного дрона (`DroneManager.RespawnStrikeDroneAt`).
* При переходе между главами `TrainingManager` **удаляет все `ParticleSystem` вне Canvas** и останавливает незацикленные `AudioSource` (`TrainingManager.cs:185-195`) — грубая очистка VFX.
* Завершение обучения: `totalModulesToDestroy = 3`, затем `MissionController.CompleteMission(Success, 3)`.
* Модули техники (`VehicleModule`) и расчёт пробития брони — механика третьей главы.

---

## 5. `FirstMission(Forest).unity` (~1.5 МБ)

**Назначение:** боевая миссия-засада в лесу: сперва титры-наблюдение, затем бой. Уничтожить БТР прикрытия → не дать РСЗО («Himers») уйти из района.

Сцена содержит 6 тайлов террейна, запечённое освещение и стороннюю систему `Polyzero/ElectricCables` (много объектов `AutoCable_*`, `ElectricPoleChainCableGenerator`) — она не связана с геймплеем, только визуал.

**Ключевые объекты:**

| Объект | Компоненты | Роль |
|---|---|---|
| `DroneManager` | `DroneManager` | Пул дронов (MavicRecon + SmallFpvHeat) |
| `MissionManager` | `MissionController` (`autoComplete: 0`), `DebriefController` | Завершение миссии + дебриф |
| `AmbushMissionDirector` | `AmbushMissionDirector`, `TargetPingSystem` | **«Мозг» сценария** (титры, фазы, победа/поражение) |
| `UIManager` | `MissionUIManager` | Пауза, crash-панель, HUD |
| `Himers` (объект РСЗО) | `VehicleHealth`, `VehiclePatrol`, `HimarsStrike`, `EWEmitter` (`EWEmiter.cs`), `TargetObject`, `VehicleDust`, `WheelRotator`, `VehicleModule` ×4 | Цель №2 + источник РЭБ-помех |
| БТР (`VehiclePatrol` + `VehicleSmartAI`) | `VehicleHealth`, `VehiclePatrol`, `VehicleSmartAI`, `VehicleDust`, `WheelRotator`, `TargetObject`, `VehicleModule` ×N | Цель №1: стреляет по дронам, ставит дымовую завесу |
| `DroneFlightController` (в сцене) | `DroneFlightController` | Разведывательный дрон, с которого игрок начинает |
| `Terrain` ×6 | `Terrain`, `TerrainDistanceBoost` | Ландшафт (detail distance = 800) |
| `Global_Volume` | `Volume` (`Scenes/FirstMission(Forest)/Global_Volume Profile.asset`) | Постобработка |
| `Canvas` / `DebriefPanel` / `PausePanel` | UI | Интерфейс |

**«Мозг» сцены:** `AmbushMissionDirector` (`Assets/Scripts/Managers/AmbushMissionDirector.cs`).
В `Start()` он **отключает автозавершение** у `MissionController` (`autoComplete = false`) и ведёт миссию сам, а в конце передаёт результат через `MissionController.CompleteMission(...)`.

**Скрипты:** `AmbushMissionDirector`, `MissionController`, `DebriefController`, `MissionUIManager`, `DroneManager`, `VehicleHealth`, `VehicleModule`, `VehiclePatrol`, `VehicleSmartAI`, `VehicleDust`, `WheelRotator`, `HimarsStrike`, `TargetPingSystem`, `TargetObject`, `EWEmitter`, `TerrainDistanceBoost`, `DroneFlightController` + скрипты из префабов дронов и техники.

**Ассеты:** `Scenes/FirstMission(Forest)/Global_Volume Profile.asset`, `New Terrain*.asset` ×6, `CloudySky.mat`, `asphalt_mat.mat`, `btrWithCopeCage.prefab`, `HIMRAS.FBX`, `Eletric_pole.prefab`, `BigExplosion.prefab`, `WildFire.prefab`, `SmokeEffect.prefab`, `DroneConfigs/MavicReconConfig.asset`, `SmallFpvHeatConfig.asset`, `NewLightningSettingsAsset.lighting`.

**Вход:** `Mission2.asset` (`id: mission_1`, `sceneName: FirstMission(Forest)`).
**Выход:** `Debrief` → `Bunker(main)`; либо пауза → «В главное меню».

**Сценарий `AmbushMissionDirector` (по коду, после правок 09.12.2026):**

1. `reconDrone.isInputLocked = true`, включаются патрули (`VehiclePatrol.enabled = true`), `VehicleSmartAI` и `HimarsStrike` выключаются.
2. Два титра по 4 с («Обнаружена техника…», «РСЗО готовится к залпу…»).
3. Ввод разблокируется, включаются `HimarsStrike` и `btrAI`, титр-задача на 5 с; параллельно `WatchHimarsFiringPosition()` ждёт остановки РСЗО на огневой позиции.
4. **Фаза 1 (БТР):** ожидание `btrHealth.currentHealth <= 0`. Пока БТР жив, РСЗО **стоит** на огневой позиции и не отступает: залп `HimarsStrike` — только VFX/звук, `StartRetreat` из него больше не вызывается.
5. **Фаза 2 (погоня):** сразу после гибели БТР — титр «БТР УНИЧТОЖЕН! …РСЗО начинает отступление!» и `himarsPatrol.StartRetreat(12)`; HUD переключается на «ПОГОНЯ: РСЗО» (по `BtrDestroyed`).
6. Успех — `himarsHealth.currentHealth <= 0` (свободный осмотр, дебриф по Esc/Enter, `targetsDestroyed = 2`); провал — РСЗО подошла к `himarsEscapePoint` ближе 15 м.
7. Провал: титр с причиной, через 5 с — `ShowDebrief()` → `MissionController.CompleteMission(..., 1)`; та же причина дублируется строкой `Причина: …` в дебрифе (`MissionContext.LastFailureReason`).

**Заметки:**

* `VehiclePatrol.StartRetreat` работает **и с середины маршрута** (БТР могут уничтожить, пока РСЗО ещё едет к огневой позиции), идемпотентен (`IsRetreating` — повторный вызов только меняет скорость) и заканчивается на точке выхода (`stopAtLastWaypoint = true`), а не кружит по маршруту бесконечно.
* `MissionController.LateUpdate()` в этой сцене может завершить миссию провалом, если не осталось живых **ударных** бортов (`failWhenNoStrikeDrones = 1`, задержка 2 с). Причину в этом случае пишет директор — но только после истечения той же задержки и только если РСЗО цела (последний борт мог успеть её уничтожить → миссия закончится победой).
* В сцене стоит `autoComplete: 0`, директор дополнительно гасит его в `Start()` (страховка).
* Объект РСЗО в сцене называется `Himers` (опечатка в имени, влияет только на читаемость иерархии).

### 5.1 Баланс и математика проходимости (09.12.2026)

Миссия переведена из состояния «непроходима при атаке сверху» в «2–4 борта из 4-х». Ключевые числа (проверены в сцене).

| Величина | Значение | Где |
|---|---|---|
| Ударные борта в миссии | **4** (`SmallFpvHeatConfig`) + 1 разведчик (`MavicReconConfig`) | `Mission2.availableDrones`, `DroneManager.allDronesInScene` |
| Урон 1 борта | прямой **250**, сплеш **230** (радиус 3.5 м, lethal 1.5 м), БЧ HEAT | `SmallFpvHeatConfig.asset` |
| БТР `totalHealth` | **120** (было 250); 13 модулей: MainHull 300/броня 100, Turret 150/30, Engine 200/40, Armor 100/30 и 200/60, Tracks 100/10 | override в сцене |
| РСЗО `totalHealth` | **200**, модулей нет → весь урон идёт в корпус (250 ≥ 200 с одного удара) | сцена, объект `Himers` |
| Бортов на БТР | 1 (корпус/башня) … 3 (атака в мангал, ~35–60 урона корпусу за заход) | см. `05` §27 |
| Бортов на РСЗО | **1** | — |
| Маршрут РСЗО | 72 waypoint, ~1.15 км; патруль 20 м/с → ~60 с до огневой позиции | `VehiclePatrol` на `Himers` |
| Отход | 12 м/с по тому же маршруту назад → **~96 с** до точки выхода, затем провал (радиус 15 м от `himarsEscapePoint`) | `AmbushMissionDirector`, точка `(738, 14.47, 1608)` |
| Залп | `waitBeforeFiring 3 с` + 4 ракеты × `1.5 с` ≈ 9 с (было 10 + 4×10 = 50 с) | `HimarsStrike` |

Проверки Play Mode 09.12.2026 — см. `05` §27.4.

---

## 6. Сводка: кто чем владеет

| Сцена | «Мозг» | Завершение миссии | Пауза | Дебриф |
|---|---|---|---|---|
| `Boot` | `Bootstrapper` | — | — | — |
| `MainMenu` | `MainMenuController` | — | — | — |
| `Bunker(main)` | связка `BunkerPauseController` / `MissionMenuController` / `ComputerUIController` | — | `BunkerPauseController` | — |
| `PreparingDemo` | `TrainingManager` | `TrainingManager → MissionController.CompleteMission` | `MissionUIManager` | `DebriefController` |
| `FirstMission(Forest)` | `AmbushMissionDirector` | `AmbushMissionDirector → MissionController.CompleteMission` | `MissionUIManager` | `DebriefController` |

---

## 7. `PreparingDemo` после Fix-QA тренировки (22.11.2026)

Сцена изменена в рамках исправления блокеров `C1–C4` / `M1–M16` / мелких пунктов (см. `05` §11). Новые и изменённые объекты:

| Объект | Что это | Зачем |
|---|---|---|
| `MapCenter` (root) | `(-75, 0, -260)` | центр полигона для `DroneManager.mapCenter`; `safeRadius = 220`, `maxRadius = 300`, `outOfBoundsGrace = 5 с` |
| `Chapter3_spawn` (root) | `(-84.0, 10.7, -150.8)`, смотрит на танк | отдельная точка спавна главы 3: **45 м** до танка вместо 315 м (`Chapter2_spawn`) |
| `SubtitleText` (Canvas) | TMP 24, Center, низ экрана `1200×110` | канал субтитров инструктора («БОРТ ПОТЕРЯН · ЗАМЕНА», «СИГНАЛ ТЕРЯЕТСЯ»); уважает `gameplay.subtitlesEnabled` и `subtitleFontSize` |
| `SettingsPanel` (Canvas) | инстанс `Prefabs/UI/SettingsPanel.prefab` | настройки из паузы миссии |
| `InstructionText` (Canvas) | корень с `Image`-плашкой + дочерний `Label` (TMP) | плашка Tactical Metal; `TrainingManager.instructionText` → `Label`, `MissionUIManager.instructionText` → корень (скрывается паузой) |
| `BackgroundCamera` | **без** `AudioListener` | второй слушатель давал предупреждения Unity и «плавающее» 3D-аудио |
| `PausePanel` / `CrashPanel` / `DebriefPanel` | пересобраны редакторским билдером | см. `04` §10 |

Прочее по сцене:

* **Кольца**: `BoxCollider` всех трёх арок приведён к мировому AABB рендерера (учтён поворот 270° по X — раньше Y и Z были перепутаны).
* **VFX целей** (актуально на 22.11.2026): `VehicleHealth.explosionVFX` = `BigExplosion` — у танка, у `generator` и у макета 1-й главы `potujnojet` (у макета заменён с `WildFire`); `VehicleModule.destroyedVFX` = `VFX_Fire_01_Medium_Smoke`, `VehicleModule.smokeVFX` = `None` (дубль убран); `DestructibleWallZone` (`FrontWall`): `dustFx` = `SmallExplosion` (одноразовый), `debrisPrefab` = `Prefabs/Buildings/dust`.
* **`DebriefCamera`**: `(-49.0, 57.7, -40.8)` — обзорный ракурс на танк вместо мирового нуля.
* **Панель краха в обучении не открывается**: потерю борта обрабатывает `TrainingManager` (замена через 1.5 с unscaled). `CrashPanel` остался как страховка для миссий без `TrainingManager`.
* **`Mission1.asset`**: `targetCount = 3` — дебриф показывает «Целей уничтожено: 3 / 3» и 175 очков.

### 7.1 Летающий огонь в главе 3 (исправлено 22.11.2026)

**Симптом:** при прогрессе `1 / 3` справа от танка в воздухе висела горизонтальная полоса огня.

**Причина:** макет 1-й главы `Env_Chapter1/potujnojet` имел `VehicleHealth.explosionVFX = WildFire` (3 системы, `loop = true`, `StopAction = None`). При уничтожении макета `VehicleHealth.DestroyVehicle()` делает `Instantiate(explosionVFX, hitPoint, ...)` без родителя и без `Destroy`, а `TrainingManager.CleanupChapter()` чистит только `ParticleSystem` внутри `envChapter1/2/3`. Клон в корне сцены переживал переход глав и в главе 3 оказывался в **35 м справа от танка** на высоте ≈ 5.5 м (точка попадания по макету, висящему на `y = 5`).

**Исправление:**
* `potujnojet.explosionVFX` → `BigExplosion` (8 систем, `loop = false`, `StopAction = Destroy` — самоудаляется за ~2 с);
* `VehicleModule.smokeVFX` очищен у всех трёх модулей (раньше `destroyedVFX` и `smokeVFX` указывали на один префаб → два клона по 11 систем на модуль);
* `DestructibleWallZone.dustFx` → `SmallExplosion` (`DustExplosion` не подходит: 5/5 систем `loop = true`);
* `VehicleModule`: поле `destroyedVfxLifetime` + пропуск дубля `smokeVFX == destroyedVFX`, фолбэк позиции — `Collider/Renderer.bounds.center` вместо `transform.position`;
* `VehicleHealth`: поле `explosionVfxLifetime` + авто-время жизни для префабов с циклическими `ParticleSystem`;
* `TrainingManager.DestroyOrphanRootVfx()` в `TransitionToChapter` удаляет корневые объекты `*(Clone)` с `ParticleSystem` (дочерние эффекты дронов и `Canvas` не затрагиваются).

**Проверка (Play Mode):** `WildFire` не создаётся; `BigExplosion(Clone)` самоудаляется; после уничтожения 1 модуля — ровно **один** клон `VFX_Fire_01_Medium_Smoke` (11 систем, 129 частиц) на танке; после перехода главы корневых VFX-клонов **0**; огня у стены нет.

---

## 8. Этап 2 QA: Mission HUD, часы бункера, огонь и стиль (03.12.2026)

| Область | Изменение |
|---|---|
| `PreparingDemo`, `FirstMission(Forest)` | новый тактический `MissionHUD` (`Assets/Scripts/UI/MissionHud.cs`) — нижняя панель 16…62 px, канвас собирается в рантайме (`ScaleWithScreenSize 1920×1080, match 0.5`); дроны / задача / таймер; скрывается на паузе, дебрифе, переходах и затемнениях |
| `PreparingDemo` | титр главы: `FadeText` 56 pt + линия `#DB143D`; субтитры в обёртке `SubtitlePanel` (плашка + подпись `РАДИОСВЯЗЬ`); у целей `generator` / `potujnojet` / танк появился `wreckFireVFX` (горящие обломки) |
| `FirstMission(Forest)` | субтитры в `SubtitlePanel`; у `Himers`/`btrWithCopeCage` исправлены `WheelRotator` (явный `hull`, чужое колесо убрано); поражение при потере всех ударных бортов (см. `05` §25.1) |
| `Boot` | экран загрузки в стиле бункера: плашка 520×220, `ЗАГРУЗКА`, подпись, полоса прогресса `Image.filled` |
| Сквозное | часы бункера идут в миссиях (`BunkerTimeTicker`), день/время корректно возвращаются в `Bunker(main)`; плашка победы переведена на Canvas+TMP |

---

## 9. Этап 3 QA: субтитры, отклик по попаданиям и шторка загрузки (04.12.2026)

| Сцена / система | Что исправлено |
|---|---|
| `PreparingDemo`, `FirstMission(Forest)` | `SubtitlePanel/SubtitleText` был **выключен в сцене** (`m_IsActive: 0`): скрипты включали только контейнер, а `SetActive(true)` на родителе не включает детей — поэтому плашка «РАДИОСВЯЗЬ» висела пустой. Теперь `SubtitleText` активен в сцене, а `TrainingManager.SetSubtitlePanelActive` и `AmbushMissionDirector.ShowSubtitle` явно включают и текст (и очищают его при скрытии) |
| `PreparingDemo`, `FirstMission(Forest)` | `SubtitlePanel` поднят по иерархии, чтобы плашка не рисовалась поверх модалок: `PreparingDemo` — сиблинг **1** (`InstructionText → SubtitlePanel → ScreenFader → DebriefPanel → PausePanel → CrashPanel → SettingsPanel`), `FirstMission` — сиблинг **0** (`SubtitlePanel → PausePanel → DebriefPanel → SettingsPanel`) |
| `PreparingDemo`, `FirstMission(Forest)` | Контейнер субтитров **выключен на старте сцены** (`m_IsActive: 0`) — пустой чёрный прямоугольник не появляется до первого реального сообщения |
| `FirstMission(Forest)` | `AmbushMissionDirector` даёт отклик на попадание: `ПОПАДАНИЕ · БТР · прочность 60 %` (и то же для РСЗО); процент зажат в `1…99`, кулдаун 2.5 с, сценарные реплики не перебиваются |
| `FirstMission(Forest)` | `btrWithCopeCage` и `Himers` получили `wreckFireVFX = VFX_Fire_01_Medium_Smoke` (`wreckBurnScale 1.10`, `wreckBurnOffset (0, 0.9, 0)`, `wreckBurnLifetime 14`) — подбитая техника горит так же, как цели в `PreparingDemo` |
| `Boot` / переходы | Экран загрузки (`SceneLoader`; сама сцена `Boot.unity` **не менялась**): мгновенная непрозрачная шторка до `LoadSceneAsync`, непрозрачность на всю загрузку и кадр активации, выдержка 0.9 с после активации, затем fade-out 0.2 с; приоритет `sortingOrder = 30000` |




