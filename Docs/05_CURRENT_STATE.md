# 05 — Текущее состояние проекта

Дата аудита: **21.11.2026**. Обновлено: **22.11.2026** (унификация UI и вёрстка `MainMenu` / `Bunker(main)`); **25.11.2026** — ветка `bunker/story`: новый реквизит `BunkerStoryProps` в `Bunker(main)` (кровать, рация, радио), исправление субтитров и viewmodel-рука, а затем **замена примитивной руки на Mixamo-модель** с обрезанными клипами `WalkieReach` / `WalkieHold` (§17); **26.11.2026** — магазин-витрина дронов на рабочем столе `ComputerOS` (3D-сцена над деревянным столом, см. §3.7 в `02_SCENES_OVERVIEW.md`); **27.11.2026** — точка-прицел и часы рабочего стола (§20), затем часы встроены в правый край `TerminalFooter`, подсказка `Esc / E — выйти` перенесена в центр, прицел увеличен до 7 px (§21). **28.11.2026** — пакет исправлений бункера: время идёт в `ComputerOS`/«Миссиях»/магазине (`FreezesTime`), звук на паузе (`AudioListener.pause`), scaled-субтитры с `interrupt`, пауза запрещена во сне, свободные 360° и новое кадрирование витрины, бейдж «непрочитано» на `Btn_Missions`, пылинки и редкое мерцание двух ламп (§22); тогда же введён тестовый режим без сохранения прогресса (§23). Оценка сделана по коду и ассетам (комментариев-маркеров `TODO/FIXME` в проекте **нет** — их искали по всем `.cs`).

---

## 1. Что реализовано и работает (по сценам)

### `Boot`
* ✅ Подъём `SceneLoader` + `SettingsService`, переход в `MainMenu`.
* ✅ Экран загрузки с `CanvasGroup`.

### `MainMenu`
* ✅ Видео-фон (VideoPlayer → RenderTexture).
* ✅ Кнопки Play / Settings / Exit.
* ✅ Полноценная панель настроек (4 вкладки, 43 параметра: 13/10/8/12), сброс и сохранение. Проверено в Play Mode 22.11.2026 (см. §7): все 19 параметров «Группы A» применяются, сохраняются и сбрасываются.
* ✅ Кнопка «Сброс» в настройках (22.11.2026): возвращает дефолты `SettingsData` и оставляет панель открытой. Раньше на кнопке висел persistent `OnClick → MainMenuController.OnBackFromSettings` (работала как крестик), а поле `resetButton` в префабе отсутствовало — код на кнопку не подписывался. С 22.11.2026 `ResetButton` перенесён в `SettingsPanel.prefab`, сценовые дубликаты удалены.
* ✅ Единый тактический стиль UI (22.11.2026): `SettingsPanel` — модальное окно 1400×920 (затемнение + металлическая плашка + рамка с красными угловыми скобками), TMP `LiberationSans SDF` во всех строках, HUF-слайдеры/тумблеры/дропдауны, красный `#DB143D` для сброса/закрытия, активная вкладка белая с красной полосой. Исправлены наложение списка на вкладки (16 px), невидимая активная вкладка, огромная пустая колонка между подписью и контролом, синие/зелёные контролы, «толстый» текст 30 px на кнопке «Сброс».
* ✅ (22.11.2026) Панель выбора миссий **удалена из сцены** как мёртвый UI: инстанс `MissionSelectPanel` не открывался ниоткуда, поле `missionSelect` убрано из `MainMenuController`. Панель миссий осталась только в `Bunker(main)`.

### `Bunker(main)`
* ✅ FPS-перемещение и обзор, анимации сидения/печати.
* ✅ Взаимодействие `E` (raycast + подсказки), посадка/вставание (`ChairInteractable`).
* ✅ Радиус подсказки стула ограничен (21.11.2026): `ChairInteractable.maxInteractDistance = 0.8 м` — горизонтальное расстояние от игрока до ближайшей точки `BoxCollider` объекта `Chair_Blocker`. Глобальный рейкаст `PlayerInteractionDetector.interactionRange = 3 м` не менялся, взаимодействие с терминалом не затронуто.
* ✅ Исправлены баги взаимодействия со стулом (21.11.2026):
  * **Переход `SitDown` больше не проигрывается.** `ChairInteractable.SitDown()` телепортирует игрока на `sitPosition` и сразу вызывает `PlayerController.ForceSitIdle()` (`IsSitting = true`, `IsTyping = false`, `animator.Play("SitIdle", 0, 0f)` + `animator.Update(0f)`). Проверено: `GetCurrentAnimatorStateInfo(0)` в том же кадре после `Interact()` уже `SitIdle`, состояние `SitDown` не запускается. Переход `Idle → SitDown` в `PlayerAnimator.controller` остаётся как есть, но кодом не используется.
  * **Высота посадки** — `Chair_Blocker/SitPoint.localPosition` = `(0, **−0.385**, 0)` (было `−0.44`; промежуточный вариант `−0.5` отменён), мир `−1.526`. Замер `SkinnedMeshRenderer.BakeMesh` по всей длине клипа `SitIdle` (7 с, 11 сэмплов): самая низкая точка меша `Soldier_body` держится в диапазоне **+0.002 … +0.010 м** над полом (`−1.573`) — подошвы стоят на полу и не проваливаются ни в одном кадре (вариант `−0.5` давал до `−1.6822`, т.е. 11 см под полом). Таз при этом на ~0.22 м выше плоскости сиденья (`−1.083`): клип mixamo «Sitting» рассчитан на более высокое кресло; приоритет отдан ступням — чтобы опустить таз, нужен foot IK или другой клип.
  * **`Space` (встать)** — `ChairInteractable.StandUp()` телепортирует на `standPosition` и вызывает `PlayerController.ForceIdle()` (`IsSitting`/`IsTyping` = false, `animator.Play("Idle", 0, 0f)` + `Update(0f)`) — мгновенный `Idle`, без остаточной анимации сидения.
  * **Точка вставания** — `Blockers_Furniture/StandPoint` = `(1.425, −1.6, 1.893)` — **справа** от стула (позиция стула + `right · 0.85 м` при повороте 109°, `right = (−0.326, 0, −0.946)`). Слева и спереди вставать нельзя: мешают `Safe1_Blocker` и `ComputerNCamGEo_Blocker`.
  * **Принудительная посадка (`BunkerStateRestorer`)** — проверено: сразу после загрузки `Bunker(main)` с `MissionContext.ReturnedFromMission = true` игрок уже в `SitIdle` на `SitPoint` (подошвы на полу), рабочий стол открывается, флаг сбрасывается. Проверка «не сажать уже вставшего» перенесена из `ForceSitIdle()` в `ComputerUIController.CloseDesktop()` (`if (playerController != null && playerController.isSitting)`), чтобы закрытие рабочего стола не возвращало позу сидения.
  * **Вставание заблокировано, пока открыт рабочий стол (22.11.2026).** Пока `ComputerUIController.IsOpen == true`, `ChairInteractable` игнорирует `Пробел` — ранний выход в `Update()` и защита в самом `StandUp()` (включая путь через `Interact()`), публичный признак — `ChairInteractable.IsStandUpBlocked`. Причина бага: `MonoBehaviour.Update()` не зависит от `Time.timeScale`, поэтому при открытом ОС (`timeScale = 0`) стул поднимал игрока, а окно «рабочего стола» оставалось открытым. Ссылка на `ComputerUIController` резолвится в `Awake()` через `FindAnyObjectByType<ComputerUIController>(FindObjectsInactive.Include)` (объект `ComputerOS` в сцене выключен, `m_IsActive: 0`), правок сцены не потребовалось. `Esc`/`E` закрывают ОС, игрок остаётся сидеть (`CloseDesktop()` → `ForceSitIdle()`), вставание доступно сразу после закрытия. Принудительная посадка `BunkerStateRestorer` не затронута: он вызывает `Interact(go, force: true)` → `SitDown()`, а guard стоит только в `StandUp()`.
* ✅ «Рабочий стол» ОС с анимацией открытия, иконка «Миссии». С 22.11.2026 фон рабочего стола анимированный — статичная пластина + вращаемый лепесток радара, вращение идёт и при `Time.timeScale = 0` (см. §9.7).
* ✅ Меню миссий с карточками, деталями, статусами, наградой, статистикой и блокировкой по пререквизитам.
* ✅ Единый тактический стиль UI бункера (22.11.2026): `MissionSelectPanel` — непрозрачный терминал с рамкой, **вертикальным списком карточек 840×150** (было горизонтальная лента 400×400), детали 860×814, красный `#DB143D` у «Назад»/«Запустить»; `PausePanel` — модалка 560×620 с металлическими кнопками 460×60, красным выходом и футером-подсказкой; подсказки взаимодействия — компактные белые надписи 20/18 px с обводкой `Outline`, без плашек (`InteractionHint` на 75 % высоты, `SittingHint` у нижнего края — см. §9.5); `ComputerOS` — металлическая иконка «МИССИИ» 160×160 + декоративные шапка/футер терминала (логика ввода и `Time.timeScale` не менялись). Удалены просвечивание рабочего стола сквозь меню миссий, тёмный заголовок на светлом фоне, «вымытая» полупрозрачная плашка списка и внутренние линии спрайтов-плашек поверх текста. Невидимость карточек списка исправлена отдельно — см. §9.6.
* ✅ Пауза (`Esc`), настройки, выход в главное меню.
* ✅ (22.11.2026) Единый координатор модальных окон `BunkerModalStack`: `Time.timeScale` и курсор больше не правятся каждым окном по отдельности; закрытие панели миссий без открытого ОС возвращает управление, прямой старт `Bunker(main)` доводит FSM до `Gameplay` (пауза работает).
* ✅ (25.11.2026) Игровое время и сон: `BunkerTimeManager` на объекте `BunkerStory` (старт `06:00`, `1 реальная секунда = 1 игровая минута`, смена суток при переходе через `06:00`), HUD `ДЕНЬ N  |  HH:mm` на `InteractionCanvas/StoryClockHUD`, ускоренная перемотка часов на чёрном экране при сне на кровати ровно до `06:00` следующего дня (см. §15).
* ✅ Кнопка «Сброс» в настройках паузы (22.11.2026): работает и мгновенно обновляет строки. Раньше persistent `OnClick` имел `m_Target: {fileID: 0}` (вызов не выполнялся), а `resetButton` не был назначен — теперь кнопка ищется по имени и подписывается кодом. Сама кнопка живёт в `SettingsPanel.prefab`, сценовый дубликат удалён.
* ✅ Возврат из миссии с восстановлением позы за компьютером (`BunkerStateRestorer`).
* ✅ (26.11.2026) **Магазин-витрина дронов.** Иконка «МАГАЗИН» (`ComputerOS/Btn_Shop`) открывает не плоское окно, а 3D-сцену над деревянным столом: включается `DroneShopCamera` (без `AudioListener`) и мягкая подсветка, рабочий стол временно скрывается, над столешницей парит витринная копия дрона (без физики, камер и скриптов полёта) с вращающимися винтами. Работают вращение 360° мышью (`R` — сброс ракурса), листание `A`/`D`/`←`/`→` между «Дрон-разведчик» и «Страйк-дрон», панель ТТХ и блок «Теория и практика применения». На выходе (`Esc` / «НАЗАД») копия удаляется со стола (0 объектов `DroneShopStage`), камера компьютера и рабочий стол восстанавливаются. Подробности и координаты — §3.7 в `02_SCENES_OVERVIEW.md`.
* ✅ (27.11.2026) **Точка-прицел и часы рабочего стола.** `InteractionCanvas/CenterReticle` — круглая точка **7 px** в центре (`alpha 0.55`, тёмная подложка **11.5 px**): при наведении на доступный объект плавно растёт до ≈11.6 px и `alpha 0.95`, полностью исчезает при любом модальном окне (`BunkerModalStack.AnyOpen`) и разблокированном курсоре. `ComputerOS/TerminalFooter/DesktopClock` — часы рабочего стола одной строкой `ДЕНЬ N  |  ЧЧ:ММ` в правом краю нижней панели терминала (без плашки и красных полос, в стиле `TerminalHeader/Right`): те же `BunkerTimeManager`/`BunkerStoryProgress`, что у HUD, видны только на рабочем столе (скрываются в «Миссиях», «Магазине» и при закрытии ОС). Подробности — §3.8 в `02_SCENES_OVERVIEW.md`, §4.5 в `03_CORE_SCRIPTS.md`, Play-проверки — §20 и §21.
* ⚠️ Окна «Магазин» и «Карта миссий» в `InteractionUIController` (`ShopWindow` в `InteractionCanvas`) остаются пустыми контейнерами без контента: магазин бункера реализован отдельным 3D-режимом и их не использует.
* ⚠️ Покупки за кредиты и выдачи бортов пока нет — витрина информационная, выбор дрона по-прежнему происходит в миссиях.

### `PreparingDemo`
* ✅ 3 главы обучения с текстами инструктора, переключением окружения и респавном дрона.
* ✅ Полоса препятствий из 3 колец (`TrainingGate`).
* ✅ Оптика: зум, гимбал, ПНВ, автозахват цели.
* ✅ Уничтожение наземной цели тараном, «снимок» обломков (пробел).
* ✅ Цель в помещении (залететь в дом, уничтожить склад).
* ✅ Броня/модули: пробитие с учётом угла, детонация БК, потеря хода, отрыв деталей.
* ✅ Бесконечные попытки: после потери ударного дрона — респавн через 1.5 с.
* ✅ Дебриф + возврат в бункер.

### `FirstMission(Forest)`
* ✅ Сценарий с титрами: наблюдение → задача → уничтожение БТР → отступление РСЗО → погоня.
* ✅ БТР-ИИ: приоритизация самой опасной цели, наведение башни с упреждением, стрельба частицами, дымовая завеса.
* ✅ РСЗО: патруль → залп 4 ракет → **отступление строго после уничтожения БТР** (с 09.12.2026); условие провала — уход из района.
* ✅ РЭБ: передатчик на технике, помехи по расстоянию, визуальные искажения и звук.
* ✅ Смена дронов `1..9`, recon-дрон после подрыва ударного.
* ✅ Маркер последней позиции цели при переключении на ударный дрон (`TargetPingSystem`).
* ✅ 6 тайлов террейна + `TerrainDistanceBoost`, запечённое освещение, постобработка.
* ✅ (09.12.2026) Сценарий больше не дублируется: отступление РСЗО запускает только `AmbushMissionDirector`, `HimarsStrike` отвечает лишь за залп. `MissionController` по-прежнему завершает миссию только при потере всех ударных бортов (`autoComplete = 0`).

### Сквозные системы
* ✅ FSM + шина `GameEvents` + единый контракт урона `IDamageable`.
* ✅ Прогресс: `progress.json`, очки, лучшие времена, повторные прохождения, разблокировки. **С 28.11.2026** сохранения прогресса временно отключены единым флагом `ProgressPolicy.PersistProgress = false`: каждый запуск начинается «как в первый раз», внутри сессии прогресс живёт в памяти (см. §23).
* ✅ Настройки: `settings.json` с версионированием и атомарной записью; применение на каждой сцене. Сброс возвращает дефолты `SettingsData` (включая `fpsMouseSensitivity` = 1.0 — было 1.67) и сразу проставляет `version = SchemaVersion` (**4**).
* ✅ Аудит настроек (22.11.2026): `SchemaVersion 4` + `SettingsData.version = 4` (свежий объект не проходит миграцию); разрешение хранится в пикселях (`resolutionWidth/Height`, легаси `resolutionIndex` только для миграции); `windowMode` — единственный источник истины, `fullscreen` — производное зеркало; лимит FPS принудительно отключает VSync; Motion Blur исправлен (была инверсия + нулевая интенсивность) и ограничен бункером (`!SettingsScope.IsMission`); добавлен `Resources/Audio/MainMixer.mixer` (7 шин + Exposed Parameters), `AudioListener` в `MainMenu`, звук видео-фона выведен в шину `Music`, `duckOnMenus` реализован; `showInteractionHints` скрывает и нижнюю подсказку; счётчик FPS работает в `MainMenu`; кнопки меню/паузы/настроек и посадка на стул озвучены процедурными клипами.
* ✅ Удалены 5 неиспользуемых настроек (22.11.2026): «Туман у дрона», «Дисторсия объектива», «Искажения РЭБ», «Усиление ПНВ» (вкладка «Графика», 17 → 13) и «Уменьшить опасные эффекты» (вкладка «Геймплей», 13 → 12). Из `SettingsData` убраны `graphics.droneFog`, `graphics.droneFogDensity`, `graphics.droneLensDistortion`, `graphics.ewVisualDistortion`, `graphics.nightVisionGain` и `gameplay.reduceDangerousEffects`; `EWReceiver.VisualScale` фиксирован в 1, шум РЭБ рисуется всегда. Старый `settings.json` читается без ошибок (ключи, которых нет в классе, игнорируются `JsonUtility`). Проверено в Play Mode: `MainMenu` и `Bunker(main)` — «Графика» 13 пунктов, «Геймплей» 12, переключение вкладок, изменение настроек и «Сброс» работают без ошибок. (Позже, в аудите настроек 22.11.2026, `SchemaVersion` поднят до 4 — см. §7.)
* ✅ URP-настройки в рантайме (render scale, тени, MSAA), runtime-Volumes для РЭБ/ПНВ/Motion Blur.
* ✅ Процедурные звуки (моторы, РЭБ) — без внешних аудио-ассетов.
* ✅ Счётчик FPS (опционально).

---

## 2. Что находится «в разработке» / недоделано

| Область | Состояние | Признаки в коде/ассетах |
|---|---|---|
| ~~Магазин/ангар в бункере~~ | ✅ **закрыто 03.12.2026** | Legacy-окна `ShopWindow` в `InteractionCanvas`, методы `OpenShop/CloseShop/OpenMissionBoard/CloseMissionBoard` и скрипты `HangarInteractable` / `MissionBoardInteractable` / `CloseMissionBoardButton` удалены как мёртвый код; магазин бункера — 3D-витрина `DroneShopController` |
| Выбор дрона в бункере | 🟡 каркас | мёртвый сервис `GameSession` удалён 03.12.2026; выбор дрона по-прежнему происходит только в миссиях |
| Третья миссия | 🟡 пустой ассет | `Missions/Mission3.asset`: `sceneName` пуст, `defaultDrone: {fileID: 0}`, не в реестре |
| Тип цели `ReachPoint` | 🟡 код есть, данных нет | `MissionController` умеет, но `reachPointTarget` = `null` во всех сценах |
| Рестарт миссии | 🔴 неверно | `MissionUIManager.RestartMission()` всегда грузит `PreparingDemo` |
| Перехватчик (Interceptor) | ⛔ вне области | `IntersectorHUD`, `IntersectorCollision`, `IntersectorConfig.asset`; сцены `player`/`FunctionalUI-Demo` **удалены 03.12.2026** |
| Бомбы/сброс | ⛔ вне области | `DropDroneMechanism`, `DroppedBomb`, `DropHUD`, поля `bombPrefab/maxAmmo/dropCooldown` в `DroneConfig` не используются в 5 сценах; скрипты **сохранены** как задел на будущее (03.12.2026) |
| Вражеские «Шахеды» | ⛔ вне области | `EnemyDroneHealth`, `ShahedFlight`, `BulletParticleCollision` |

---

## 3. Технический долг — по приоритетам

### 🔴 P0 — может ломать функциональность

| # | Проблема | Где | Комментарий |
|---|---|---|---|
| 1 | ~~**Рестарт миссии всегда грузит обучение**~~ — ✅ **закрыто 03.12.2026** | `MissionUIManager.RestartMission`, `DebriefController.RetryMission` | грузят `MissionContext.Current.sceneName`, фолбэк — активная сцена; проверено: поражение в `FirstMission(Forest)` → «Повторить» → снова `FirstMission(Forest)` (см. §25.1) |
| 2 | ~~**Битые кодировки (невалидный UTF-8)**~~ — ✅ **закрыто 03.12.2026** | `TrainingGate.cs`, `NIghtVisionController.cs`, `HimarsStrike.cs`, `TargetPingSystem.cs`, `VehicleDust.cs`, `WheelRotator.cs`, `ScreenFader.cs` | все файлы валидны как UTF-8; оставшиеся `U+FFFD` в `NIghtVisionController` (15 строк) и комментарий `TrainingGate` переписаны по-русски |
| 3 | ~~**Двойное кодирование (mojibake)**~~ — ✅ **закрыто 03.12.2026** | `DamageSystem.cs`, `VehicleSmartAI.cs` | `U+FFFD` в скриптах не осталось (проверено поиском по `Assets/Scripts`) |

> Исправлено 22.11.2026 (настройки, Группа A): инверсия `MotionBlur` + нулевая интенсивность (`PostFxRouter.ApplyMotionBlur`), сброс `windowMode` миграцией (`SettingsData.version` = 3 vs 2), мёртвые категорийные громкости (нет `MainMixer`), неработающий `duckOnMenus`, подсказка «Встать [Пробел]» при выключенных подсказках, счётчик FPS в меню, лимит FPS при включённом VSync, `ApplyHeavy` на каждом тике слайдеров. Подробности — §7.
>
> Нумерация пунктов ниже сохранена исторической (4–5 закрыты), чтобы не ломать ссылки в задачах.

### 🟠 P1 — архитектурные «протечки» и хрупкость

| # | Проблема | Где |
|---|---|---|
| 6 | Ядро (`SceneLoader`) знает про сцену бункера и ждёт `BunkerStateRestorer` | `SceneLoader.cs:117-126` |
| 7 | `MissionController` знает имя сцены обучения | `MissionController.cs:114` (`sceneName.Contains("PreparingDemo")`) |
| 8 | Поиск дрона по подстроке в имени конфига | `DroneManager.cs:175`, `:243`, `:280` |
| 9 | `MissionController` — одновременно «исполнитель» и «таймер», а директора обходят его через `CompleteMission` + флаг `autoComplete` | `MissionController.cs:13`, `:145` |
| 10 | Дублирование сценария победы/поражения между директором и `MissionController.LateUpdate` | `AmbushMissionDirector.cs:93-111`, `MissionController.cs:130-139` |
| 11 | `BunkerPauseController` — god object (10 ссылок), вручную включает/выключает компоненты | `BunkerPauseController.cs:6-15`, `:179-204` |
| 12 | Хрупкая логика `Esc` на таймерах 0.2 / 0.25 с — **частично закрыто 22.11.2026**: `timeScale`/курсор централизованы в `BunkerModalStack`, таймеры оставлены как защита от двойного `Esc` | `BunkerPauseController.cs`, `ComputerUIController.cs`, `MissionMenuController.cs` |
| 13 | Смешение двух Input API в одном проекте | `DroneFlightController`, `TrainingManager`, `NightVisionController` — старый; UI — новый |
| 14 | ПНВ через рефлексию приватного поля URP + магическое имя фичи | `NIghtVisionController.cs:22-48` |
| 15 | `PostFxRouter.Bind(NightVisionController)` — мёртвая ветка (вызов закомментирован) | `PostFxRouter.cs:39-43` |
| 16 | `SettingsPanel.NormalizeZ()` — костыль под «съехавший» по Z префаб | `SettingsPanel.cs:79-92` |
| 17 | ~~`MissionMenuController.Awake()` правит FSM из `Boot`~~ — ✅ **закрыто 22.11.2026**: переход удалён, состояние доводит `BunkerStateRestorer.EnsureGameplayState()` | `BunkerStateRestorer.cs` |
| 18 | `MissionMenuController.FindBackButton()` ищет по имени, иначе берёт первый `Button` | `MissionMenuController.cs:53-64` |
| 19 | `BunkerStateRestorer` ждёт анимацию фиксированные 2 с | `BunkerStateRestorer.cs:44` |
| 20 | `SceneLoader` ждёт фиксированные 1.5 с после загрузки | `SceneLoader.cs:10` |

### 🟡 P2 — читаемость, мусор, дубли

| # | Проблема | Где |
|---|---|---|
| 21 | Имя файла ≠ имя класса | `EWEmiter.cs` → `EWEmitter`, `MIssionRegistry.cs` → `MissionRegistry`, `DroneHealth.cs` → `EnemyDroneHealth`, `DroneFlightScript.cs` → `ShahedFlight` |
| 22 | `currentHealth` возвращает **остаток** здоровья (`=> totalHealth`) | `VehicleHealth.cs:19` |
| 23 | `ProgressService.CompleteMission(m, score)` — второй путь записи прогресса (в 5 сценах не используется) | `ProgressService.cs:122-135` |
| 24 | `GameEvents.ClearAll()` не вызывается нигде | `GameEvents.cs:25` |
| 25 | ~~`GameSession` — мёртвый singleton~~ — ✅ **закрыто 03.12.2026**: файл удалён | `MainMenu/GameSession.cs` |
| 26 | `Bootstrapper.missionRegistry` — поле без использования | `Bootstrapper.cs:6` |
| 27 | `MainMenuController.registry` нужен только для логов — **частично закрыто 22.11.2026**: недостижимый `OnBackFromMissions()` удалён | `MainMenuController.cs` |
| 28 | ~~`MissionSelectPanel` в `MainMenu` — мёртвый UI~~ — ✅ **закрыто 22.11.2026**: инстанс удалён из сцены | сцена `MainMenu.unity` |
| 29 | ~~Подробные `Debug.Log` в рабочих путях~~ — ✅ частично закрыто 03.12.2026: `ChairInteractable` очищен | `ChairInteractable`, `DroneManager`, `VehicleSmartAI` |
| 30 | `VehicleSmartAI` рисует `Debug.DrawRay` каждый кадр | `VehicleSmartAI.cs:167-168` |
| 31 | ~~`TrainingManager` удаляет все `ParticleSystem` вне Canvas и глушит аудио при смене главы~~ — ✅ закрыто: чистка точечная (`CleanupChapter` + `WreckBurnVfx.DestroyAll`) | `TrainingManager.cs` |
| 32 | `PlayerInteractionDetector` — raycast каждый кадр без троттлинга | `PlayerInteractionDetector.cs:11-35` |
| 33 | ~~Кнопки магазина/карты миссий открывают пустые окна~~ — ✅ **закрыто 03.12.2026**: мёртвые окна и методы удалены | `InteractionUIController.cs` |
| 34 | `Mission3.asset` — пустой недостижимый ассет | `Resources/Missions/Mission3.asset` |

---

## 4. Мёртвый / недостижимый код (вне 5 сцен)

**Обновлено 03.12.2026 — чистка выполнена.** Удалены как мёртвые (0 привязок в сценах/префабах и 0 живых ссылок в коде):

`HangarInteractable`, `MissionBoardInteractable`, `CloseMissionBoardButton`, `GameSession`, `MissionHud` + Editor-билдер `MissionHudBinder` (парой), `KeyBindingRow`.

Осталось (компилируется, в 5 сценах не используется, **сохранено осознанно** как задел): `DropHUD`, `IntersectorHUD` (`InterceptorHUD`), `DropDroneMechanism`, `DroppedBomb`, `IntersectorCollision` (`InterceptorCollision`), `BulletParticleCollision`, `EnemyDroneHealth` (`DroneHealth.cs`), `ShahedFlight` (`DroneFlightScript.cs`), `PerfBenchmarkRunner` (нужен Editor-инструменту `Assets/Editor/GrassOptimizationTools.cs`), `ProgressService.CompleteMission`, `MissionObjectiveType.ReachPoint` (нет данных в миссиях).

**Сцены:** в проекте осталось ровно 5 сцен игрового цикла; остальные 24 (включая `player`, `FunctionalUI-Demo`, `SampleScene`, 9 файлов `_Recovery` и демо-сцены ассет-паков) удалены 03.12.2026 — см. §24.

Удаление «бомбовых» скриптов в будущем освободит поля `DroneConfig` (`bombPrefab`, `maxAmmo`, `dropCooldown`); сейчас они оставлены вместе с `Bomb.prefab` / `S-Mine.prefab`.

---

## 5. Риски при ближайших изменениях

1. **Domain Reload / Enter Play Mode Options.** `GameStateMachine`, `MissionContext`, `EWService.BoundaryJamIntensity`, `ProgressService.data`, `SettingsService.Instance` — статические. При отключённом Domain Reload состояние протечёт между запусками. **С 28.11.2026** прогресс защищён: `ProgressService`, `MissionContext` и `BunkerStoryProgress` обнуляют статику в `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`; для `GameStateMachine`/`EWService` обнуления по-прежнему нет (`GameEvents.ClearAll()` не вызывается).
2. **Удаление «лишних» сцен.** `SceneLoader.IsSceneInBuildSettings` ищет по имени — дыры в индексах безопасны, но `SampleScene` и `TerrainDemoScene` надо убрать из Build Settings, иначе они останутся загружаемыми.
3. **Правка `DroneConfig`.** На него завязаны геймплей, HUD, РЭБ и ПНВ. Удаление «бомбовых» полей сломает `DropHUD`/`DroppedBomb` — удалять нужно вместе.
4. **Правка UI-префабов.** Editor-билдеры (`MissionSelectPanelBuilder`, `SettingsPanelPrefabBuilder`) могут перезаписать ручные изменения: сначала правьте билдер, потом префаб.
5. **Кодировки.** Перед массовым переформатированием `.cs` конвертируйте 7 битых файлов в UTF-8, иначе русские комментарии превратятся в мусор безвозвратно (часть данных уже потеряна).
6. **Новый дрон.** Помимо префаба и `DroneConfig`, его нужно добавить в `MissionDefinition.availableDrones` **и** в `DroneManager.allDronesInScene` конкретной сцены — иначе он не попадёт в `activeSlots`.
7. **Проверка экранных настроек.** `windowMode`, разрешение и лимит FPS в Editor Play Mode не отражаются в Game view — это ограничение редактора, а не регрессия; проверять их нужно в билде (данные и вызовы проверены в Play Mode, см. §7).

---

## 6. Рекомендованный порядок работ

1. **Быстрые победы (P0):** `RestartMission` (настройки Группы A закрыты — см. §7).
2. **Гигиена кодировок:** конвертация 7 файлов в UTF-8 (без изобретения нового текста — просто сохранить как UTF-8 с текущими символами, где возможно; где текст потерян — переписать осмысленно).
3. **Развязка слоёв:** убрать `BunkerStateRestorer` из `SceneLoader` (сделать событие `SceneLoader.SceneReady`), убрать `"PreparingDemo"` из `MissionController` (перенести логику crash-панели в `TrainingManager`), заменить поиск по `"FPV"` на явный `DroneRole`/флаг в `DroneConfig`.
4. **Единый реестр модальных окон** бункера вместо ручных таймеров (стек окон с приоритетом).
5. **Удаление мёртвого кода и сцен** (после подтверждения, что соответствующие фичи не вернутся).
6. **Тесты/валидация:** сейчас нет ни одного unit-теста. Минимально полезные — `ProgressService.ComputeScore`, `ProgressService.IsUnlocked`, `GameStateMachine.CanTransitionTo`, `MissionText.*`.

---

## 7. Настройки: проверенный статус (22.11.2026)

Аудит `SettingsPanel` (43 параметра): **19 — Группа A** (глобальные + `MainMenu`/`Bunker(main)`), **24 — Группа B** (дроны/миссии, в этой задаче не трогались). Проверка выполнена в Play Mode по цепочке `Boot → MainMenu → Bunker(main)`.

Группа A (проверено): режим окна, разрешение, VSync, render scale, лимит FPS, уровень качества, дистанция теней бункера, мягкие тени бункера, постобработка бункера, Motion Blur бункера, чувствительность/инверсия мыши FPS, мастер-громкость, музыка, SFX, UI, duck, подсказки взаимодействия, счётчик FPS.

Что подтверждено фактическим состоянием Unity:

* `Screen` / `SettingsApplier`: выбор режима пишет `windowMode` + зеркало `fullscreen` и обновляет кэш (`lastWindowMode`); разрешение — `resolutionWidth/Height` (`0×0` = «Текущее»); для 640×480 вызывается `Screen.SetResolution(640, 480, mode)` (кэш `lastResolutionWidth/Height` = 640/480).
* `QualitySettings`: VSync (`vSyncCount` 1↔0), лимит FPS (`targetFrameRate` = 144 при `fpsLimit = 144`, VSync принудительно 0; при 0 — `targetFrameRate = -1`), уровень качества (`GetQualityLevel` 3↔5), lod bias.
* runtime URP (клон `PC_RPAsset (Runtime)`): `renderScale` (0.6 / 0.85), `shadowDistance` (10/20/25), `m_SoftShadowsSupported` (рефлексия, false/true).
* `Camera`: `farClipPlane = bunkerFarClip` (80), `renderPostProcessing` ← «Постобработка бункера» (false/true).
* `PostFxRouter`: `MotionBlur.active/intensity` (включение → `active = true`, `intensity = 0.6`; выключение → `0`); вне бункера (`SettingsScope.IsMission`) эффект не применяется.
* `AudioMixer` (`MainMixer`): `SetFloat` работает для всех 7 Exposed Parameters; duck-музыка в меню = −9.1 дБ (×0.35), в геймплее = 0 дБ; видео-фон меню играет в шине `Music`; клики UI и «стул» слышны в шинах `UI` / `SFX`.
* `PlayerController`: `fpsMouseSensitivity` (2.0) и `fpsInvertY` читаются в реальном времени.
* `InteractionUIController`: выключение подсказок скрывает и центральную, и нижнюю («Встать [Пробел]»).
* `FpsCounterHud.ShouldDraw()` = true в `MainMenu` и `Gameplay`, false при выключенной настройке.
* Сохранение/загрузка: `settings.json` (`version: 4`) пишется с новыми полями, после перезапуска Play значения применяются; «Сброс» в `MainMenu` и `Bunker(main)` возвращает дефолты, панель остаётся открытой, строки пересобираются (13 на вкладке «Графика»).

**Ограничения проверки.** В Editor Play Mode `Screen.SetResolution`/`Screen.fullScreenMode` и `Application.targetFrameRate` не отражаются в Game view (проверять нужно в билде; путь данных и вызовы проверены). MCP-скриншоты в Play Mode при нефокусированном редакторе не содержат `OnGUI`/Overlay-UI, поэтому счётчик FPS проверен по `ShouldDraw()` и коду `OnGUI`.

**Отложено (Группа B, не трогали):** `droneFov`, `droneFarClip`, `droneShadowDistance`, `droneInvertY`, `gimbalInvertY`, `stickSpeed`, `centeringSpeed`, `gimbalSpeed`, `throttleSpeed`, `deadZone`, `throttleHold`, `motors`, `ew`, `voice`, `hudTransparency`, `hudScale`, `crosshairSize`, `hudLine`, `targetFrame`, `subtitles`, `subtitleFont`, `shake`, `throttleShake`, `trainingHints`. У `throttleShake` и `trainingHints` **нет потребителей** — чинить вместе с миссиями.

---

## 8. Итоговая оценка

Проект находится в состоянии **играбельного вертикального среза**: полный цикл «меню → бункер → обучение → боевая миссия → дебриф → бункер» работает, прогресс и настройки сохраняются, есть два разных по механике уровня и общая боевая система (физика дрона, урон по модулям, РЭБ, HUD, ПНВ).

Основные слабые места — не геймплей, а **связность**: ядро знает про конкретные сцены, директора миссий дублируют логику `MissionController`, UI-модальность держится на таймерах, а часть файлов имеет повреждённые кодировки. Всё это локально и чинится без переписывания проекта.

---

## 9. Унификация UI и вёрстка (22.11.2026)

Задача: привести `MainMenu` и `Bunker(main)` к стилю главного меню (`HUF Pack.png`, `LiberationSans SDF`, красный `#DB143D`) и убрать наложения. Боевые сцены (`PreparingDemo`, `FirstMission(Forest)`), их HUD и панели не затрагивались.

### 9.1 Что изменено

| Область | Было | Стало |
|---|---|---|
| `SettingsPanel` | плоская панель на весь экран, Arial, синяя активная вкладка, строки 56 px, контрол 260 px у правого края | модалка 1400×920, TMP, белая активная вкладка с красной полосой, строки 50 px, подпись + значение + контрол 320 px |
| Вкладки/список | список начинался на 16 px выше низа вкладок и перекрывал их | список начинается через 12 px после вкладок |
| Дропдаун | опции на всю ширину 1852 px, текст с 3 пробелами | опции 320×40 справа, красная полоса выбранной, отступ 16 px |
| Слайдеры/тумблеры | синяя заливка, зелёная галочка, «✓» | стальная заливка HUF #49/#22, чекбоксы HUF #20/#21 |
| «Сброс»/«X» | белые `UISprite`, текст 30 px, кнопки в разных инстансах | в префабе, HUF #1 + `#DB143D`, 168×44 и 48×48, ровно одна в сцене |
| `PausePanel` | 3 серые кнопки 320/320/400×70 внизу, без плашки | модалка 560×620, кнопки 460×60, красный выход, футер |
| `MissionSelectPanel` | полупрозрачная плашка, горизонтальная лента карточек 400×400, тёмный заголовок, смешанные поколения вёрстки | непрозрачный терминал с рамкой, вертикальный список 840×150, светлый заголовок, детали 860×814 |
| `MissionCard` | серая плитка #12, чужой замок, LE 400×400 | плоская плитка 840×150, превью 200×126, HUF #20/#50, рамка выбора `#DB143D` |
| `ComputerOS` | белый квадрат «миссии» | металлическая плитка 160×160 + иконка #15 + шапка/футер терминала |
| Подсказки | белый TMP 28 без фона | плашки 560×56 / 460×52, красный акцент (**22.11.2026** заменены на компактные надписи 20/18 px с `Outline` — см. §9.5) |
| ~~`ShopWindow`~~ | заголовок 60, кнопка 300×80 `UISprite` | плашка 720×420, заголовок 32, кнопка 220×56 красная; **объект удалён из `Bunker(main)` 03.12.2026** |

### 9.2 Технические решения

* `Assets/Scripts/UI/TacticalUITheme.cs` — единые цвета/размеры и `ButtonColorBlock()`; `Assets/Scripts/Editor/TacticalUIBuilder.cs` — загрузка HUF-спрайтов/шрифта, стилизация, `BuildTacticalFrame`.
* `SettingsPanelPrefabBuilder` и `MissionSelectPanelBuilder` переписаны на **in-place** правку (`LoadPrefabContents` → `SaveAsPrefabAsset`) и идемпотентны: `Header`/`MissionDetailsPanel` не пересоздаются, ссылки сцен сохраняются.
* Крупные панели используют плоскую заливку + собственную рамку (2 px контур + красные уголки), потому что `#12`/`#7` при растяжении дают внутренние линии поверх контента.
* Фикс активной вкладки: `SettingsPanel.SelectTab()` меняет `Image.color`, `fontStyle` и красную полосу напрямую (ColorTint не применялся без смены состояния `Selectable`). При смене вкладки скролл сбрасывается вверх.
* `SettingsListBuilder` строит TMP-строки; для описаний миссий включён перенос строк (`Normal`), для однострочных подписей — `NoWrap`.
* `CanvasScaler` остался `ConstantPixelSize` (как в эталоне); макет рассчитан на 1920×1080 и использует anchor-based привязки.

### 9.3 Проверено в Play Mode

* `MainMenu`: главное меню без изменений; настройки — 4 вкладки (13/10/8/12 строк), дропдаун, слайдер, тумблер, «Сброс» (панель остаётся открытой), «X»/`Esc`; клики и hover работают.
* `Bunker(main)`: пауза → настройки → `Esc` (закрывает только настройки), «Продолжить», «Выйти в главное меню» (persistent-вызовы на месте); подсказки у стула/терминала; рабочий стол; иконка «Миссии»; список миссий, детали, блокировка, `LaunchButton`, «Назад».
* Геометрические проверки: карточки 816×150 внутри 860-й колонки, детали 860×814, `LaunchButton` 812×64 (14 px до низа), кнопки паузы внутри плашки, иконка рабочего стола не пересекается с шапкой/футером, текст не выходит за свои rect.
* Консоль Unity — **0 ошибок**.

### 9.4 Остаётся (не входило в задачу)

* У миссий `Mission1/Mission2` не задан `preview`, поэтому обе карточки показывают один и тот же дефолтный скриншот из префаба. Нужны превью-ассеты (или фолбэк по роли дрона) — это контент, а не вёрстка.
* `InteractionUIController` по-прежнему не скрывает подсказки при открытом `ComputerOS` (они скрываются паузой и самим ОС только логикой стека); при желании стоит вынести в общий менеджер модальности.
* `CanvasScaler` фиксирован в пикселях: на не-16:9 разрешениях модалки сохраняют абсолютный размер. При необходимости перейти на `ScaleWithScreenSize` (1920×1080, match 0.5).

### 9.5 Подсказки взаимодействия — компактные надписи (22.11.2026)

Задача: убрать металлические плашки у подсказок в `Bunker(main)`, сделать их компактными читаемыми надписями и переставить по экрану. Затронуты только сцена `Bunker(main).unity` и документация — C#-скрипты, префабы и общий материал `LiberationSans SDF` не менялись.

| Что | Было | Стало |
|---|---|---|
| `InteractionHint` | `Plate` (HUF, 560×56) + `Accent` (красная полоса 3×32) + TMP 22 | только `CanvasGroup` + TMP-`Label` **20 px** + `Outline` |
| `SittingHint` | `Plate` (460×52) + `Accent` (3×28) + TMP 20 | только `CanvasGroup` + TMP-`Label` **18 px** + `Outline` |
| `InteractionHint` позиция | `(0, +150)` — выше центра | **`(0, −270)`** = 810 px от верха, 75 % высоты (граница 3-й/4-й четверти), `sizeDelta 560×40` |
| `SittingHint` позиция | `(0, −440)` — 100 px от низа | **`(0, −470)`** — центр 70 px от низа, нижняя кромка 52 px, `sizeDelta 460×36` |
| Шрифт / цвет / отступы | LiberationSans SDF, белый, `margin 26/4` | LiberationSans SDF, белый, `margin 0`, Center + NoWrap |

Технические решения:

* Дочерние `Plate` и `Accent` удалены у обеих подсказок; остались только `CanvasGroup` на корне и TMP-`Label`. Ссылки `hintGroup` / `hintText` / `sittingHintGroup` / `sittingHintText` указывают на корни (`CanvasGroup`) и `Label` (`TMP_Text`) — не менялись, `Missing` нет.
* Читаемость на любом фоне бункера — компонент `UnityEngine.UI.Outline` на `Label` (`(0,0,0,0.85)`, смещение `1.5,−1.5`, `useGraphicAlpha`). Это дешёвая замена TMP-underlay: TMP `outline`/`underlay` живут **в материале**, и их включение потребовало бы правки общего `LiberationSans SDF` (обводка у всех надписей проекта) либо нового material preset — отклонено, чтобы не трогать общие ассеты и код.
* Editor-билдеры (`SettingsPanelPrefabBuilder`, `MissionSelectPanelBuilder`, `MissionContentBuilder`) — `[MenuItem]`-only, плашки подсказок они не создают; повторный запуск удаление не откатит.
* `CanvasScaler` у `InteractionCanvas` — `ScaleWithScreenSize`, 1920×1080, match 0.5, поэтому `anchoredPosition` задаётся в референсных пикселях (`y = −270` = ровно 810 px от верха при 1080p).
* Место подсказок в иерархии не менялось: `InteractionHint` и `SittingHint` — первые сиблинги `InteractionCanvas`, все модалки (`ComputerOS`, `MissionSelectPanel`, `PausePanel`, `SettingsPanel`) рисуются поверх них.

Проверка (Play Mode, `Bunker(main)`):

1. Подход к стулу — «Сесть [E]» на 75 % высоты, без плашки, белый текст с обводкой (проверено и прямым вызовом, и реальным нажатием `E` через Input System).
2. Игрок сидит — «Встать [Пробел]» внизу (52 px от низа), без плашки; вставание по `Пробел` возвращает подсказку «Сесть [E]» через обычный путь.
3. Сидя + взгляд на терминал — одновременно «Войти в систему [E]» (75 %) и «Встать [Пробел]» (низ): зазор между rect 162 px, тексты/мониторы не перекрываются.
4. Настройка «Подсказки взаимодействия»: при `showInteractionHints = false` `ShowHint`/`ShowSittingHint` оставляют `CanvasGroup.alpha = 0` у обеих подсказок, при включении — снова 1.
5. Консоль Unity — 0 ошибок; `git status` — только `Bunker(main).unity` и файлы `Docs/`; временные скриншоты в `Temp/UIAudit/` удалены.

### 9.6 Список миссий: карточки больше не «чёрный прямоугольник» (22.11.2026)

Задача: в `MissionSelectPanel` левая колонка (`Scroll View`) выглядела сплошным чёрным прямоугольником — карточки «Тренировка» и «БТР и РСЗО», их плашки, текст, иконки и красная рамка выбора не отображались, хотя клики по этим зонам выбирали миссию и правая панель деталей обновлялась корректно.

| Что | Было | Стало |
|---|---|---|
| `Scroll View/Viewport` | `Mask` (Image-based stencil, `showMaskGraphic = false`) **и** `RectMask2D`; `Image` полностью прозрачный | только `RectMask2D`; `Image` остаётся прозрачным (`alpha = 0`), legacy `Mask` удалён |
| Плашка карточки | `(0.10, 0.11, 0.12)` — почти сливалась с подложкой списка | `TacticalUITheme.MissionCardFill` `(0.13, 0.14, 0.155)` ≈ `#212428` |
| Подложка списка | `(0.02, 0.022, 0.025, α 0.92)` | `TacticalUITheme.MissionListFill` `(0.015, 0.016, 0.018, α 0.96)` |
| Порядок детей карточки | `MetaText` рисовался после `LockedOverlay` (метаданные оставались яркими под затемнением) | `Preview → NameText → MetaText → isCompleted → LockedOverlay → SelectedFrame` |

Причина: материал `Mask` включает `UNITY_UI_ALPHACLIP`; при `alpha = 0` у `Image` маски фрагменты вырезаются, stencil не записывается, и все графики карточек с `Stencil Comp: Equal` не растеризуются. Raycast-фильтры `Mask`/`RectMask2D` проверяют только попадание в прямоугольник, поэтому клики продолжали работать — отсюда симптом «невидимые, но нажимаемые» карточки. В `SettingsPanel` был только `RectMask2D`, поэтому список настроек не пострадал.

Технические решения:

* `MissionSelectPanelBuilder.BuildScrollView()` удаляет legacy `Mask` через `DestroyImmediate` перед настройкой `RectMask2D`; фон списка и плашка карточки берутся из `TacticalUITheme` (`MissionListFill` / `MissionCardFill`).
* `MissionSelectPanelBuilder.NormalizeCardOrder()` явно задаёт `SetSiblingIndex` для шести детей карточки — повторный прогон билдера баг не возвращает (проверено: `Tools ▸ DroneSimulator ▸ Mission UI ▸ Rebuild Prefabs`).
* Правки только в `MissionSelectPanel.prefab`, `MissionCard.prefab`, `MissionSelectPanelBuilder.cs`, `TacticalUITheme.cs`. Сцены (`Bunker(main)`, `MainMenu`), правая панель деталей, шапка и «НАЗАД» не менялись; сценовых оверрайдов на удалённый компонент не было.
* Прогон билдера может обновить общий атлас `LiberationSans SDF - Fallback.asset` (TMP добавляет глифы). Этот файл в задачу не входит и был откачен через `git checkout`.
* `Mask` остался только один такой в UI-префабах — теперь их нет вообще (в `SettingsPanel` и `MissionSelectPanel` используется `RectMask2D`).

Проверка (Play Mode, `Bunker(main)`, 22.11.2026):

1. Обе карточки видны: превью 200×126, заголовок 22 Bold, метаданные (`1 цель · без лимита` / `2 цели · без лимита`), на заблокированной — замок и «ЗАБЛОКИРОВАНО» (затемнение накрывает всю карточку, включая метаданные).
2. Клик по «Тренировке» — рамка `#DB143D` на ней, детали «Тренировка», статус «НЕ ВЫПОЛНЕНО», `LaunchButton` активна («ЗАПУСТИТЬ МИССИЮ»).
3. Клик по «БТР и РСЗО» — рамка переезжает на вторую карточку, детали «БТР и РСЗО», статус «ЗАБЛОКИРОВАНО», `LaunchButton` = «НЕДОСТУПНО» (`interactable = false`).
4. «НАЗАД» закрывает меню (`MissionMenuController.IsOpen = false`, `CanvasGroup.alpha = 0`); пауза/настройки/подсказки не затронуты.
5. Консоль Unity — **0 ошибок**; `git status` — только два префаба, два скрипта и `Docs/`; временные снимки в `Temp/UIAudit/` удалены.

### 9.7 Анимированный фон рабочего стола `ComputerOS` (22.11.2026)

Задача: заменить статичный фон `Textures/comp.png` фоном оператора БПЛА из `Assets/Textures/Gemini_Generated_Gif_ymmp07ymmp07ymmp.gif` (вращающийся радар, пустая левая зона под ярлыки). Требования: радар крутится при открытом рабочем столе (`ComputerUIController` выставляет `Time.timeScale = 0`), цикл бесшовный, иерархия и логика ОС (`E` / `Esc`, блокировка вставания) не меняются.

| Что проверили | Результат |
|---|---|
| Импорт GIF в Unity | `textureType: Default`, `spriteMode: 0`, flipbook 1×1 — берётся только первый кадр, анимации нет |
| Параметры GIF | 640×360 (ровно 16:9), 30 кадров по 10 cs → 10 fps, 3.0 с, loop = 1 |
| Разница кадров (яркость, зона радара) | шаг 1.1–1.4, стык `f29 → f0` = **3.66**; «кадр i vs f0» растёт до 9.7 к f26 |
| Угол лепестка по кадрам | голова проходит полный оборот, но ширина следа растёт 15° → 80°, `f0` — пустой радар |
| Вывод | GIF — «разгон радара», а не цикл; покадровая анимация (`Sprite[]`) дала бы видимый сброс каждые 3 с |
| `ffmpeg` / `MediaEncoder.EncodeVideo` | ffmpeg в системе нет; статического `EncodeVideo` в Unity 6000.6 нет → вариант «mp4 + VideoPlayer» требовал своего энкодера |

Решение — **пластина + вращаемый лепесток** (полный разбор — `04` §9):

* `Assets/Textures/DesktopBackground/DesktopBackground_plate.png` — кадр 0 (пустой радар, карта, рамка), назначается на `Image` самого `ComputerOS` (растянут на весь канвас, `Simple`, без `preserveAspect`). С 22.11.2026 **очищена**: мусорный текст справа сверху заклеен клоном фона, круг радара — чистый графит, кольца 26/44.5/63 и обод `r = 79.5` (центр 524;179) перерисованы ровными окружностями, буквы N/E/S/W и красные дуги сохранены.
* `Assets/Textures/DesktopBackground/DesktopBackground_sweep.png` — **процедурный луч 1024×1024 RGBA32** (генерируется в `DesktopBackgroundSetup.GenerateSweepTexture`): сектор 65°, передняя кромка `#FF2A55`, шлейф `#DB143D` (alpha 0.42 → 0), `alpha = 0` вне сектора. Старый вариант (пиксельная разница кадра 14 и пластины, R ≈ 105.5) тянул за лучом серый «призрак» радара.
* `ComputerOS/DesktopSweep` — дочерний объект с индексом 0 (под `Btn_Missions`, `TerminalHeader`, `TerminalFooter`), `Image` = лепесток, `raycastTarget = false`, квадрат `473.55×473.55`, `pivot (0.5, 0.5)`, `anchoredPosition (612, 3)` = центр радара (524;179).
* `Assets/Scripts/UI/DesktopRadarSweep.cs` — вращение `120°/с` по часовой на `Time.unscaledDeltaTime`; ранний выход при `ComputerUIController.IsOpen == false`, поэтому закрытый рабочий стол кадры не тратит (объект ОС после `CloseDesktop()` остаётся активным с `alpha = 0`).
* `Assets/Scripts/Editor/DesktopBackgroundSetup.cs` — пункты меню `Tools ▸ DroneSimulator ▸ UI`: настройка импорта кадров и привязка фона к сцене (идемпотентно).
* Сжатие кадров — `Uncompressed`: при `Normal` (DXT) на контрольном скриншоте была блочность контуров карты и колец радара. Кадры 640×360, поэтому ~0.9 МБ на текстуру.
* Исходный `.gif` после извлечения удалён; `comp.png` оставлен на диске, но **ссылок на него в сцене больше нет** (проверено поиском GUID по `Assets/`).

Проверка (Play Mode, `Bunker(main)`, 22.11.2026):

1. Рабочий стол открыт → `IsOpen = true`, `Time.timeScale = 0`, `DesktopSweep.localEulerAngles.z` растёт (0 → 179° → 350°), т.е. радар вращается на «замороженном» времени.
2. Фон заполняет 1920×1080 без обрезки, иконка «МИССИИ» 160×160 читается в свободной левой зоне, шапка (56 px) и футер (48 px) — поверх фона.
3. Клик по иконке → `MissionMenuController.IsOpen = true`, `CanvasGroup.alpha = 1` (панель миссий открывается).
4. `CloseDesktop()` → `IsOpen = false`, `timeScale = 1`, угол замирает (138.87 → 138.87 спустя несколько секунд); повторное открытие возобновляет вращение с того же угла.
5. Консоль Unity — **0 ошибок и варнингов**; `git status` — `Bunker(main).unity`, два новых скрипта и папка `Textures/DesktopBackground/`; побочная правка TMP-атласа `LiberationSans SDF - Fallback.asset` откачена через `git checkout`.
6. Временные скриншоты в `Temp/UIAudit/` удалены.

Ограничения (приняты осознанно):

* Источник 640×360 → на 1920×1080 это 3× апскейл, картинка мягкая; другого разрешения в исходнике нет.
* Плавность ограничена дискретностью исходных 30 кадров только при покадровом воспроизведении; в принятом решении лепесток вращается непрерывно (60 fps и выше), шва цикла нет.
* Фон по-прежнему растягивается на весь канвас, поэтому на не-16:9 радар будет слегка эллиптическим (как и прежний `comp.png`); `preserveAspect` не включался, чтобы не получить чёрные поля.

### 9.8 Чистый луч радара и очистка пластины (22.11.2026)

Задача: убрать артефакты вычитания GIF (серые пятна, которые «тянулись» за вращающимся лучом), поставить луч ровно в центр радара и почистить подложку.

| Что | Было | Стало |
|---|---|---|
| Луч | вырез из GIF с «призраком» всего радара, обрезка по R ≈ 105.5 | процедурный 1024×1024 RGBA32: сектор 65°, `#FF2A55` → `#DB143D`, `alpha = 0` вне сектора |
| Пивот `DesktopSweep` | (526;184) при реальном центре (524;179) | `(0.5, 0.5)`, `anchoredPosition (612, 3)`, квадрат `473.55×473.55` — центр совпадает с радаром |
| Обод на пластине | эллипс 81 × 84.7 (GIF растянут по высоте) | ровная окружность `r = 79.5`; кольца 26 / 44.5 / 63 перерисованы |
| Подложка | мусорный текст справа сверху, зелёный шум в круге | текст заклеен клоном фона, круг — чистый графит (`maxChroma = 4`), буквы N/E/S/W и красные дуги сохранены |

Технические решения:

* `Assets/Scripts/Editor/DesktopBackgroundSetup.cs` — `GenerateSweepTexture()` (суперсэмплинг 3×3, жёсткая отсечка по центру пикселя: за пределами 65° альфа ровно 0) и `CleanPlateTexture()` (клон-заплатка вместо текста, графитовая заливка эллипса старого обода `a = 83`, `b = 86.5`, маска букв `lum ≥ 130` + дилатация, перерисовка колец/перекрестия/обода). Обе операции идемпотентны.
* `ApplySweepRect()` в `BindBunker()` — размер и позиция считаются от эталонного канваса 1920×1080 (`size = 2 · 78 · 3 / (506/512) = 473.55`); если `ComputerOS` в сцене другого размера, билдер пишет предупреждение в консоль.
* Изменения только в `Bunker(main)` (RectTransform `DesktopSweep`), текстурах и editor-скрипте; `DesktopRadarSweep`, префабы и боевые сцены не менялись.

Проверка (Play Mode, `Bunker(main)`, 22.11.2026):

1. Два кадра с разными углами луча: вращение ровно вокруг центра, кромка доходит до обода и не выходит за него, шлейф плавный, пятен и «призраков» нет.
2. `DesktopSweep`: `size 473.55`, `pivot (0.5, 0.5)`, мировой центр `(1572, 543)`; радиус луча 234 px против 238.5 px обода.
3. Пластина: внутри круга `maxChroma = 4`; в зоне бывшего текста нет пикселей > 60 (mean 9.9 против 9.8 у чистого фона); буквы и красные дуги на месте.
4. Консоль Unity — 0 ошибок; `git status` — только `Bunker(main).unity`, папка текстур, editor-скрипт и `Docs/`; `Temp/UIAudit/` удалён.

---

## 10. Fix-QA: исправления по результатам сквозного аудита (22.11.2026)

Аудит цикла `Boot → MainMenu → Settings → Bunker(main) → Pause → ComputerOS → MissionSelectPanel → MainMenu → Bunker(main)` выявил 2 критичных, 13 средних и 14 мелких дефектов. Исправления выполнены четырьмя этапами, каждый — с проверкой в Play Mode.

### 10.1 Что исправлено

| ID | Проблема | Исправление | Файлы |
|---|---|---|---|
| **K1** | Прямой старт `Bunker(main)` оставлял FSM в `MainMenu`: `Esc` не открывал паузу, `BunkerStateRestorer` не мог довести `Loading → Gameplay` | `EnsureGameplayState()`: `Boot → MainMenu → Loading → Gameplay` по матрице FSM; самовольный переход из `MissionMenuController.Awake()` удалён | `BunkerStateRestorer.cs`, `MissionMenuController.cs` |
| **K2** | `CloseMissionMenu()` не восстанавливал `timeScale`/курсор → «замороженная» игра без модалки | Координатор `BunkerModalStack` (`AnyOpen` + `Apply()`) стал единственным владельцем `Time.timeScale` и `Cursor` | **новый** `BunkerModalStack.cs`, `MissionMenuController.cs`, `ComputerUIController.cs`, `BunkerPauseController.cs`, `SettingsPanel.cs` |
| **M1** | Подсказки взаимодействия висели поверх терминала, рейкаст крутился при `timeScale = 0` | `PlayerInteractionDetector`: при `BunkerModalStack.AnyOpen` → `HideHint()` и выход из `Update()` | `PlayerInteractionDetector.cs` |
| **M2** | `FindAnyObjectByType<MissionMenuController>` каждый кадр при открытом ОС | Ссылка кэшируется в `Awake`, в `Update` — только чтение; `ToggleDesktop` использует кэш | `ComputerUIController.cs` |
| **M3** | «ЗАПУСТИТЬ МИССИЮ» активна до выбора миссии | `ShowEmpty()`: `launchButton.interactable = false`, подпись «ВЫБЕРИТЕ ОПЕРАЦИЮ» | `MissionDetailsPanel.cs` |
| **M4** | При открытии панели миссий ничего не выбрано | `SelectDefaultMission()` — первая доступная миссия выделяется сразу, правая панель показывает брифинг | `MissionSelectScreen.cs` |
| **M5** | Первый `Esc` закрывал только детали (выглядело как «Esc не работает») | Один `Esc` закрывает всю панель, как «НАЗАД» | `MissionMenuController.cs` |
| **M6** | Битые сериализованные ссылки в `Bunker(main)` (`chairCollider`, `registry`, `playerController`) | Ссылки назначены в сцене (фолбэки в коде остались как страховка) | `Bunker(main).unity` |
| **M9** | `OpenMissionMenu()` без guard'а + отложенный `Destroy` → 4 карточки на кадр | `if (IsOpen) return;` и отвязка карточек от `Content` до `Destroy` | `MissionMenuController.cs`, `MissionSelectScreen.cs` |
| **M10** | Раскрытый дропдаун «запоминался» между открытиями панели | `SettingsListBuilder.CollapseDropdown()` вызывается из `SettingsPanel.Hide()` | `SettingsListBuilder.cs`, `SettingsPanel.cs` |
| **M11** | «Сброс» срабатывал с одного клика и без подтверждения | Двухшаговый сброс: «Сброс» → «Подтвердить?» (3 с), размеры кнопки не менялись | `SettingsPanel.cs` |
| **M13** | Возврат `MainPanel` зависел от persistent-вызова в сцене | Событие `SettingsPanel.Closed` + подписка `MainMenuController` (работает и по `X`, и по `Esc`) | `SettingsPanel.cs`, `MainMenuController.cs` |
| **m4** | Панель миссий и иконка «МИССИИ» без звуков клика | `UISoundService.Attach` для панели (в `Awake` и после `Populate`) и `DesktopIcon` | `MissionMenuController.cs`, `DesktopIcon.cs` |
| **m7** | Мёртвый `MissionSelectPanel` в `MainMenu` | Инстанс удалён из сцены, поле `missionSelect` и недостижимый `OnBackFromMissions()` убраны из кода | `MainMenu.unity`, `MainMenuController.cs` |
| **m9** | Три объекта с именем `Content` | Переименованы в `SettingsContent`, `MissionListContent`, `DetailsContent` (ссылки — через `[SerializeField]`, поиск по имени не используется) | `Bunker(main).unity` |
| **m11** | Цель «Не потерять все борта» неверна для обучения | Для `PreparingDemo` выводится «Борт можно заменить после потери» (по `sceneName`, `.asset`-файлы не менялись) | `MissionDetailsPanel.cs` |
| **m13** | Выход из игры без подтверждения | Двухшаговое «Выход» → «Выйти?» (3 с, `Esc` отменяет), затем `Quit()` | `MainMenuController.cs` |

### 10.2 Сознательно не менялось

* **M7** — пауза со стула (`Esc` сидя игнорируется) оставлена как есть по решению дизайна.
* **M8** — `ShopWindow` / `InteractionUIController.CloseShop()` не трогались в рамках UI-унификации; **03.12.2026 удалены** как мёртвый код (см. §24).
* **M12** — `SceneLoader.postLoadDelay = 1.5 с` оставлен: задержка скрывает телепортацию на стул после миссии.
* Остальные мелкие пункты (`m1` позиции подсказок, `m2` `Cursor.visible`, `m3` hover-звуки, `m5` превью миссий, `m6` скролл настроек, `m8` магазин, `m10` подписи «только для миссий», `m12` логи, `m14` разрешение в редакторе) — без изменений.

### 10.3 Проверка (Play Mode, 22.11.2026)

| Сценарий | Результат |
|---|---|
| Прямой старт `Bunker(main)` | `state = Gameplay`, `timeScale = 1`, `Cursor.Locked`, `Esc` открывает паузу |
| Панель миссий без ОС (закрытие) | `timeScale = 1`, курсор захвачен, `AnyOpen = false` |
| Панель миссий поверх ОС (закрытие) | `timeScale = 0`, ОС остаётся открытым |
| Открытие терминала | центральная подсказка `alpha = 0`; после закрытия снова `alpha = 1` |
| Панель миссий | автовыбор «Тренировки», 2 карточки, `goal1 = «Борт можно заменить после потери»`, у заблокированной — «Не потерять все борта» + `interactable = false` |
| `Esc` в панели миссий | закрывает всё за одно нажатие, возврат на рабочий стол |
| Двойной `OpenMissionMenu()` в одном кадре | 2 карточки (раньше 4) |
| Настройки: дропдаун | после закрытия по `X` и повторного открытия строк 13 (свёрнут) |
| Настройки: «Сброс» | 1-й клик — «Подтвердить?» (значения не меняются), 2-й — дефолты, панель открыта |
| Настройки: `X` / `Esc` | `MainPanel.alpha = 1`, панель закрыта |
| Выход из игры | 1-й клик — «Выйти?», `Esc` отменяет, таймаут 3 с возвращает «Выход», 2-й клик завершает Play |
| `MainMenu` без `MissionSelectPanel` | сцена чистая, `Play/Settings/Exit` работают |
| Полный цикл `MainMenu → Bunker → Pause → Settings → ComputerOS → MissionSelect → MainMenu → Bunker` | без ошибок, без дублей синглтонов (`SceneLoader/SettingsService/Pause/Computer = 1`) |
| Консоль Unity | 0 ошибок проекта (только известный внешний warning VideoPlayer `Color primaries`) |

---

## 11. Fix-QA тренировочной миссии `PreparingDemo` (22.11.2026)

Сквозной аудит цикла `Bunker(main) → ComputerOS → PreparingDemo → пауза/настройки → победа/поражение → Bunker(main)` выявил 4 критичных, 16 средних и 10 мелких дефектов. Исправления выполнены четырьмя этапами, каждый — с проверкой в Play Mode.

### 11.1 Что исправлено

| ID | Проблема | Исправление | Файлы |
|---|---|---|---|
| **C1** | Кольца «сгорали» до шага полосы препятствий → `2/3` и softlock | `TrainingGate.OnGatePassed` отдаёт арку; учёт в `TrainingManager` (`HashSet`) + `ResetGateProgress()` при входе в `StrikeFlyGates` и после замены борта | `TrainingGate.cs`, `TrainingManager.cs` |
| **C2** | Панель краха в обучении замораживала время и отменяла респавн | `CrashPanel` не открывается при наличии `TrainingManager`; респавн на `WaitForSecondsRealtime(1.5f)` + субтитр «БОРТ ПОТЕРЯН · ЗАМЕНА» | `MissionController.cs`, `TrainingManager.cs` |
| **C3** | Переход главы зависал при `timeScale = 0` | `ScreenFader` на `unscaledDeltaTime` / `WaitForSecondsRealtime` | `ScreenFader.cs` |
| **C4** | Прямой старт `PreparingDemo`: FSM оставался в `Boot`, дебрифа и прогресса нет | `GameStateBootstrap.EnsureGameplayState()` (+ `SettingsService`) в `MissionController.Awake`; защита дебрифа от `MissionContext.Current == null` | `GameStateBootstrap.cs` (новый), `MissionController.cs`, `DebriefController.cs` |
| **M1** | В паузе миссии не было настроек | Кнопка «Настройки» + инстанс `SettingsPanel.prefab`, `MissionUIManager.OpenSettings`, `Esc`: настройки → пауза → игра | `PreparingDemo.unity`, `MissionUIManager.cs` |
| **M2** | Пауза не останавливала звук, FSM не переходил в `Paused` | `ApplyPausedState`: `timeScale = 0`, `AudioListener.pause = true`, FSM `Paused`; клики UI через `ignoreListenerPause` | `MissionUIManager.cs`, `UISoundService.cs` |
| **M3** | `mapCenter = NULL` — границ полигона и «потери сигнала» не было | `MapCenter`, `safeRadius 220` / `maxRadius 300`, `outOfBoundsGrace 5 с`, события + автовозврат в зону, субтитр-предупреждение | `DroneManager.cs`, `TrainingManager.cs`, сцена |
| **M4** | `spawnPosChapter3 = Chapter2_spawn` — 315 м до танка | Отдельный `Chapter3_spawn` (45 м), `DroneManager.RespawnPoint` переключается по главам | сцена, `TrainingManager.cs`, `DroneManager.cs` |
| **M5** | Дебриф «3 / 1» | `Mission1.targetCount = 3` → «3 / 3», 175 очков | `Mission1.asset` |
| **M6** | Панели миссии в legacy-стиле (`UISprite`, серые кнопки, «Вы рызбились», `MISSION`/`STATS`) | `TrainingPanelsBuilder`: scrim 0.62, плита HUF, рамка + красные уголки, кнопки 460×60, TMP 30/24/18/15/11, исправленные тексты | `TrainingPanelsBuilder.cs` (новый), сцена |
| **M7** | `InstructionText` — мелкий текст без плашки, зелёные кейкапы; `FadeText` смещён влево | Плашка Tactical Metal + `Label` 18, кейкапы `#DB143D`; `FadeText` → `Center` 64 | `TrainingPanelsBuilder.cs`, `TrainingManager.cs` |
| **M8** | HUD на английском, зелёная палитра | OSD локализован, палитра `Steel` + `AccentRed` для захвата/РЭБ | `ReconHUD.cs`, `StrikeHUD.cs` |
| **M9** | ПНВ не работал: фича `NightVisionFeature` ≠ `"Night Vision Feature"` | Фича переименована в `Night Vision Feature`; `config` назначен; ложный `isNightVisionActive` сброшен | `PC_Renderer.asset`, префабы дронов |
| **M10** | Поиск ударного дрона по подстроке `"FPV"` | `DroneConfig.droneRole` (+ фолбэк по имени для старых конфигов) | `DroneConfig.cs`, `DroneManager.cs`, `.asset` |
| **M11** | Ввод двигал обучение/зум/захват/ПНВ на паузе | Guard `Time.timeScale <= 0` в `TrainingManager`, `DroneManager`, `TargetLockManager`, `FPVZoom`, `NightVisionController` | перечисленные скрипты |
| **M12** | `RestartMission()` всегда грузил `PreparingDemo`, без `Loading` | Рестарт по `MissionContext.Current?.sceneName`, FSM через `Loading`; `Loading` разрешён из `Gameplay`/`Paused` | `MissionUIManager.cs`, `GameStateMachine.cs` |
| **M13** | В дебрифе только «Вернуться в бункер» | Добавлены «ПОВТОРИТЬ» и «В ГЛАВНОЕ МЕНЮ» (+ `Esc` = в бункер) | `DebriefController.cs`, сцена |
| **M14** | Смена главы удаляла все `ParticleSystem`/глушила `AudioSource` в сцене | `CleanupChapter()` — только эффекты/звуки уходящих глав (`ParticleSystem.Clear`, без предупреждений sub-emitters) | `TrainingManager.cs` |
| **M15** | `trainingHints` без потребителя, субтитров нет | `trainingHints` скрывает текст инструктора; отдельный канал `SubtitleText` с `subtitlesEnabled`/`subtitleFontSize` | `TrainingManager.cs`, сцена |
| **M16** | Два активных `AudioListener` | `AudioListener` удалён у `BackgroundCamera` | сцена |
| **m1** | `TrainingStep.Completed` не выставлялся | Шаг и глава выставляются явно перед завершением | `TrainingManager.cs` |
| **m2** | Дрон падал с 10 м при спавне | `ResolveSpawnPosition()` — raycast до опоры + зазор 0.8 м | `DroneManager.cs` |
| **m3** | Триггеры колец не совпадали с арками (перепутаны оси) | BoxCollider = мировой AABB рендерера с учётом поворота | сцена |
| **m4** | Пустые VFX/дым у целей, модулей и стены | `BigExplosion`, `VFX_Fire_01_Medium_Smoke`, `SmokeEffect`, `dust` | сцена |
| **m6** | `DebriefCamera` в `(0,0,0)` | Ракурс `(-49, 57.7, -40.8)` на танк | сцена |
| **m9** | После возврата выделялась пройденная миссия | Автовыбор первой непройденной доступной миссии | `MissionSelectScreen.cs` |
| **m10** | «Борт можно заменить» противоречило поведению | Теперь соответствует: замена борта реально работает | `TrainingManager.cs` |

**Не менялось (по решению):** `Mission1.description` (m5), бонус за время/`timeLimit` (m7), `GimbalDrone Variant/DroneCollision.config` (m8).

### 11.2 Проверка (Play Mode, 22.11.2026)

| Сценарий | Результат |
|---|---|
| Прямой старт `PreparingDemo` | `FSM = Gameplay`, `SettingsService` поднят, настройки применены (FOV 100, farClip 2000); завершение → `Debrief` |
| Кольца | ранний пролёт игнорируется, при входе в шаг сбрасывается, 3/3 → `StrikeDestroyTarget` |
| Потеря борта | `CrashPanel` не открывается, `timeScale = 1`, субтитр «БОРТ ПОТЕРЯН · ЗАМЕНА 1.5 с», новый борт на земле (y ≈ 0.9), шаг сохранён |
| Переход глав | глава 2 у дома, глава 3 — 45 м от танка (было 315 м); фейдер работает и при `timeScale = 0` |
| Пауза/настройки | `Esc` → `Paused`, `timeScale 0`, звук на паузе; настройки 13/10/8/12; `Esc` → пауза → игра |
| ПНВ | фича найдена, `N` включает/выключает, ошибок `[NV]` нет |
| Границы | вылет за `maxRadius` → помехи 100 %, субтитр, через 5 с возврат в зону |
| Дебриф | «3 / 3», 175 очков, `progress.json` записан, «Тренировка» помечена выполненной |
| Возврат в бункер | игрок сидит, ОС и меню миссий открыты, автовыбор «БТР и РСЗО» |
| Выход в меню | бункер → пауза → «Выйти в главное меню» → `MainMenu`, синглтоны по 1 |
| Консоль | **0 ошибок и 0 предупреждений проекта** (внешний `Color primaries` остаётся) |

### 11.3 Известные ограничения

* Быстрый повторный клик по «Играть» **во время** экрана загрузки `MainMenu` может «съесть» загрузку (`SceneLoader` игнорирует повторный вызов, FSM остаётся в `Loading`); повторный клик восстанавливает переход. UI-загрузка блокирует клики, поэтому в обычной игре сценарий маловероятен.
* `CrashPanel` в обучении больше не показывается — он остался рабочей панелью для миссий без `TrainingManager` (`FirstMission(Forest)` его не вызывает).
* `LiberationSans SDF - Fallback.asset` после прогонов откатан через `git checkout` (все нужные глифы есть в основном `LiberationSans SDF`).

### 11.4 Клики мышью в панелях `PreparingDemo` (22.11.2026)

Симптом: `Esc` открывал/закрывал паузу, но кнопки `PausePanel`, `CrashPanel` и `DebriefPanel` не реагировали на мышь (в `MainMenu` и `Bunker(main)` всё работало).

| Что | Причина | Исправление | Файлы |
|---|---|---|---|
| Мышь не нажимает кнопки панелей | Панель отпускала курсор (`CursorLockMode.None`), `DroneFlightController.Update()` (строки 113‑119, выполняется и при `timeScale = 0`) по первому ЛКМ захватывал его, а `InputSystemUIInputModule` при `Locked` уводил UI‑указатель в `(-1,-1)` (`InputSystemUIInputModule.cs:428`) — рейкаст не попадал ни в один `Graphic` | Панели миссии держат `CursorLockMode.Confined` (не `None` — дрон не захватывает; не `Locked` — указатель жив). `MissionUIManager.LateUpdate()` при `IsModalOpen` удерживает `Confined` + `visible` | `MissionUIManager.cs`, `DebriefController.cs` |
| «Спящий» перехватчик лучей | `ScreenFader` лежит выше панелей, его `Image`/`FadeText` имели `raycastTarget = true`, а `FadeOut()` включает `blocksRaycasts` на время перехода главы | `TrainingPanelsBuilder.HardenClickThrough()`: у фейдера `raycastTarget = false` у всех `Graphic`, `blocksRaycasts = false`, `siblingIndex = 1`; `SettingsPanel` — последний; в панелях `raycastTarget` только у `Image` кнопок и корневого скрима; `LogError` при отсутствии `GraphicRaycaster`/`EventSystem`/`InputSystemUIInputModule` | `TrainingPanelsBuilder.cs`, `PreparingDemo.unity` |

Физика дрона (`DroneFlightController`, `DroneMotors`, PID, `DroneCollision`) не менялась; `MainMenu` и `Bunker(main)` не затрагивались.

Проверка (Play Mode, 22.11.2026):

| Сценарий | Результат |
|---|---|
| Прямой старт `PreparingDemo` → `Esc` | `FSM = Paused`, `timeScale = 0`, `Cursor.lockState = Confined`, `visible = true`, `IsModalOpen = true` |
| `RaycastAll` по кнопкам паузы | верхний хит — `continue` / `settings` / `exit`, обработчик клика — сама кнопка |
| ЛКМ при открытой панели | курсор остаётся `Confined`, указатель UI не `(-1,-1)` (замер: `pos ≈ (971, 486)`, `raycast = exit`) |
| Имитация захвата курсора дроном (`lockState = None`) | `LateUpdate` возвращает `Confined` + `visible` |
| «Продолжить» | `Gameplay`, `timeScale = 1`, `Locked` + `visible = false`, дрон управляется (DFC `enabled = true`) |
| «Настройки» | `Confined`; верхний хит — `CloseButton`; `Esc` закрывает только настройки, второй `Esc` снимает паузу |
| `CrashPanel` | `Confined`; верхние хиты `return` / `exit` |
| `DebriefPanel` | `Confined`; верхние хиты `RetryButton` / `ReturnButton` / `MainMenuButton`; клик «Вернуться в бункер» → `Loading` → `Bunker(main)` |
| Запуск `PreparingDemo` из `Bunker(main)` | `EventSystem = 1`, `Canvas = 1`, `MissionContext = training_mission`; пауза/клики работают идентично |
| Консоль | 0 ошибок; `git status` — только `MissionUIManager.cs`, `DebriefController.cs`, `TrainingPanelsBuilder.cs`, `PreparingDemo.unity` (+ `Docs/`) |

Примечание: при автовыборе в бункере «Тренировка» уже помечена выполненной, поэтому первым выбирается `mission_1` (`FirstMission(Forest)`). Для проверки путь из бункера запускался явно на `training_mission` (тот же код, что у кнопки «ЗАПУСТИТЬ»); запрещённая сцена не изменялась.

---

## 12. Летающий огонь и дубли VFX в `PreparingDemo` (22.11.2026)

**Симптом:** на 3-м этапе обучения (`Прогресс: 1 / 3`) справа от танка у стены ангара в воздухе висела горизонтальная полоса огня.

### 12.1 Причина

| Что | Детали |
|---|---|
| Источник огня | `WildFire(Clone)` от уничтожения макета 1-й главы `Env_Chapter1/potujnojet` |
| Почему в воздухе | макет стоит на `(-50, 5, -100)`, `WildFire` спавнится в точке попадания (`y ≈ 5.5`) |
| Почему не исчезает | `WildFire.prefab` — 3 системы с `loop = true` и `StopAction = None`; `Instantiate` в `VehicleHealth.DestroyVehicle()` без родителя и без `Destroy` |
| Почему пережил смену главы | `TrainingManager.CleanupChapter()` чистит только `ParticleSystem` внутри `envChapter1/2/3`, а клон висит в корне сцены |
| Где виден | в главе 3 спавн `Chapter3_spawn` смотрит на танк: клон оказывается в 35.5 м справа (`+34` по X), на 5.5 м над полом |
| Дубли модулей | у всех трёх `VehicleModule` `destroyedVFX` и `smokeVFX` указывали на один `VFX_Fire_01_Medium_Smoke` → **2 клона × 11 систем** на каждый уничтоженный модуль, оба вечные |

### 12.2 Исправление

| Файл | Изменение |
|---|---|
| `PreparingDemo.unity` | `potujnojet.explosionVFX`: `WildFire` → `BigExplosion`; у `Object_3/Object_12/Object_17` (Optics/Tracks/Engine) `smokeVFX` → `None`; `FrontWall.dustFx`: `dust` → `SmallExplosion` |
| `VehicleModule.cs` | новое поле `destroyedVfxLifetime`; `SpawnEffect()` c `Destroy(fx, lifetime)` при `> 0`; второй клон не создаётся, если `smokeVFX == destroyedVFX`; фолбэк позиции — `GetModuleCenter()` (`Collider.bounds.center` → `Renderer.bounds.center` → `transform.position`) |
| `VehicleHealth.cs` | новое поле `explosionVfxLifetime`; `ResolveLoopingVfxLifetime()` — авто-время жизни (`Clamp(duration + startLifetime, 5…60 c)`) для префабов с `loop = true` |
| `TrainingManager.cs` | `DestroyOrphanRootVfx()` вызывается в `TransitionToChapter` после `CleanupChapter`; удаляет только корневые `*(Clone)` с `ParticleSystem` |

Ассеты `WildFire.prefab` и `VFX_Fire_01_Medium_Smoke.prefab` **не менялись** (используются в `FirstMission(Forest)`); `DustExplosion.prefab` не выбран для стены, т.к. все его 5 систем `loop = true`.

### 12.3 Проверка (Play Mode, `PreparingDemo`)

| Сценарий | Результат |
|---|---|
| Уничтожение макета 1-й главы | создан только `BigExplosion(Clone)` в `(-50, 5.5, -96)`; `WildFire`-систем в сцене **0** |
| Через ~2 с | `BigExplosion(Clone)` удалился сам (`StopAction = Destroy`) — корневых PS-объектов 0 |
| Переход в главу 3 (`TransitionToChapter`) | `Env_Chapter1/2 = inactive`, `Env_Chapter3 = active`, `step = Chapter3_Start` |
| Уничтожение 1 модуля (Tracks) | `Прогресс: 1 / 3`; ровно **1** клон `VFX_Fire_01_Medium_Smoke` (11 систем, 129 частиц) в точке удара `(-78.5, 2.2, -104)` |
| Старый огонь у стены | огневых рендереров в радиусе 20 м от `(-50, 5.5, -96)` — **0**; на скриншоте с `Chapter3_spawn` огня справа от танка нет |
| Искусственный бесхозный `WildFire(Clone)` + вызов `DestroyOrphanRootVfx()` | клон удалён; дочерние эффекты и `Canvas` не затронуты |
| Повторный переход главы | клон модуля очищен, корневых PS-объектов **0** |
| Консоль Unity | **0 ошибок** |

---

## 13. Ветка `bunker/story`: реквизит бункера (25.11.2026)

Задача: заменить три устаревших пропса в `Bunker(main)` новыми моделями из «лайков» Sketchfab, сохранив места установки, и привести к новым габаритам простые `BoxCollider`.

### 13.1 Что сделано

| Шаг | Результат |
|---|---|
| Получение моделей | `python Tools/sketchfab_fetch.py likes --limit 40 --downloadable` → 3 лайкнутые модели (все `CC Attribution`, все с `.glb`) |
| Скачивание | `python Tools/sketchfab_fetch.py download <uid> --out Assets/Models/Props/Bunker` (папка вне `_Staging`) |
| Старые ассеты | Удалены 6 файлов: `Bed_-_Low_Poly_Medieval_CC0_*.glb`, `Telephone_*.glb`, `The_Marconi_radio_set_*.glb` и их `.meta` |
| Старые объекты сцены | `Prop_MilitaryBed`, `Prop_FieldTelephone`, `Prop_RadioReceiver` удалены из `BunkerStoryProps` (вместе с детьми и коллайдерами) |
| Новые объекты | `Prop_MilitaryBed` (Asylum Bed), `Prop_WalkieTalkie` (Military Radio Transceiver), `Prop_RadioReceiver` (Citizen Radio) — прямые дети `BunkerStoryProps`, без скриптов |
| Коллайдеры | По одному `BoxCollider` на корне каждого объекта; `center`/`size` в локальных координатах подобраны так, что мировой AABB коллайдера **точно** совпадает с AABB рендереров. `MeshCollider` и дочерних коллайдеров нет |
| Сцена | `Assets/Scenes/Bunker(main).unity` сохранена, консоль Unity — **0 ошибок** |

Лицензии, UID и авторы — в `Docs/CREDITS.md`.

### 13.2 Итоговые параметры в сцене

| Объект | Позиция (AABB center) | Поворот (local) | Масштаб | Габариты AABB, м | `BoxCollider`, world |
|---|---|---|---|---|---|
| `Prop_MilitaryBed` | `(-1.650, -1.035, -3.520)` | `(270, 0, 0)` | `(0.082, 0.1061, 0.1061)` | `1.090 × 1.098 × 2.051` | `1.090 × 1.098 × 2.051` |
| `Prop_WalkieTalkie` | `(2.632, -0.121, 0.791)` | `(270, 270, 0)` | `0.0264` | `0.053 × 0.300 × 0.083` | `0.053 × 0.300 × 0.083` |
| `Prop_RadioReceiver` | `(2.947, -0.376, 3.617)` | `(270, 270, 0)` | `0.713` | `0.236 × 0.232 × 0.380` | `0.236 × 0.232 × 0.380` |

Ориентация и привязка (замеры рейкастами `HandleUtility.IntersectRayMesh` по мешам `Bunker07Anim`):

| Объект | Ориентация | Привязка |
|---|---|---|
| Кровать | ножками вниз, изголовье у южной стены, длина вдоль Z | низ ножек `y = -1.5844` = визуальный пол; стена `x = -2.200` (зазор 4.8 мм), стена `z = -4.550` (4.5 мм) |
| Рация | антенна вверх, лицевая панель (динамик/кнопки) в комнату (`-X`) | задняя стенка `max.x = 2.658` = плоскость панели шкафа `ControlPanel` (зазор 0) |
| Радио | передняя панель с верньером к оператору (`-X`), верх — вверх | низ `y = -0.492` при столешнице `y = -0.497` (зазор 5 мм); задняя стенка `x = 3.0656` вплотную к панели индикаторов |

Мониторы (`BigScreenAnim02`, `AVGScreenAnim04`) не перекрываются: радио занимает `z = 3.427…3.807`, мониторы заканчиваются на `z ≈ 3.40`. Кровать не пересекает стены/пол; рация не утоплена в шкаф и не пересекает кабели.

### 13.3 Проверка

* Рендеры временной камерой: кровать (крупно, ножки/пол, вид от первого лица), рация (фронт, профиль, вид от первого лица), радио (крупно, вид от первого лица, профиль) — ориентация, материалы (`Shader Graphs/glTF-pbrMetallicRoughness`) и текстуры корректны, левитации и пересечений не видно.
* Численно: мировой AABB `BoxCollider` каждого объекта совпадает с AABB рендереров до 4-го знака; `Collider` в детях — ровно 1 (`BoxCollider`).
* Временные скриншоты (`Temp/UnityShots/`) удалены; консоль Unity — 0 записей; сцена сохранена.

### 13.4 Известные нюансы

* На столешнице под `Prop_RadioReceiver` остаются декоративные предметы интерьера `Cup`/`Cup5` (статика `Bunker07Anim`, без коллайдеров). Их объём попадает внутрь AABB радиоприёмника — так же, как у старой модели Marconi; визуально они полностью скрыты корпусом. Убирать/двигать их в этой задаче было нельзя (вне границ правки).
* Модели `Asylum Bed` и `Citizen Radio` используют встроенные материалы GLB (`Shader Graphs/glTF-pbrMetallicRoughness`), отдельных `.mat`-ассетов в проекте не создавалось.
* Кровать подогнана неравномерным масштабом (`0.082 × 0.1061 × 0.1061`): исходная модель шире «реальных» `0.9–1.1 м`, поэтому ширина сжата сильнее длины. Пропорции при этом остаются читаемыми (2.05 × 1.09 м).

---

## 14. Ветка `bunker/story`: сюжетная интерактивность (25.11.2026)

Задача: базовая сюжетная интерактивность в `Bunker(main)` — спавн у кровати, сон со сменой суток, стартовые субтитры и звонок рации, брифинг командира, радиоприёмник с переключением волн и `AudioMixer`.

### 14.1 Что сделано

| Область | Результат |
|---|---|
| Спавн | `Player.position = (-0.55, -1.60, -3.40)`, `rotation.y = 10°` — у кровати, лицом в комнату; точка проверена `OverlapCapsule` (пересечение только с `COL_Floor`) |
| Слой | `Prop_MilitaryBed`, `Prop_WalkieTalkie`, `Prop_RadioReceiver` переведены на слой **`Interactable` (7)** — детектор игрока ищет только его (`interactableLayer = 128`) |
| Кровать | `BunkerBedInteractable`: `E — Спать` → блокировка `PlayerController`/`PlayerInteractionDetector` → `ScreenFader` («Проходят сутки...») → `AdvanceDay()` → плавный возврат → субтитр «День N.» |
| Рация | `BunkerWalkieTalkieEvent`: первая реплика героя → звонок + пульсирующий `Point Light` → `E — Взять рацию` → модель на `WalkieTalkieHandAnchor` → реплика командира → `OnCommanderBriefingFinished` → звонок/свет off, возврат на стену |
| Радио | `BunkerRadioController`: `E` — вкл/выкл с фейдом и подсветкой шкалы; `R`/колесо — волна по кругу со щелчком; пустой `tracks` → процедурный шум |
| Субтитры | `BunkerStorySubtitles` + `StorySubtitles` (плашка, красный спикер, `Outline`); очередь реплик, опциональная озвучка в шине `Voice` |
| Затемнение | `StoryFade` с существующим `ScreenFader` (unscaled-время), последний сиблинг `InteractionCanvas` |
| Прогресс | `BunkerStoryProgress` на объекте `BunkerStory`: `CurrentDay`, `IntroSeen`, `BriefingDone`, `OnDayPassed(int)`; **`persistProgress = false` по умолчанию** |
| Аудио | Группа `RadioMusic` + `RadioVolume` в `Resources/Audio/MainMixer.mixer`; `AudioBus.Radio`; радио следует громкости музыки (и `duckOnMenus`) |
| Заглушки | `BunkerProceduralAudio`: вызов рации, эфирный шум, щелчок — если `AudioClip` не назначены |

### 14.2 Тестирование без сохранения прогресса

`BunkerStoryProgress.persistProgress` по умолчанию **выключен**:

* прогресс живёт только в полях компонента (сессия), `PlayerPrefs` не пишется;
* в `Awake()` удаляются ключи `BunkerStory.Day`, `BunkerStory.IntroSeen`, `BunkerStory.BriefingDone` (если были);
* каждый вход в `Bunker(main)` — «как в первый раз»: `CurrentDay = 1`, `IntroSeen = false`, `BriefingDone = false`, стартовая реплика и звонок повторяются;
* сон в текущей сессии увеличивает день (`День 2.` и т.д.);
* включение галочки переводит класс на `PlayerPrefs` (запись в `AdvanceDay`/`MarkIntroSeen`/`MarkBriefingDone`);
* `ResetStoryProgress()` (контекстное меню компонента) сбрасывает поля и чистит ключи.

### 14.3 Проверка (Play Mode, `Bunker(main)`, 25.11.2026)

| Сценарий | Результат |
|---|---|
| Запуск сцены | `fsm = Gameplay`, `timeScale = 1`, `Player` в `(-0.550, -1.612, -3.400)` (осел на пол), `ReturnedFromMission = false` — спавн не перезаписан |
| Стартовая реплика | `StorySubtitles.alpha = 1`, `speaker = «Персонаж»`, текст «Так, я в бункере. Что я буду делать?»; после завершения — `alpha = 0`, `IntroSeen = true` |
| Звонок рации | `IsRinging = true`, `AudioSource.isPlaying = true`, клип `Bunker_WalkieRing` (процедурный), `GlowLight.intensity ≈ 0.61` (пульсация) |
| Взятие рации | рация → `Main Camera/WalkieTalkieHandAnchor` (`localPos 0.200,-0.160,0.340`), коллайдер выключен, звонок и свет off, субтитр командира |
| Завершение брифинга | `BriefingDone = true`, модель вернулась в `BunkerStoryProps` с исходными `localPos (2.804,-0.492,1.097)` и `scale 0.0264`, коллайдер включён, повторное взаимодействие недоступно |
| Сон | затемнение с текстом «Проходят сутки...», `PlayerController`/детектор выключены на время перехода и включены обратно, `CurrentDay = 2`, субтитр «День 2.» |
| Радио | `E` → `isOn = true`, процедурный `Bunker_RadioStatic`, `DialLight` включён; `R`/колесо → щелчок в шине `SFX`; повторный `E` → `isOn = false`, свет off, плавное затухание |
| Микшер | `FindMatchingGroups("RadioMusic") = 1`, Exposed Parameters = 8 (добавлен `RadioVolume`), `RadioSpeaker` в группе `RadioMusic`, `RingAudio`/`SwitchClick` — `SFX` |
| Консоль Unity | **0 ошибок и 0 предупреждений** |

### 14.4 Известные ограничения

* В бункере нет `Volume`-профиля с Bloom, поэтому «свечение» рации — это пульсирующий `Point Light` (+ эмиссия на инстансе материала). Эффект читается, но без «ореола» bloom.
* Эмиссия зависит от шейдера GLB (`Shader Graphs/glTF-pbrMetallicRoughness`): меняются свойства `emissiveFactor`/`_EmissionColor` у рантайм-инстанса; если конкретная модель не реагирует — визуальную индикацию даёт свет.
* Текст подсказки радио компактный (`E — Вкл/Выкл · R/колесо — волна 1/3`) из-за `InteractionHint` 560×40 со шрифтом 35 и `NoWrap`; длинный вариант из ТЗ в этот rect не влезает.
* Отдельный `BunkerAudioMixer.mixer` не создавался: мастер-громкость применяется только параметром `MasterVolume` в `MainMixer`, а `AudioListener.volume` принудительно = 1 — отдельный микшер не реагировал бы на общий ползунок. Группа `RadioMusic` добавлена в существующий `MainMixer` (бэкап правки: `Temp/MainMixer.backup.mixer`).
* Если в `tracks` ещё нет клипов, «станция» одна — процедурный шум; переключение волны при этом меняет только щелчок (список пуст).

## 15. Ветка `bunker/story`: игровое время, HUD часов и перемотка во сне (25.11.2026)

Задача: системное время в `Bunker(main)` (старт `06:00`, `1 реальная секунда = 1 игровая минута`), часы в HUD и перемотка времени на чёрном экране во время сна на `Prop_MilitaryBed` — ровно до `06:00` следующего дня.

### 15.1 Что сделано

| Область | Результат |
|---|---|
| `BunkerTimeManager` | Новый скрипт на объекте `BunkerStory` рядом с `BunkerStoryProgress`: старт `06:00`, тик `Time.deltaTime × minutesPerRealSecond`, `IsSleeping` отключает автотик на время сна. Монотонные `absoluteMinutes` + индекс утра дают ровно один `AdvanceDay()` на переход через `06:00` (в том числе если игрок не спал, а дождался утра) |
| API | Свойства `CurrentHour`, `CurrentMinute`, `TotalMinutesFromMidnight`, `FormattedTime`, `IsSleeping`; методы `SetTime`, `AddMinutes` (переход `23:59 → 00:00`), `GetMinutesUntilMorning` (`06:30 → 1410`, `02:15 → 225`, ровно `06:00 → 1440`), `SetSleeping`; события `OnMinuteChanged(hour, minute)`, `OnHourChanged(hour)` |
| HUD | `InteractionCanvas/StoryClockHUD` (скрипт `BunkerClockHUD`): плашка 360×72 в левом верхнем углу (`32, −28`), акцент `#DB143D` 4 px, разделитель `(1,1,1,0.16)`, белый TMP 22 с `Outline`; текст `ДЕНЬ N  \|  HH:mm`; все графики `raycastTarget = false`; первый сиблинг канваса — `ComputerOS`/`PausePanel` перекрывают часы |
| `ScreenFader` | `SetMessage(string)` — обновление текста на затемнённом экране без перезапуска корутины; `FadeOut(message, holdOverride)` — собственная пауза после полного затемнения (кровать передаёт `0.25 с`), старые вызовы `FadeOut(message)` работают как раньше |
| Сон | `BunkerBedInteractable`: `E — Спать` → `SetSleeping(true)` + блокировка `PlayerController`/`PlayerInteractionDetector` → `FadeOut` → прокрутка `sleepTimelapseDuration = 3 с` на `Time.unscaledDeltaTime` с smoothstep (`t²(3−2t)`) → ровно `06:00`, `AdvanceDay()`, подпись `День N — 06:00` (`0.4 с`) → `FadeIn`, управление возвращается, субтитр «День N.» |
| Сборка UI | Editor-билдер `Assets/Scripts/Editor/BunkerClockHudBuilder.cs`, меню `Tools ▸ DroneSimulator ▸ UI ▸ Build Bunker Clock HUD (Bunker)`: идемпотентно собирает виджет и привязывает `BunkerTimeManager` к `BunkerStory` и кровати |

### 15.2 Параметры в Inspector

| Компонент | Поле | Значение |
|---|---|---|
| `BunkerStory/BunkerTimeManager` | `startHour` / `startMinute` | `6` / `0` |
| | `minutesPerRealSecond` | `1` |
| | `morningHour` / `advanceDayAtMorning` | `6` / `true` |
| `Prop_MilitaryBed/BunkerBedInteractable` | `sleepTimelapseDuration` | `3` |
| | `blackPauseSeconds` / `morningHoldSeconds` | `0.25` / `0.4` |
| | `sleepMessageFormat` / `morningMessageFormat` | `Сон...\n{0}` / `День {0} — 06:00` |
| `InteractionCanvas/StoryClockHUD/BunkerClockHUD` | `dayTimeFormat` | `ДЕНЬ {0}  \|  {1}` |
| `StoryFade/ScreenFader` | `fadeSpeed` / `holdSeconds` | `1.5` / `1.2` (для сна используется `holdOverride`) |

### 15.3 Проверка (Play Mode, `Bunker(main)`, 25.11.2026)

| Сценарий | Результат |
|---|---|
| Старт сцены | `time = 06:00`, `CurrentDay = 1`, HUD `ДЕНЬ 1  \|  06:00` |
| `GetMinutesUntilMorning(6)` | `06:00 → 1440`, `06:30 → 1410`, `02:15 → 225` |
| Полночь | `23:59 + 1 мин → 00:00` |
| Естественное утро | `05:59 + 1 мин → 06:00`, `CurrentDay 1 → 2`, HUD `ДЕНЬ 2  \|  06:00` (смена дня ровно одна) |
| Сон с `06:30` | после `Interact`: `IsSleeping = true`, `PlayerController.enabled = false`; через ~6 с: `06:00`, `CurrentDay = 2`, `IsSleeping = false`, `PlayerController.enabled = true`, HUD `ДЕНЬ 2  \|  06:00`, последний текст фейдера `День 2 — 06:00`, `CanvasGroup.alpha = 0` |
| Консоль Unity | **0 ошибок** (после компиляции и после Play-прогона) |

### 15.4 Известные нюансы

* Время живёт только в сессии: `persistProgress = false` у `BunkerStoryProgress` и `ResetToStartTime()` в `Awake()` у `BunkerTimeManager` дают `День 1, 06:00` при каждом входе в бункер, в `PlayerPrefs` ничего не пишется.
* Перемотка сна ставит время через `SetTime`, а не `AddMinutes`: поэтому автопереход через `06:00` внутри `BunkerTimeManager` подавлен (`IsSleeping`), а `AdvanceDay()` вызывает кровать — ровно один раз за сон.
* Пока открыт `ComputerOS`, пауза или настройки (`BunkerModalStack`, `timeScale = 0`), время стоит: обычный тик идёт по `Time.deltaTime`, а перемотка сна — по `Time.unscaledDeltaTime`.
* `Assets/Scripts/UI/ScreenFader.cs` до правки содержал повреждённые кириллические `[Header]` (U+FFFD); файл перезаписан в UTF-8 без смены пути, GUID и ссылка `StoryFade` из сцены сохранены.

---

## 16. Ветка `bunker/story`: исправление субтитров и рука от первого лица (25.11.2026)

Задача: субтитры должны реально отображаться при старте и при взятии рации, обновились реплики героя/командира, а взятие `Prop_WalkieTalkie` сопровождается процедурной анимацией правой руки от первого лица.

### 16.1 Причина пропажи субтитров

`InteractionCanvas/StorySubtitles` имел `anchorMin/Max = (0.5, 0)`, `pivot = (0.5, 0)` и `anchoredPosition.y = −365`. При таком пивоте это означает «нижняя кромка на 365 px ниже нижнего края канваса»: плашка целиком уходила за экран (верх на −233 px). Очередь реплик, `CanvasGroup`, привязки `speakerText`/`lineText` и корутина показа работали — `alpha` доходил до 1, поэтому прежняя проверка (§14.3) считала баг отсутствующим: контролировалось только значение `alpha`, а не положение rect.

### 16.2 Что изменено

| Область | Результат |
|---|---|
| Раскладка | `anchoredPosition (0, 64)` при `pivot (0.5, 0)` и `sizeDelta (1120, 132)`: плашка занимает 64…196 px от низа, стоит над `SittingHint` (12…48 px) и не перекрывает центр |
| Страховка | `BunkerStorySubtitles.EnsureOnScreenLayout()` в `Start()`: если bounds плашки вышли за канвас, она возвращается к `defaultBottomOffset = 64` (запись в консоль) |
| Реплики | `firstRunLine` = `Персонаж / «Я в бункере, что мне делать?» / 4 с`; `briefingLine` = `Командир / «Ну что, салага, готов к службе?» / 5 с` — и дефолты в коде, и сериализованные значения в сцене |
| Рука | `Main Camera/FirstPersonRightArm`: `Cuff`, `Forearm`, `Palm`, `Finger_Index/Middle/Ring`, `Thumb`, `FillLight` (Point 0.6 / 0.9 м, без теней). Слой `Default`, материал `Assets/Materials/BunkerHand_Tactical.mat` (URP/Lit), меши без теней и без коллайдеров |
| Анкер | `WalkieTalkieHandAnchor` перенесён внутрь ладони (`localPos 0.015, 0.030, 0.395`); рация крепится с `handLocalEuler (270, 180, 0)`, `handScaleMultiplier 0.7` и выравниванием центра `Renderer.bounds` по точке хвата |
| Анимация | 4 фазы в `BunkerWalkieTalkieEvent`: подъём/потягивание (`reachDuration 0.3 с`) → захват и телепорт рации (звонок и мигание off) → поза удержания (`holdBlendDuration 0.22 с`) под реплику командира → опускание (`lowerDuration 0.3 с`) и возврат модели на стену. Всё на unscaled-времени |
| Сборка | Editor-билдер `Assets/Scripts/Editor/BunkerFirstPersonArmBuilder.cs`, меню `Tools ▸ DroneSimulator ▸ Bunker ▸ Build First Person Right Arm`: идемпотентно собирает руку и материал, переносит анкер, привязывает позы/реплики и правит плашку субтитров, затем сохраняет сцену |

> **Примечание (25.11.2026, позже).** Строки «Рука», «Анкер», «Анимация» и часть «Сборки» описывают **примитивную** руку; она удалена — viewmodel заменён Mixamo-моделью, поля `BunkerWalkieTalkieEvent` переписаны под `Animator`, материал `BunkerHand_Tactical.mat` больше не используется. Актуальное состояние — §17. Плашка субтитров, тексты реплик и логика звонка/брифинга не менялись.

### 16.3 Параметры в Inspector

| Компонент | Поле | Значение |
|---|---|---|
| `Prop_WalkieTalkie/BunkerWalkieTalkieEvent` | `armRoot` | `Main Camera/FirstPersonRightArm` |
| | `handAnchor` | `FirstPersonRightArm/WalkieTalkieHandAnchor` |
| | `armRestPosition` / `armRestEuler` | `(0.30, −0.55, 0.06)` / `(−60, 0, 0)` |
| | `armReachPosition` / `armReachEuler` | `(0.10, −0.18, 0.05)` / `(−10, −8, 0)` |
| | `armHoldPosition` / `armHoldEuler` | `(0.24, −0.19, 0.02)` / `(−14, −16, 6)` |
| | `reachDuration` / `holdBlendDuration` / `lowerDuration` | `0.3` / `0.22` / `0.3` |
| | `handScaleMultiplier` / `handLocalEuler` | `0.7` / `(270, 180, 0)` |
| | `alignBoundsToGrip` / `gripLocalOffset` | `true` / `(0, 0, 0)` |
| `InteractionCanvas/StorySubtitles` | RectTransform | `pivot (0.5, 0)`, `anchoredPosition (0, 64)`, `size (1120, 132)` |
| | `BunkerStorySubtitles.defaultBottomOffset` | `64` |

### 16.4 Проверка (Play Mode, `Bunker(main)`, 25.11.2026)

| Сценарий | Результат |
|---|---|
| Старт | `StorySubtitles.activeInHierarchy = true`, `alpha = 1.00`, спикер «Персонаж», текст «Я в бункере, что мне делать?», плашка 64…196 px от низа, рука выключена |
| Взятие рации | `armActive = true`, `armPos (0.24, −0.19, 0.02)`, `Prop_WalkieTalkie.parent = WalkieTalkieHandAnchor`, `scale 0.0185`; bounds рации во вьюпорте `x 0.59…0.72`, `y 0.14…0.59`; кисть `(0.68, 0.28)` — над плашкой; субтитр командира `alpha = 1.00` |
| Завершение | через 6.1 с: рука выключена, рация в `BunkerStoryProps` с `localPos (2.80, −0.49, 1.10)` и `scale 0.0264`, `BriefingDone = true`, субтитры `alpha = 0` |
| Консоль Unity | **0 ошибок и 0 предупреждений** (после компиляции и после Play-прогона) |

### 16.5 Известные нюансы

* Рука рендерится основной камерой (отдельная viewmodel-камера не вводилась): вплотную к стене возможен визуальный клиппинг геометрии. Поза подобрана близко к камере (~0.35 м) и рассчитана численно: кисть `(0.68, 0.28)`, низ рации `y ≈ 0.14` — ниже верха плашки, поэтому нижние ~45 px рации могут попадать за полупрозрачную подложку субтитров.
* Лайтпроб в сцене нет, ambient слишком тусклый для динамической геометрии — поэтому у руки свой `FillLight` (Point, 0.6, 0.9 м, без теней). Он слегка подсвечивает и ближайшую стену.
* Поза в руке и кадрирование настраиваются без кода: `armHoldPosition/Euler`, `armReachPosition/Euler`, `handScaleMultiplier`, `gripLocalOffset`; повторный запуск билдера перезапишет позы значениями из его констант.
* Прогресс по-прежнему не сохраняется (`persistProgress = false`): каждый вход в бункер — реплика героя, звонок и брифинг заново.








---

## 17. Mixamo-рука вместо примитивов (25.11.2026)

Задача: убрать временную руку из капсул, показать в первом лице настоящую руку персонажа, обрезать Mixamo-анимации под сюжет рации и привязать `Prop_WalkieTalkie` к кости правой кисти.

> **Заменено 26.11.2026 (см. §18):** отдельная рука на камере удалена, рацию держит родная правая рука `Player/Visual/SWAT` через `AvatarMask` `RightArmOnly.mask` и слой `WalkieArmLayer` в `PlayerAnimator.controller`.

### 17.1 Что нашлось в `Assets/Models/Player/`

| Файл | Содержимое | Импорт до правки |
|---|---|---|
| `Swat.fbx` (5.6 МБ) | **Меш + скин + аватар**: `Soldier_body` (7 518 верт., 1 сабмеш, 51 `bindpose`), `Soldier_head` (5 068 верт.), `SwatAvatar` (humanoid, valid), скелет `mixamorig:*` (73 трансформа), материалы `Materials/Soldier_body1.mat` / `Soldier_head6.mat` | `Humanoid`, `CreateFromThisModel`, материалы уже `Universal Render Pipeline/Lit` с `_BaseMap`/`_BumpMap` (переизвлекать не пришлось — «розового» нет) |
| `Animations/Button Pushing.fbx` (388 КБ) | **Только скелет** (70 трансформов, 0 SMR), клип `mixamo.com` — 1.20 с / 30 fps / 36 кадров | `Generic`, `NoAvatar` |
| `Animations/Texting.fbx` (1.7 МБ) | **Только скелет**, клип `mixamo.com` — 18.53 с / 30 fps / 556 кадров | `Generic`, `NoAvatar` |

Замеры траектории `mixamorig:RightHand` (сэмплирование клипа на скелете FBX, координаты от корня модели): в `Button Pushing` кисть висит у бедра (`y 0.93, z 0.02`) и поднимается вперёд до **кадра 34 — максимум выноса `z = 0.268` (`y = 1.160`)**; f33 `0.267`, f35…36 уже откат. В `Texting` рука поднимается до f28 и с **f29 застывает в позе удержания перед собой `(0.098, 1.168, 0.204)`**; дальше до f520 идёт только «печатание» пальцами (скорость кисти 0.01–0.11 м/с).

### 17.2 Что сделано

| Область | Реализация |
|---|---|
| Клипы | `Button Pushing.fbx` → **`WalkieReach`**, кадры **0…34** (1.133 с), `loopTime = false`; `Texting.fbx` → **`WalkieHold`**, кадры **29…30** (0.033 с), `loopTime = true` — двухкадровый луп держит позу без дёрганья пальцев. Оба FBX переведены в `Humanoid` + `avatarSetup = CopyFromOther` с `sourceAvatar = SwatAvatar`, обрезка — через `clipAnimations` (`ModelImporter`) |
| Меш руки | `Assets/Models/Player/PlayerRightArm.asset` — из `Soldier_body` оставлены только треугольники правой руки (сумма весов по `RightArm`, `RightForeArm`, `RightHand`, `RightHand*` ≥ 0.5). Плечевой сустав (`RightShoulder`, вес ≥ 0.10) и верхняя треть бицепса (`RightArm` при `t < 0.34` вдоль кости плечо → локоть; головки костей берутся из `bindposes`) вырезаны, треугольники продублированы с обратной намоткой (двусторонний меш). Вершины, веса и `bindposes` не менялись → **1 636 «лицевых» треугольников (3 272 в ассете)**, работает на штатном скелете. Голова, торс, левая рука и ноги не рендерятся вообще (не «прячутся» — их нет в меше) |
| Контроллер | `Assets/Animations/Player/PlayerArmViewmodel.controller`: `Idle` (без клипа), `WalkieReach`, `WalkieHold`; переключение кодом, переходы не нужны |
| Сцена | `Main Camera/FirstPersonPlayerArm` — инстанс `Swat.fbx`: удалён объект с `Soldier_head`, `Soldier_body` получил `PlayerRightArm.asset` и `Soldier_body1.mat`, тени off, слой `Default`, `Animator` (`SwatAvatar`, `applyRootMotion = false`, `AlwaysAnimate`), корень выключен; `localPos (0.14, −1.30, 0.24)`, `localEuler (−2, 8, 0)`. Старый `FirstPersonRightArm` (капсулы/кубы/пальцы) удалён |
| Анкер | `WalkieTalkieHandAnchor` — дочерний объект кости `mixamorig:RightHand`, `localPos (0.004, 0.085, 0.038)` — карман ладони между её поверхностью (`z ≈ 0.023`) и согнутыми пальцами (`z ≈ 0.045`), `rotation/scale` = identity. Посадка корпуса в ладонь — `gripLocalOffset (−0.026599, 0.009152, 0.046776)` (середина корпуса, а не центр полного AABB) |
| Скрипт | `BunkerWalkieTalkieEvent` работает через `Animator`: `Play(WalkieReach, 0, 0)` + `Update(0)` (рендерер гаснет на кадр, чтобы не мелькнула T-поза) → в конце клипа `AttachToHand()` → `CrossFadeInFixedTime(WalkieHold, 0.15f)` → реплика командира → ручная прокрутка клипа назад → `ReturnToWall()` + `SetArmVisible(false)`. В `LateUpdate`, пока рация в руке, каждый кадр: `AlignUprightToCamera()` → `AlignBoundsToGrip()` (пронация предплечья выключена, `forearmRollAngle = 0`) |
| Билдеры | `PlayerArmAssetBuilder` (меню `Tools ▸ DroneSimulator ▸ Bunker ▸ Build Player Arm Assets`): импорт клипов, меш, контроллер. `BunkerFirstPersonArmBuilder` (меню `… ▸ Build First Person Right Arm`): рука в сцене, анкер, `FillLight`, привязка полей, плашка субтитров, сохранение сцены. Оба идемпотентны, GUID ассетов сохраняются |


### 17.3 Параметры в Inspector (`Prop_WalkieTalkie/BunkerWalkieTalkieEvent`)

| Поле | Значение | Зачем |
|---|---|---|
| `armRoot` / `armAnimator` / `armRenderer` | `Main Camera/FirstPersonPlayerArm` / его `Animator` / `Soldier_body` | Корень viewmodel, клипы и гейт первого кадра |
| `reachStateName` / `holdStateName` | `WalkieReach` / `WalkieHold` | Имена состояний контроллера |
| `reachSpeed` | `1.2` | Скорость потягивания (клип 1.133 с → ~0.94 с) |
| `holdBlendDuration` | `0.15` | Плавность перехода в позу удержания |
| `lowerSpeed` | `1.0` | Скорость обратной прокрутки при опускании |
| `handAnchor` | `…/mixamorig:RightHand/WalkieTalkieHandAnchor` | Точка хвата рации |
| `handScaleMultiplier` | `0.66` (0.0174 от стеновых 0.0264) | Размер рации в руке — корпус 5.1 юнита (≈8.9 см) помещается в ладонь и не выпирает за согнутые пальцы |
| `handLocalEuler` | `(0, 0, 0)` | Доворот рации поверх выравнивания |
| `alignBoundsToGrip` / `gripLocalOffset` | `true` / `(−0.026599, 0.009152, 0.046776)` | Центр `Renderer.bounds` → точка хвата в ладони; смещение поднимает рацию на 5.78 см, чтобы в ладони оказалась середина корпуса, а не основание антенны |
| `alignUprightToCamera` | `true` | Антенна вверх, лицевая панель к игроку; пересчитывается в `LateUpdate` каждый кадр |
| `forearmBone` / `forearmRollAngle` | `mixamorig:RightForeArm` / `0` | Пронация выключена: кисть в `WalkieHold` смотрит ладонью внутрь/вверх, рация ложится в ладонь. Срез рукава убран обрезкой меша (плечо + верх бицепса), а не закруткой; при ненулевом угле механизм `ApplyForearmRoll` работает как раньше |
| `hideArmWhenIdle` | `true` | В покое объект руки выключен (`SetActive(false)`) |
| `cameraTransform` | `None` → берётся `Camera.main` в `Awake()` | Ось для доворота рации |

### 17.4 Проверка (Play Mode, `Bunker(main)`, 25.11.2026)

| Сценарий | Результат |
|---|---|
| Старт | Рука выключена (`FirstPersonPlayerArm.activeSelf = false`), рация звонит; в консоли `[BunkerStory] Стартовая реплика показана: IntroSeen = true` — стартовые субтитры проиграны |
| `E` (Interact) | Рука включена, Animator в `WalkieReach`; через 0.94 с состояние `WalkieHold` (`normalizedTime` зациклен), `Prop_WalkieTalkie.parent = WalkieTalkieHandAnchor`, `scale 0.0174`, коллайдер off, звонок и мигание off |
| Кадр в позе удержания | Ладонь `(0.698, 0.363)` на `z = 0.419 м`, запястье `(0.789, 0.254)`, локоть `(1.708, −0.423)` вне кадра; срез рукава (`13` вершин) — `0` видимых вершин (`BakeMesh` + `WorldToViewportPoint`); рация: полный AABB во вьюпорте `x 0.663…0.741`, `y 0.274…0.624`, `dot(антенна, up) = 1.0000`, панель `−Y` → `dot(к камере) = 0.8583`, середина корпуса в ладони (`0.00033 м`), ближняя грань корпуса на `−0.00026 м` от поверхности ладони, центр полного AABB на `0.0578 м` выше; `FillLight` — `0.3 / 1.0 м` в `0.429 м` от кисти; субтитр командира `alpha = 1.00` с текстом «Ну что, салага, готов к службе?» |
| Завершение | `BriefingDone = true`, `IsInHand = false`, рука выключена (кисть уходит за нижний край кадра), рация в `BunkerStoryProps` с `localPos (2.804, −0.492, 1.097)` и `scale 0.0264`, коллайдер включён, субтитры `alpha = 0`; `IntroSeen = true`, `Day = 1` (`persistProgress = false` сохранён) |
| Консоль Unity | **0 ошибок** (после компиляции и после Play-прогона; единственное сообщение — штатное предупреждение URP о размере shadow atlas, оно не связано с рукой: `FillLight` без теней) |

### 17.5 Известные нюансы

* Обратное проигрывание сделано вручную (`Play(state, 0, t)` каждый кадр): у незацикленного клипа отрицательная `Animator.speed` упирается в конец состояния (`state.speed` становится 0), и рука остаётся в позе удержания.
* `Animator` идёт по `Time.timeScale`, а не по unscaled-времени (в отличие от прежней процедурной руки). Последовательность запускается только при `timeScale = 1`: `CanInteract` возвращает `false` при `BunkerModalStack.AnyOpen`.
* Срез рукава убран геометрической обрезкой: в меш не попадают плечевой сустав (`RightShoulder`, вес ≥ 0.10) и верхняя треть бицепса (`RightArm`, `t < 0.34` вдоль кости плечо → локоть). Открытая граница теперь — кольцо посреди бицепса (`13` вершин), оно целиком уходит под нижнюю границу кадра (`0` видимых). Дополнительно меш двусторонний (`1 636 × 2 = 3 272` треугольника), поэтому продольный шов рукава (`134` реально открытых ребра, ещё `136` — UV-швы с совпадающими вершинами) не просвечивает ни в одной позе.
* Ладонь в позе удержания — `x = 0.698`, `y = 0.363` (в коридоре `0.60…0.78` / `0.25…0.48`) на глубине `0.419 м`; запястье `(0.789, 0.254)`, локоть `(1.708, −0.423)` — рука идёт диагонально из правого нижнего угла, среза плеча в кадре нет. Кадр правится константами `ModelLocalPosition` / `ModelLocalEuler` в `BunkerFirstPersonArmBuilder`.
* Рация в позе удержания — `y 0.274…0.624`: корпус сидит в ладони (`0.00033 м` от точки хвата, ближняя грань на `−0.00026 м` от поверхности ладони), антенна доходит до `0.624`, нижняя кромка `0.274` остаётся над плашкой субтитров (`y 0.06…0.18`).
* `FillLight` теперь на корне руки (`localPos −0.14, 1.46, 0.02`, `0.3 / 1.0 м`), в `0.429 м` от кисти; в кости кисти он стоял в 8 см и выжигал перчатку в белый. Свет статичен в пространстве камеры и не следует за костью — в позе удержания это ровное заполнение.
* `ApplyForearmRoll` по умолчанию выключен (`forearmRollAngle = 0`) — при нулевом угле метод выходит сразу, и кисть сохраняет ориентацию из клипа. Если угол задать ненулевым, пронация применяется в `LateUpdate` поверх позы Animator, а при `timeScale = 0` базой берётся сохранённый `forearmBaseRotation`.
* `Assets/Materials/BunkerHand_Tactical.mat` остался на диске, но ссылок из сцены больше не имеет.

---

## 18. Рация в родной руке `SWAT`: AvatarMask + слой аниматора (26.11.2026)

Задача: убрать отдельную камерную руку (`Main Camera/FirstPersonPlayerArm`, меш `PlayerRightArm.asset`) и перевести взятие/удержание `Prop_WalkieTalkie` на настоящую правую руку основного персонажа в `Bunker(main)` через `AvatarMask` и отдельный слой `PlayerAnimator`.

### 18.1 Что сделано

| Область | Реализация |
|---|---|
| Маска | `Assets/Animations/Player/RightArmOnly.mask` — humanoid-маска (`transformCount = 0`), включены только `RightArm` + `RightFingers`; ноги, туловище, голова и левая рука остаются под `Base Layer` |
| Слой | `PlayerAnimator.controller`, слой **`WalkieArmLayer`** (индекс 1): `Override`, `defaultWeight = 0`, `IK Pass` off, `m_Mask` = `RightArmOnly`; состояния `Empty` (без клипа, `writeDefaultValues = false`, дефолтное), `WalkieReach`, `WalkieHold`; параметр `WalkieSpeed` (Float, 1) подключён как `speedParameter` у обоих клиповых состояний, чтобы скорость не зависела от глобального `Animator.speed` |
| Клипы | `WalkieReach` (Button Pushing, кадры 0…34, 1.133 с, без лупа) и `WalkieHold` (Texting, кадры 29…30, 0.033 с, `loopTime = true`) — оба `Humanoid` + `CopyFromOther(SwatAvatar)`, поэтому играют на скелете персонажа как есть |
| Сцена | `Player/Visual/SWAT` — Animator персонажа (`SwatAvatar`, `PlayerAnimator`); внутри родной кости `mixamorig:RightHand` создан `WalkieTalkieHandAnchor` (`localPos 0.004, 0.085, 0.038`) |
| Скрипт | `BunkerWalkieTalkieEvent` управляет слоем: вес `0 → 1` за `layerWeightInDuration = 0.15 с` вместе с `WalkieReach`; `CrossFadeInFixedTime(WalkieHold, 0.15)` после захвата; обратная ручная прокрутка клипа при опускании; вес `1 → 0` за `layerWeightOutDuration = 0.25 с` |
| Коррекция позы | `LateUpdate` доворачивает `mixamorig:RightShoulder (40, 0, 20)`, `mixamorig:RightArm (−50, −40, 45)`, `mixamorig:RightForeArm (−30, −40, 0)`; угол масштабируется весом слоя, есть защита от накопления (база берётся, если Animator в кадре кость не писал) |
| Ориентация и посадка рации | «Антенна вверх, панель к игроку» считается один раз при захвате и уточняется после `CrossFade`; дальше `localRotation` фиксируется и рация жёстко следует за кистью. Масштаб: `0.0264 × 0.66 / 1.2 = 0.0145` локально → `0.017424` в мире |
| `FillLight` | Перенесён с удаляемой руки на `Main Camera`: `localPos (0, 0.16, 0.26)`, Point 0.3 / 1.0 м, без теней |
| Удалено | `Main Camera/FirstPersonPlayerArm` (вместе с копией скелета и `Soldier_body`), `Assets/Models/Player/PlayerRightArm.asset`, `Animations/Player/PlayerArmViewmodel.controller`; билдеры `PlayerArmAssetBuilder` и `BunkerFirstPersonArmBuilder` заменены на `PlayerWalkieAssetBuilder` и `BunkerWalkieHandBuilder` |
| Фикс | `SetLayerWeight` / `PlayState` / `SetAnimatedSpeed` проверяют `characterAnimator == null`: при остановке Play Mode Animator уже уничтожен, и обращение к нему давало `MissingReferenceException` из `OnDisable` |

### 18.2 Параметры в Inspector (`Prop_WalkieTalkie/BunkerWalkieTalkieEvent`)

| Поле | Значение |
|---|---|
| `characterAnimator` | `Player/Visual/SWAT` (Animator персонажа) |
| `layerName` | `WalkieArmLayer` |
| `emptyStateName` / `reachStateName` / `holdStateName` | `Empty` / `WalkieReach` / `WalkieHold` |
| `speedParameterName` | `WalkieSpeed` |
| `reachSpeed` / `holdBlendDuration` / `holdDuration` | `0.85` / `0.15` / `5` (5 — ровно столько рука держит рацию в кадре) |
| `lowerSpeed` | `0.85` |
| `layerWeightInDuration` / `layerWeightOutDuration` | `0.2` / `0.25` |
| `handAnchor` | `Player/Visual/SWAT/…/mixamorig:RightHand/WalkieTalkieHandAnchor` |
| `handScaleMultiplier` / `gripLocalOffset` | `0.66` / `(−0.026599, 0.009152, 0.046776)` |
| `alignUprightToCamera` / `alignBoundsToGrip` | `1` / `1` (применяются одноразово при захвате) |
| `shoulderLocalEulerOffset` / `shoulderBone` | `(0, 0, 0)` / `mixamorig:RightShoulder` — ключицу не трогаем |
| `upperArmLocalEulerOffset` / `upperArmBone` | `(0, 0, 20)` / `mixamorig:RightArm` — единственная лёгкая правка |
| `foreArmLocalEulerOffset` / `foreArmBone` | `(0, 0, 0)` / `mixamorig:RightForeArm` |
| `handLocalEulerOffset` / `handBone` | `(0, 0, 0)` / `mixamorig:RightHand` — новый 4-й слот доворота |

### 18.3 Проверка (Play Mode, `Bunker(main)`, 26.11.2026)

| Сценарий | Результат |
|---|---|
| Покой | `weight = 0.000`, состояние `Empty`, рация на стене, кисть вне кадра |
| `E` (Interact) | вес `0 → 1` за 0.15 с, `WalkieReach`, кисть входит в кадр (`0.87 / −0.11` → `0.81 / 0.43`) |
| `WalkieHold` | анкер кисти `x = 0.682`, `y = 0.357`, `z = 0.417 м`; разброс за время реплики `x 0.669…0.686`, `y 0.287…0.386` (коридор `0.55…0.82` / `0.15…0.55`); `parent = WalkieTalkieHandAnchor`, мировой масштаб `0.01742`, коллайдер off |
| Завершение | `weight = 0.000`, `Empty`, рация в `BunkerStoryProps` (`localPos 2.804, −0.4919, 1.097`, `scale 0.0264`, коллайдер on), `BriefingDone = true` |
| Консоль Unity | **0 ошибок и 0 предупреждений** (после компиляции, после Play-прогона и после выхода из Play Mode) |

### 18.4 Известные нюансы

* Humanoid-маска бинарная: «мягкое» плечо делается offset-углами в `LateUpdate` (масштаб по весу слоя), а не весом маски.
* Коррекция из этого раздела **устарела**: см. §19 — «перекрученные» углы (`40 / 20`, `−50 / −40 / 45`, `−30 / −40`) убраны, остался один лёгкий подъём `mixamorig:RightArm (0, 0, 20)`.
* Рация в руке жёстко следует за кистью (`localRotation` не переписывается каждый кадр), поэтому при опускании руки она не «выкручивается» из ладони; ориентация «панелью к игроку» гарантирована в момент захвата, а не при каждом повороте головы.
* `FillLight` больше не привязан к кости и стоит в пространстве камеры — ровное заполнение кисти и рации.
* В редакторе Play Mode почти не тикает, если окно Unity не в фокусе (`Run In Background` выключен): для численных прогонов через MCP на время сессии выставлялся `Application.runInBackground = true` (в проект не вносилось).

---

## 19. Рация: чистый сток Mixamo, 5 с удержания и возврат на панель (26.11.2026)

Задача: убрать «перекрученные» углы костей при взятии/удержании/возврате `Prop_WalkieTalkie` в `Bunker(main)`, сделать удержание рации в кадре ровно 5 секунд и вернуть рацию на панель до опускания руки.

### 19.1 Что сделано

| Область | Решение |
|---|---|
| Сброс углов | `shoulderLocalEulerOffset (0, 0, 0)` — ключицу не трогаем (ломала куртку), `foreArmLocalEulerOffset (0, 0, 0)`, `handLocalEulerOffset (0, 0, 0)`; остался **один** лёгкий подъём `upperArmLocalEulerOffset (0, 0, 20)` |
| Новое поле | `handBone` (`mixamorig:RightHand`) + `handLocalEulerOffset` — 4-й слот `LateUpdate`-доворота (`poseStates[4]`), резолвится в `ResolveCharacterArm()` |
| Тайминги | `reachSpeed 0.85`, `lowerSpeed 0.85`, `layerWeightInDuration 0.2`, `layerWeightOutDuration 0.25`, `holdBlendDuration 0.15` |
| Удержание | Новое поле `holdDuration = 5` с: `HoldBriefingPose()` держит руку в позе `WalkieHold` не меньше 5 с, реплика командира идёт параллельно |
| Захват | `RaiseArm()` ждёт фактический конец клипа (`GetReachNormalizedTime() >= 0.98`), а не расчётное время: раньше захват срабатывал на `nt = 0.753` |
| Возврат | `ReturnWalkieRoutine()` = `PlayReachToWall()` (`WalkieReach` вперёд `0 → 1`, рация в руке) → **`ReturnToWall()` на `t = 1`** → `PlayLowerAndFade()` (`WalkieReach` назад `1 → 0` + вес слоя `1 → 0` в хвосте, финал `Empty`). Раньше рация уезжала вниз вместе с рукой |
| Билдер | `BunkerWalkieHandBuilder` пишет те же значения (константы `UpperArmLocalEulerOffset`, `HoldDuration`, `ReachSpeed` и т.д.), добавил `handBone`/`handLocalEulerOffset`; `FindFirstObjectByType` → `FindAnyObjectByType` (снято предупреждение CS0618) |
| Сцена | `Bunker(main).unity` сохранена билдером: `reachSpeed 0.85`, `lowerSpeed 0.85`, `layerWeightInDuration 0.2`, `layerWeightOutDuration 0.25`, `holdDuration 5`, `upperArmLocalEulerOffset {0, 0, 20}`, остальные офсеты `{0, 0, 0}`, `handBone: 221989738` |

### 19.2 Выбор единственной правки (численный зонд)

Play Mode, поза `WalkieHold`, время заморожено (`Time.timeScale = 0`), `Camera.WorldToViewportPoint(WalkieTalkieHandAnchor)`, pitch 15°:

| Офсет `upperArmLocalEulerOffset` | `vp.y` | `vp.x` | Вывод |
|---|---|---|---|
| `(0, 0, 0)` | −0.286 | 0.563 | кисть под кадром |
| `(20, 0, 0)` | −0.335 | 0.502 | ниже |
| `(−20, 0, 0)` | −0.213 | 0.617 | чуть выше, вправо |
| `(0, 20, 0)` | −0.724 | 0.419 | сильно ниже |
| `(0, −20, 0)` | −0.094 | 0.695 | выше, у правой кромки |
| **`(0, 0, 20)`** | **−0.023** | **0.490** | подъём + центрирование — выбрано |
| `(0, 0, −20)` | −0.674 | 0.666 | сильно ниже |

### 19.3 Проверка (Play Mode, 4 кадра напрямую с `Main Camera`)

Игрок стоит в 1.3 м от панели лицом к рации, взгляд вниз 20°; кадры сняты через `RenderTexture` → `ReadPixels` → PNG (временные файлы удалены).

| Кадр | Момент | Замер |
|---|---|---|
| `01_reach_mid` | середина потягивания | `WalkieReach nt 0.453`, вес `1.000`, рация на панели, анкер `vp (0.658, −0.448)` — кисть ещё ниже кадра |
| `02_grab_end` | захват | `nt 0.987`, `inHand = true`, анкер `vp (0.514, 0.260, 0.505)` — кисть с рацией в кадре, запястье без залома |
| `03_hold` | удержание | `WalkieHold`, вес `1.000`, анкер `vp (0.489, 0.035, 0.280)`, `d 0.338 м` — корпус рации и антенна видны у нижней кромки |
| `04_return_place` | возврат | `WalkieReach nt 0.860`, `inHand = true`, анкер `vp (0.488, 0.185)` — рука с рацией вытянута к панели; `ReturnToWall()` на `nt = 0.996` |

* Удержание в кадре — **5.41 с** (`holdDuration 5.0` + бленд входа 0.15 с + фейды субтитра 0.25 с); рука не опускается раньше, чем закончится реплика.
* Финал: `state = Empty`, `weight = 0.000`, рация в `BunkerStoryProps` (`localPos 2.804, −0.492, 1.097`), `BriefingDone = true`, коллайдер включён.
* Консоль Unity — **0 ошибок и 0 предупреждений**: после компиляции (45 записей — только предсуществующие CS0618/CS0414/UAC проекта + 1 лог URP), после Play-прогона (6 записей — только `Log`: сброс прогресса, время 06:00, `IntroSeen`, `BriefingDone`, URP-атлас) и после выхода из Play Mode.

### 19.4 Известные нюансы

* Стоковая поза `WalkieHold` держит кисть на уровне груди, поэтому в кадр она попадает при взгляде вниз (в игре — мышь); 20° подъёма верхней части руки лишь поднимают её к нижней кромке кадра, но не «выносят к лицу».
* Кадры `01`/`04` показывают руку частично — в этих фазах кисть ещё/уже ниже кадра; это ожидаемо для клипа Mixamo и не является ошибкой позы.
* Субтитры — `Screen Space - Overlay`, в `RenderTexture`-съёмку с камеры не попадают; 5-секундное удержание подтверждено таймером (`HOLD measured = 5.411 s`), а поза — кадром `03_hold`.

---

## 20. Ветка `bunker/story`: точка-прицел и часы рабочего стола (27.11.2026)

> **Актуальные размеры и вёрстка — §21**: точка `7 px` / тень `11.5 px`, часы перенесены в `TerminalFooter` и выводятся одной строкой. Ниже — состояние на момент первой итерации.

Задача: добавить в `Bunker(main)` центральную точку-прицел, реагирующую на интерактивные объекты, и вывести день/время в правом нижнем углу рабочего стола `ComputerOS` строго из того же источника, что и HUD игрока.

### 20.1 Что сделано

| Область | Решение |
|---|---|
| Наведение | В `PlayerInteractionDetector` добавлен `public bool HasInteractable` — `true` только когда рейкаст попал в `IInteractable` с `CanInteract == true`; сбрасывается при промахе, в ветке `BunkerModalStack.AnyOpen` и в `OnDisable` (пауза выключает детектор) |
| Прицел | Новый `Assets/Scripts/Interaction/CenterReticleController.cs` на `InteractionCanvas/CenterReticle`: своего рейкаста нет, читает `HasInteractable`; масштаб `1 → 1.65` и alpha `Dot` `0.55 → 0.95` сглаживаются по `1 − exp(−lerpSpeed·Time.unscaledDeltaTime)` |
| Скрытие точки | `!BunkerModalStack.AnyOpen && Cursor.lockState == Locked`; иначе `CanvasGroup.alpha = 0` мгновенно (без затухания) и масштаб сбрасывается в покой; `blocksRaycasts = false` всегда |
| Визуал точки | Корень 24×24 в центре экрана, `Shadow` 8.6×8.6 `(0, 0, 0, 0.5)` и `Dot` 4.6×4.6 `(1, 1, 1, 0.55)`; спрайт `Assets/Textures/UI/ReticleCircle.png` — процедурный AA-круг 64×64 (Sprite, Bilinear, Uncompressed). Сиблинг **1**: под подсказками, субтитрами и модалками, над `StoryClockHUD` |
| Часы | Новый `Assets/Scripts/Interaction/ComputerDesktopClock.cs` на `ComputerOS/DesktopClock`: `Refresh()` из `BunkerTimeManager.FormattedTime` + `BunkerStoryProgress.CurrentDay`, подписка на `OnMinuteChanged`/`OnDayPassed`, `Refresh()` в `OnEnable`/`Start` и при каждом показе |
| Виджет часов | 210×76, `anchor/pivot (1, 0)`, `anchoredPos (−24, 68)` (над футером 0…48); плашка `(0.030, 0.035, 0.040, 0.86)`, акцент `#DB143D` 4 px, разделитель `(1, 1, 1, 0.16)`; TMP `Time` 26 белый и `Day` 12 `alpha 0.62`, `Outline` 1.5/−1.5, `characterSpacing 6`, `raycastTarget = false` |
| Видимость часов | `LateUpdate`: `computerUI.IsOpen && !missionMenu.IsOpen && !droneShop.IsOpen`; иначе `CanvasGroup.alpha = 0` (объект остаётся активным — подписки и `Update` живут). В магазине рабочий стол скрыт целиком, в миссиях скрыт только виджет |
| Билдер | `Assets/Scripts/Editor/BunkerHudExtrasBuilder.cs` — идемпотентные пункты `Tools ▸ DroneSimulator ▸ UI`: `Build HUD Extras (Bunker)`, `Build Center Reticle (Bunker)`, `Build Desktop Clock (Bunker)`; ссылки пишутся через `SerializedObject`, сцена сохраняется |

### 20.2 Параметры в Inspector

| Компонент | Поле | Значение |
|---|---|---|
| `CenterReticleController` | `idleScale` / `focusScale` | `1` / `1.65` |
| | `idleColor` / `focusColor` | `(1, 1, 1, 0.55)` / `(1, 0.97, 0.92, 0.95)` |
| | `idleShadowColor` / `focusShadowColor` | `(0, 0, 0, 0.5)` / `(0, 0, 0, 0.7)` |
| | `lerpSpeed` | `14` |
| `ComputerDesktopClock` | `dayFormat` | `ДЕНЬ {0}` |
| | `fallbackTime` | `--:--` (если `BunkerTimeManager` не найден) |

### 20.3 Проверка (Play Mode, `Bunker(main)`, 27.11.2026)

| Шаг | Замер |
|---|---|
| Покой (игрок смотрит в стену) | `HasInteractable = false`, `reticleAlpha = 1`, `scale = 1.000`, `dotAlpha = 0.550` |
| Наведение на `Chair_Blocker` (игрок на `StandPoint`, взгляд вниз 62°) | `HasInteractable = true`, `scale = 1.650`, `dotAlpha = 0.950` |
| Открытие `ComputerOS` | `Time.timeScale = 0`, курсор `None`, `reticleAlpha = 0`; `clockAlpha = 1`, `Time = 06:50`, `Day = ДЕНЬ 1` — совпадает с `BunkerTimeManager.FormattedTime` и `StoryClockHUD` (`ДЕНЬ 1  \|  06:50`) |
| Открытие «Миссий» поверх рабочего стола | `missionOpen = true`, `desktopIsOpen = true`, `clockAlpha = 0`; после `CloseMissionMenu()` — `clockAlpha = 1`, время актуальное |
| Открытие «Магазина» | `shopOpen = true`, `desktopAlpha = 0`, `clockAlpha = 0`; после `CloseShop()` — `clockAlpha = 1`, `Time = 06:50` |
| Закрытие `ComputerOS` | `timeScale = 1`, курсор `Locked`, `reticleAlpha = 1` (сразу возвращается в фокус, если взгляд на объекте), `clockAlpha = 0` |
| Пауза (приватный `OpenPause` по `Esc`) | `modalOpen = true`, `reticleAlpha = 0`, `scale = 1.000`; после `Resume()` точка и фокус возвращаются |
| Консоль | **0 ошибок** после компиляции (40 записей — только предсуществующие CS0618/CS0414/UAC) и **0 ошибок** после Play-прогона |

### 20.4 Известные нюансы

* Прицел не делает собственный `Physics.Raycast`: единственный источник истины — `PlayerInteractionDetector`, поэтому состояние точки всегда совпадает с подсказкой `[E]`.
* Часы рабочего стола не опрашивают время в `Update`: строка собирается по событиям `BunkerTimeManager`/`BunkerStoryProgress` и при показе, аллокаций на кадр нет.
* При открытом ComputerOS `Time.timeScale = 0`, поэтому часы «замирают» вместе с HUD — это ожидаемое поведение синхронизации.
* Спрайт точки генерируется только при первом запуске билдера; повторный запуск переиспользует `Assets/Textures/UI/ReticleCircle.png` и обновляет объекты без дубликатов.

---

## 21. Ветка `bunker/story`: часы в футере и увеличенный прицел (27.11.2026)

Задача: убрать отдельную плашку часов, перекрывавшую `SONAR/ONLINE` у радара, встроить день/время прямо в правый край `TerminalFooter`, перенести подсказку `Esc / E — выйти` строго в центр панели и увеличить центральную точку-прицел на пару пикселей.

### 21.1 Что сделано

| Область | Решение |
|---|---|
| Часы: расположение | `ComputerOS/DesktopClock` перенесён в `ComputerOS/TerminalFooter/DesktopClock`; правый край, `anchor (1, 0)–(1, 1)`, `pivot (1, 0.5)`, `anchoredPos (−24, 0)`, ширина 300 → правый отступ **24 px**, как у `TerminalHeader/Right` (`СИСТЕМА: ОНЛАЙН`) |
| Часы: стиль | Текст лежит прямо на фоне футера: TMP `Label` 12 pt `LiberationSans SDF`, белый `alpha 0.45`, `characterSpacing 1.5`, `MidlineRight`, `NoWrap`, `raycastTarget = false`. Удалены плашка `Plate`, красный `Accent` `#DB143D`, `Divider`, `Outline` и старые TMP `Time`/`Day` |
| Часы: формат | Одна строка `lineFormat = «ДЕНЬ {0}  \|  {1}»`; в `ComputerDesktopClock` вместо `timeText`/`dayText`/`dayFormat` остались `label` и `lineFormat`, источник данных и подписки не менялись |
| Подсказка | Объект `Right` переименован в `Center`: `anchorMin = anchorMax = (0.5, 0.5)`, `pivot (0.5, 0.5)`, `anchoredPos (0, 0)`, `Midline`; текст, шрифт 12 pt и цвет `white α0.45` сохранены. `Left` (`ВЫБЕРИТЕ РАЗДЕЛ`) не менялся |
| Прицел | `Dot` 4.6 → **7×7 px**, `Shadow` 8.6 → **11.5×11.5 px**; `idleScale 1`, `focusScale 1.65`, цвета, `lerpSpeed 14` и условия скрытия (`BunkerModalStack.AnyOpen`, `Cursor != Locked`) без изменений |
| Билдер | `BunkerHudExtrasBuilder`: идемпотентный поиск часов в футере → перенос из старого места → создание; `DestroyDuplicates` для `DesktopClock` и `CenterReticle`; удаление `Plate`/`Accent`/`Divider`/`Time`/`Day`; переименование `Right` → `Center` только если это действительно подсказка `Esc …` |

### 21.2 Проверка (Play Mode, `Bunker(main)`, 27.11.2026)

| Шаг | Замер |
|---|---|
| Сборка | `clockCount = 1`, `reticleCount = 1`; дети футера — `[Left Center DesktopClock]`, дети часов — `[Label]` (старых `Plate`/`Accent`/`Divider`/`Time`/`Day`/`Right` нет) |
| Прицел в покое | `Dot = 7.0×7.0`, `Shadow = 11.5×11.5`, `reticleAlpha = 1.00`, `scale = 1.000`, `dot alpha = 0.550` |
| Наведение | `HasInteractable = true` (контролируемая установка) → `scale = 1.642` (цель 1.65), `dot alpha = 0.945`; после сброса — `scale = 1.008` |
| Рабочий стол | `desktopAlpha = 1`, `clockAlpha = 1`, текст `ДЕНЬ 1  \|  06:15` = `BunkerTimeManager.FormattedTime`; `fontSize 12`, цвет `(1,1,1,0.45)`, `MidlineRight`, `characterSpacing 1.5`, `Outline` отсутствует |
| Вёрстка футера | `rightInset = 24.0 px`; верх/низ часов `48.0 / 0.0` совпадают с границами футера → радар `SONAR/ONLINE` не перекрыт; `Left = ВЫБЕРИТЕ РАЗДЕЛ`, `Center = Esc / E — выйти` (`anchoredPos (0, 0)`, `Midline`) |
| Модалки | при открытии «Миссий» `clockAlpha = 0`, `reticleAlpha = 0`, `modalOpen = true`; после закрытия — `clockAlpha = 1` с актуальным временем |
| Закрытие ОС | `clockAlpha = 0`, `reticleAlpha = 1`, `timeScale = 1`, курсор `Locked` |
| Консоль | **0 ошибок** после компиляции (только предсуществующие CS0618/UAC) и **0 ошибок** после Play-прогона |

### 21.3 Известные нюансы

* Реакция прицела на наведение проверялась без перестановки камеры: свойство `PlayerInteractionDetector.HasInteractable` на один прогон выставлялось контролируемо, затем возвращалось в `false` — сам контроллер и его сглаживание не менялись.
* Скрытие часов в магазине идёт по тому же условию `droneShop.IsOpen` в `LateUpdate`; код видимости не менялся, поэтому отдельного прогона витрины в этой итерации не требовалось.
* Часы остаются внутри `TerminalFooter`, поэтому при закрытии `ComputerOS` и при `HideForShop()` они скрываются вместе с родительским `CanvasGroup` рабочего стола.

---

## 22. Пакет исправлений бункера (28.11.2026)

Задача: время и звук в модальных окнах, комфортные субтитры с перебиванием, свободная витрина магазина, точечные UI-фиксы, уведомление на иконке и лёгкая атмосфера — **без изменения света, без нового аудио, без правки `FpsCounterHud` и шрифтов `ComputerOS`**.

### 22.1 Что сделано

| # | Область | Решение |
|---|---|---|
| 1 | Время в модалках | `BunkerModalStack`: `AnyOpen` (курсор/прицел/рейкаст) отделён от `FreezesTime` (`pause \|\| settings`); `Apply()` → `timeScale = AnyOpen && FreezesTime ? 0 : 1`. В `ComputerOS`, «Миссиях» и магазине `Time.timeScale = 1`, часы в футере идут |
| 2 | `Alt+Tab` | `PlayerController.OnApplicationFocus()` → первой строкой `if (BunkerModalStack.AnyOpen) return;` |
| 3 | Мёртвые `timeScale` | Из `InteractionUIController.OpenShop/CloseShop/OpenMissionBoard/CloseMissionBoard` и `CloseMissionBoardButton` убраны прямые `Time.timeScale`/курсор (компоненты в сценах не используются); **03.12.2026** методы и скрипт удалены целиком |
| 4 | Пауза во сне | `BunkerPauseController.Update()` не открывает паузу при `BunkerBedInteractable.IsSleeping` |
| 5 | Звук на паузе | `AudioListener.pause = true` в `OpenPause()`; `false` в `Resume()`, `ExitToMainMenu()`, `OnDisable()`, `OnStateChanged` |
| 6 | Субтитры | Scaled-время (`useUnscaledTime = false`), `ShowLine(..., interrupt: true)` для рации и реплики нового дня, `Hide()` завершает callback текущей реплики (анти-дедлок) |
| 7 | Магазин: подсказки | `Open()` → `HideHint()`/`HideSittingHint()`; `CloseShop()` возвращает «Встать [Пробел]», если игрок сидит |
| 8 | Магазин: 360° | `DroneShopShowcase` — накопление кватерниона вокруг осей камеры, `Slerp`, без ограничения наклона; `R` — плавный возврат к `Quaternion.identity` |
| 9 | Магазин: кадр | `DroneShopCamera` Эйлер `(4, 6, 0)`, `DroneShopSpawnPoint.x = −1.25`, `displaySize` 0.79/0.70 (+27 %), `rotorRadius` 0.14/0.12 |
| 10 | Прицел | `CenterReticleController.HideImmediate()` + `BunkerModalStack.StateApplied` — нет однокадрового «проблеска» |
| 11 | Футер паузы | `512×28`, TMP 15 pt (было `512×18` / 25 pt) |
| 12 | Панель миссий | `MissionSelectPanel` root `Image.color.a` = `1.0` (было `0.985`) |
| 13 | Бейдж | Новый `DesktopIconBadge` на `ComputerOS/Btn_Missions/Badge`: `Outline` 20 + `Dot` 16 `#DB143D`, `raycastTarget = false`, «дыхание» ±4 %; API `SetUnread(bool)` |
| 14 | Пылинки | `BunkerDustParticles` (`maxParticles 80`, 70 живых), материал `Assets/Materials/BunkerDust.mat` на `Sprites/Default`, текстура `Assets/Textures/UI/DustParticle.png` |
| 15 | Мерцание ламп | Новый `BunkerLampFlicker` на `Light_Lamp_04` и `Light_Lamp_02 `; пишет только `light.intensity`, серии `2–4` просадок `35–70 %`, возврат ровно к `baseIntensity` |
| 16 | Сборка | `Assets/Scripts/Editor/BunkerPolishBuilder.cs` — `Tools ▸ DroneSimulator ▸ Bunker ▸ Build Atmosphere and Badge (Bunker)`; идемпотентно, плюс отдельные пункты для пылинок/ламп/бейджа |

Новые файлы: `Assets/Scripts/Interaction/DesktopIconBadge.cs`, `Assets/Scripts/Interaction/BunkerLampFlicker.cs`, `Assets/Scripts/Editor/BunkerPolishBuilder.cs`, `Assets/Materials/BunkerDust.mat`, `Assets/Textures/UI/DustParticle.png`.

### 22.2 Проверка (Play Mode, `Bunker(main)`, 28.11.2026)

| Шаг | Замер |
|---|---|
| `ComputerOS` открыт | `timeScale = 1`, `modalOpen = true`, `freezes = false`, курсор `None`; время `06:07 → 06:14`, `DesktopClock` текст `ДЕНЬ 1  \|  06:14`, `clockAlpha = 1` |
| `Alt+Tab` при открытом столе | `OnApplicationFocus(true)` → курсор остался `None`, `visible = true` |
| Пауза | `timeScale = 0`, `AudioListener.pause = true`, `freezes = true`; субтитр заморожен на `alpha 0.044`, время стоит на `06:05`; после `Resume()` — `timeScale 1`, `AudioListener.pause false` |
| Пауза во сне | `bed.IsSleeping = true` + Esc (`wasPressedThisFrame = true`) → пауза **не** открылась (`timeScale 1`); при `false` тот же Esc открывает паузу (`timeScale 0`, `AudioListener.pause true`) |
| Субтитры | после `interrupt` на экране только новая реплика (`Speaker = Командир`, `Line = НОВАЯ ПРИОРИТЕТНАЯ РЕПЛИКА`), старая очередь снята |
| Бейдж | до брифинга `unread = false`; после `OnCommanderBriefingFinished` — `true`; после `OpenMissionMenu()` — `false`; после `AdvanceDay(2)` — `true` |
| Магазин | `timeScale = 1`, `hintAlpha = 0`, `sittingHintAlpha = 0`; «разведчик»: вьюпорт `(0.314, 0.440)`, ширина `0.209`, правый край `0.419` (< `0.615`), `min.y = −0.565` (19.3 см над столом); «страйк»: `(0.314, 0.436)`, `min.y = −0.650` (10.8 см) |
| Вращение | 3 драга по `(900, 1200)` → `target` достигается `Slerp`-ом ровно; вертикальный драг `400 px` (112°) → `up.y = −0.45` (дрон перевёрнут), ограничений нет; `ResetView()` → `angleFromIdentity = 0.000` |
| Выход из магазина | `DroneShopStage = 0`, рабочий стол вернулся, `sittingHintAlpha = 1` (игрок «сидит») |
| Прицел | при открытии ОС/паузы `alpha = 0` синхронно; после закрытия ОС — `alpha = 1` |
| Футер паузы | rect `512×28`, `fontSize 15`, `GetPreferredValues = 131.6×16.8` — влезает |
| Панель миссий | `Image.color.a = 1.0` |
| Пылинки | `BunkerDustParticles`, `particleCount = 70`, материал `BunkerDust` / `Sprites/Default` |
| Мерцание | `baseIntensity = 4` у обеих ламп, просадки `0.610` и `0.584` от базы, после серии — ровно `4.000` |
| Свет | 13 источников: `intensity/range/color/shadows/transform` до и после совпадают (устойчивый хеш `FE94CEF772BDE2C2`) |
| Консоль | **0 ошибок** после компиляции и **0 ошибок** после Play-прогона (только предсуществующие CS0618/UAC-предупреждения) |
| Временные файлы | `Temp/ShopVerify/` (2 кадра) и `Temp/BunkerAudit/` удалены |

### 22.3 Известные нюансы

* `Time.timeScale = 1` в `ComputerOS` означает, что игровое время идёт и пока игрок сидит за терминалом: за один вечер в ОС можно «прожить» несколько игровых часов. Это требование задачи, но при появлении таймеров/дедлайнов это надо учитывать.
* Счётчик FPS не менялся, поэтому при открытом терминале он теперь виден поверх рабочего стола (раньше скрывался из-за `timeScale = 0`) — это следствие нового поведения времени, а не правка `FpsCounterHud`.
* `DesktopIconBadge` живёт под `ComputerOS`, поэтому его `Update`-пульсация работает только при открытом рабочем столе (в закрытом состоянии объект неактивен — кадры не тратятся).
* Мерцание рандомное; в одном прогоне серия может не попасть в короткое окно наблюдения. Контракт (база, диапазон, возврат) проверен вызовом `StartSeries()`/`FinishSeries()`.
* Пылинки используют `Sprites/Default` (как процедурные винты витрины): шейдер уже проверен в этом проекте и не даёт «розового» материала в URP.
* Правки футера паузы, `MissionSelectPanel` и кадрирования витрины внесены в сцену напрямую (без отдельного билдера) — значения зафиксированы здесь и в `02` §3.9.

---

## 23. Тестовый режим без сохранения прогресса (28.11.2026)

Задача: каждый новый запуск игры или Play Mode начинается «как при первом входе» — «Тренировка» и остальные миссии не пройдены, день 1, рация активна, брифинг не пройден. При этом прогресс внутри одной сессии сохраняется, настройки игрока не сбрасываются, а сама система сохранений возвращается одним флагом.

### 23.1 Найденные источники прогресса

| Источник | Что хранил | Было |
|---|---|---|
| `Assets/Scripts/Data/ProgressService.cs` | `progress.json` в `Application.persistentDataPath`: `completedMissionIds`, `unlockedMissionIds`, `totalScore`, `records[]`; статический кэш `data` | `Load()` читал файл всегда, `Save()` писал всегда. В `%LocalLow%\DefaultCompany\DroneSimulator\progress.json` лежал старый хвост: `training_mission` пройдена, `totalScore = 700`, 4 прохождения |
| `Assets/Scripts/Data/MissionContext.cs` | статика `Current`, `SelectedDrone`, `LastResult`, `LastTimeElapsed`, `LastTargetsDestroyed`, `ReturnedFromMission` | жила между сценами (нужно для дебрифа), но при выключенном Domain Reload могла протечь в следующий запуск |
| `Assets/Scripts/Interaction/BunkerStoryProgress.cs` | `CurrentDay`, `IntroSeen`, `BriefingDone`; `PlayerPrefs`: `BunkerStory.Day/IntroSeen/BriefingDone` | `persistProgress = false` сбрасывал прогресс **на каждом входе в сцену**, поэтому возврат из «Тренировки» обнулял день и брифинг |
| `Assets/Scripts/Interaction/DesktopIconBadge.cs` | бейдж «непрочитано» на `ComputerOS/Btn_Missions` | своё состояние (`acknowledgedDay`, `briefingAcknowledged`) не сохранялось, выводится из сюжетного прогресса |
| `Assets/Scripts/MainMenu/SettingsService.cs` | `settings.json` — настройки игрока | **не трогались** (прямой запрет задачи) |

Запись результата миссий идёт только через `MissionController.EndMission → ProgressService.RecordResult` (входы: `TrainingManager`, `AmbushMissionDirector`), поэтому одного флага в `ProgressService` достаточно для всех миссий. `PlayerPrefs` во всём проекте используется только в `BunkerStoryProgress`; ScriptableObject-ассеты прогресс не хранят.

### 23.2 Что сделано

| Файл | Изменение |
|---|---|
| `Assets/Scripts/Data/ProgressPolicy.cs` (новый) | Единый флаг `public static readonly bool PersistProgress = false;`. `true` — вернуть сохранения. `settings.json` не затрагивает |
| `ProgressService.cs` | при `false`: `Load()` не читает файл и возвращает пустой `SaveData`, `Save()` сразу выходит, `ResetProgress()` только чистит память и файл; `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` обнуляет `data` и удаляет устаревший `progress.json`, пишет одну строку в лог |
| `MissionContext.cs` | `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` обнуляет всю статику новой сессии, включая `ReturnedFromMission` |
| `BunkerStoryProgress.cs` | память сессии в статике (`sessionDay/sessionIntroSeen/sessionBriefingDone/sessionInitialized`) + сброс её в `SubsystemRegistration`; `PersistProgress => persistProgress && ProgressPolicy.PersistProgress`; первый вход в сессии — «как в первый раз» и чистка `BunkerStory.*`, повторный вход (возврат из миссии) — продолжение; `PlayerPrefs` только при включённых сохранениях |

Поведение: `Boot → Bunker(main) → PreparingDemo → Bunker(main)` внутри одного запуска засчитывает «Тренировку» и сохраняет день/брифинг; `Stop → Play` (или перезапуск билда) снова даёт день 1, непройденный брифинг, звенящую рацию и «Тренировку» без статуса «пройдена». `settings.json` читается/пишется как раньше.

**Как включить сохранения обратно:** `ProgressPolicy.PersistProgress = true` в `Assets/Scripts/Data/ProgressPolicy.cs` (и, при необходимости, `persistProgress = true` у `BunkerStoryProgress` в сцене `Bunker(main)`). Больше ничего править не нужно.

### 23.3 Проверка (Play Mode, 28.11.2026)

| Шаг | Результат |
|---|---|
| Компиляция | Консоль — **0 ошибок** |
| Первый вход | `progress.json` удалён при старте; до бункера `IsCompleted(training_mission) = false`, `totalScore = 0`, `records = 0`; ключи `BunkerStory.*` отсутствуют (`-1`) |
| `Bunker(main)` | `state = Gameplay`, `CurrentDay = 1`, `IntroSeen = false`, `BriefingDone = false`, `PersistProgress = false`; после интро `IntroSeen = true`, рация звонит (`IsRinging = true`), часы `06:04` |
| Завершение «Тренировки» в памяти | `RecordResult(Success, 120 c, 3 цели)` → `IsCompleted = true`, `totalScore = 175`, `attempts = 1`; `File.Exists(progress.json) = false` — на диск ничего не записалось |
| Возврат в бункер (та же сессия) | после перезагрузки сцены `CurrentDay = 2`, `BriefingDone = true`, рация молчит, «Тренировка» остаётся пройденной, файла нет |
| `Stop → Play` | `IsCompleted = false`, `totalScore = 0`, `records = 0`, `ReturnedFromMission = false`, файла нет; в бункере снова день 1, брифинг не пройден, рация звонит |
| Настройки | `settings.json` не изменён: `fpsMouseSensitivity = 0.3043`, `masterVolume = 1.0`, `qualityLevel = 5`, `showFpsCounter = true` |
| Консоль после Play | **0 ошибок** |

### 23.4 Известные нюансы

* `DesktopIconBadge.acknowledgedDay` — состояние UI текущей сцены, а не сохранённый прогресс: после возврата из миссии бейдж может снова подсветиться за уже просмотренный день. Если это станет мешать, его состояние можно так же перенести в статику сессии.
* В режиме без сохранений редакторная проверка `Tools ▸ DroneSimulator ▸ Missions ▸ 1. Validate Mission Gating` видит пустой прогресс (это ожидаемо: она симулирует списки в памяти и ничего не пишет).
* `GameStateMachine` и `EWService.BoundaryJamIntensity` остаются статическими без сброса; при выключенном Domain Reload их состояние по-прежнему может протечь — это вне рамок задачи о прогрессе.

---

## 24. Полная чистка проекта: сцены и мёртвый legacy-код (03.12.2026)

Этап 1 из 2: инвентаризация → утверждение списка → удаление батчами, после каждого батча — перекомпиляция и проверка всех 5 сцен.

### 24.1 Удалено — 24 лишние сцены

| Группа | Файлы |
|---|---|
| Краш-recovery Unity | `_Recovery/0.unity`, `0 (1)…0 (8).unity` — 9 шт. |
| Сцены вне цикла | `Scenes/player.unity`, `Scenes/FunctionalUI-Demo.unity`, `Scenes/SampleScene.unity` |
| Демо-сцены ассет-паков (только `.unity`, паки целы) | `TerrainTexturesPackFree/DemoScene/Demo.unity` (~60 МБ), `UnityTechnologies/ParticlePack/.../Main Scene with Legacy Particles.unity`, `Polyzero/ElectricCables/Demo/DemoHDRP.unity`, `Vefects/.../VFX_Scene_Overview.unity`, `Vefects/.../Vefects Secret Extra Scene.unity`, `VegetationInstancer/Demo/testScene.unity`, `Volklight/BTR/DemoScene.unity`, `ZIL130_MilitaryTruck/Scenes/SampleScene.unity`, `ALP_Assets/.../DemoScene.unity`, `AltonGames/.../Demo.unity`, `R3DWorks/.../URP_RiversideAssetLayout.unity`, `S-Mine 35/Scenes/Demo.unity` |

`EditorBuildSettings` изначально содержал только 5 нужных сцен и не менялся.

⚠️ `Assets/Polyzero/ElectricCables/Demo/Prefabs/Eletric_pole.prefab` + меш и текстуры **используются** в `FirstMission(Forest)` — папка `Demo` сохранена целиком, удалён только файл сцены.

### 24.2 Удалено — мёртвый legacy-код

| Файл | Класс | Доказательство |
|---|---|---|
| `Interaction/HangarInteractable.cs` | `HangarInteractable` | был привязан только в `player.unity` (удалена), вызовов в коде нет |
| `Interaction/MissionBoardInteractable.cs` | `MissionBoardInteractable` | то же |
| `Interaction/CloseMissionBoardButton.cs` | `CloseMissionBoardButton` | 0 привязок, 0 ссылок |
| `MainMenu/GameSession.cs` | `GameSession` | мёртвый singleton, 0 привязок |
| `UI/MissionHud.cs` + `Scripts/Editor/MissionHudBinder.cs` | `MissionHud` / Editor-билдер | HUD не привязан ни к одной сцене/префабу, в коде только комментарии; билдер удалён парой |
| `UI/KeyBindingRow.cs` | `KeyBindingRow` | 0 привязок; единственное упоминание — текст `Debug.LogWarning` в `InputMapValidator.cs` |

Сохранены осознанно (см. §4): `DropHUD`, `IntersectorHUD`, `IntersectorCollision`, `EnemyDroneHealth`, `ShahedFlight`, `DropDroneMechanism`, `DroppedBomb`, `BulletParticleCollision`, `PerfBenchmarkRunner` (нужен `Assets/Editor/GrassOptimizationTools.cs`).

### 24.3 Удалено — мёртвый UI и хвосты

| Объект / папка | Что именно |
|---|---|
| `Bunker(main)/InteractionCanvas/ShopWindow` | 8 GameObject (`ShopWindow → Plate → Frame / Title / CloseButton+Text / AccentRule / Placeholder`), `CanvasGroup.alpha = 0`. Единственная ссылка — поле `InteractionUIController.shopGroup`, единственный вход — `HangarInteractable` (удалён) |
| `InteractionUIController.cs` | удалены поля `shopGroup`, `missionBoardGroup`, `lastOpenTime`, `currentOpenWindow`, их сброс в `Awake`, мёртвый `Update()`, методы `OpenShop/CloseShop/OpenMissionBoard/CloseMissionBoard`, `using UnityEngine.InputSystem`. Подсказки (`ShowHint/HideHint/ShowSittingHint/HideSittingHint`) сохранены |
| `Assets/TutorialInfo/` | шаблон URP: `Readme.cs`, `ReadmeEditor.cs`, `Layout.wlt`, `URP.png`, 3 × `.uss` |
| `Assets/Scenes/TerrainDemoScene/` | bake-данные удалённой сцены: `LightingData.asset`, 8 lightmap PNG/EXR, 9 reflection probe EXR |
| `Assets/_TerrainAutoUpgrade/` | 5 `.terrainlayer`-дублей |
| `Assets/Screenshots/`, `Assets/Debug/Screenshots/` | скриншоты аудита (папки пересоздаются Editor-инструментами при запуске) |
| пустые папки | `_Recovery`, `Debug`, `AltonGames/.../Scene`, `Vefects/.../Scene/Scenes`, `S-Mine 35/Scenes` |

### 24.4 Проверки по батчам

| Батч | Компиляция | 5 сцен |
|---|---|---|
| 1. 24 сцены | 0 ошибок | открываются, `Missing Script` = 0, битых зависимостей = 0 |
| 2. 8 скриптов | ⚠️ сначала 3 ошибки в `Assets/Editor/GrassOptimizationTools.cs` (`PerfBenchmarkRunner`) → файл **восстановлен из git**, D.4 отменён по решению пользователя | 0 / 0 |
| 3. `ShopWindow` + `InteractionUIController` | 0 ошибок | `Bunker(main)`: объектов 771 → 763, `Missing Script` = 0 |
| 4. `TutorialInfo` + bake-хвосты | 0 ошибок | 0 / 0 |

Play Mode (03.12.2026): `Boot → MainMenu` (FSM `MainMenu`), `Play → Bunker(main)` (FSM `Gameplay`, `timeScale = 1`), `Esc` → `timeScale 0` + курсор `None`, `Resume` → `1` + `Locked`; `ShowHint/HideHint` → `alpha 1/0`; `PreparingDemo` — 14 с игрового времени, дрон активен; `FirstMission(Forest)` — 11.6 с, террейн 11 слоёв, FSM `Gameplay`. **Консоль — 0 ошибок** (остались только сторонние предупреждения: видео-фон `WindowsMediaFoundation`, шейдер `Nature/Soft Occlusion` у деревьев, колесо `Himers`).

Не тронуто: `ProjectSettings/ProjectSettings.asset` (Graphics API), `Packages/*`, `ProgressPolicy.PersistProgress = false`, `FpsCounterHud`, свет/тени `Bunker(main)`, шрифты `ComputerOS`, физика дронов, аудиосистема, префабы и модели, `Tools/`. Побочная правка TMP-атласа `LiberationSans SDF - Fallback.asset` откачена через git.

**Замеченные баги (не правились, вне задачи):** `MissionUIManager.RestartMission()` всегда грузит `PreparingDemo`; `ChairInteractable` пишет 5 отладочных `Debug.Log` на посадку/вставание.

---

## 25. Этап 2 QA: исправления, Mission HUD, часы бункера и единый стиль (03.12.2026)

Полный QA-аудит пяти сцен перед демо-релизом. Все правки проверены в Play Mode; временные скриншоты (`Temp/QA_Stage2/`) удалены.

### 25.1 Закрытые баги

| Приоритет | Баг | Решение |
|---|---|---|
| **P0** | `FirstMission(Forest)`: потеря всех ударных дронов не давала поражения (софтлок — оставался разведчик) | `DroneManager.StrikeSlotCount / AliveStrikeDronesCount / StrikeDronesDepleted`; `MissionController.ShouldFailOnDroneLoss()` + задержка `strikeDepletedDefeatDelay = 2 с` (scaled). Проверено: 4 ударных уничтожены → `Debrief` c `Failed` ≤ 2 с |
| **P0** | Краевой случай: последний ударный уничтожает последнюю цель — поражение не должно перебивать победу | В корутине поражения и в `LateUpdate` сначала проверяется `destroyedTargets >= targetCount` → `CompleteMission(Success)`; `CancelPendingStrikeDefeat()` при фиксации победы. Проверено: 2/2 цели + 0 ударных → `awaitingDebrief = true`, `ConfirmDebrief()` → `Success` |
| **P1** | `PreparingDemo`: рамка захвата (IMGUI `ReconHUD`) рисовалась поверх титра «ГЛАВА 2» | `TrainingManager.TransitionToChapter` скрывает HUD (`MissionUIManager.SetHudVisible(false)`) и сбрасывает лок; `ReconHUD`/`StrikeHUD` делают ранний `return` при `IsHudHidden`, `ScreenFader.IsFading`, `TrainingManager.IsTransitioning` |
| **P1** | Слабый огонь после тарана, «призрачное» горение | `WreckBurnVfx` (новый): огонь `VFX_Fire_01_Medium_Smoke` + дым на обломке, lifetime 14 с; `VehicleHealth.wreckFireVFX/wreckSmokeVFX/wreckBurnScale/wreckBurnOffset`. `TrainingManager` перед сменой главы вызывает `WreckBurnVfx.DestroyAll()`; orphan-чистка теперь видит `ParticleSystem` в детях клона |
| **P1** | Бейдж «непрочитано» повторно загорался после возврата из миссии | `BunkerStoryProgress`: сессионные `AcknowledgedDay / IsBriefingAcknowledged / AcknowledgeMissionsOpened() / MarkBriefingUnacknowledged()`; `DesktopIconBadge` работает через них. Проверено: новый день → бейдж горит, открытие «Миссий» → гаснет, повторная активация не зажигает |
| **P1** | Рестарт без `MissionContext` уводил в обучение | `MissionUIManager.RestartMission` и `DebriefController.RetryMission`: фолбэк на `SceneManager.GetActiveScene().name` |
| **P2** | 6 отладочных `Debug.Log` в `ChairInteractable` | удалены |
| **P2** | Варнинг колеса `[Himers] … $wheel3 не принадлежит 'Himers'`; у обоих `WheelRotator` пустой `hull` | в сцене убран чужой элемент `Himers.wheels` (2 своих колеса), `hull` назначен явно (`Himers`, `btrWithCopeCage`) |
| **P2** | Варнинги `Setting linear/angular velocity of a kinematic body…` | `VehicleHealth.DisableVehicleMovement` пишет скорость только для не-kinematic тела |
| **P2** | Варнинг `Sub-emitters may not use stop actions` | `BigExplosion/Debris`: `Stop Action = None` (остальные системы по-прежнему `Destroy`) |
| **P2** | `U+FFFD` в `[Header]`/`Debug.LogError` | переписаны `NIghtVisionController` (15 строк) и комментарий `TrainingGate` |
| — | `Object_8` (convex MeshCollider танка, 15 342 трис) | **оставлен**: предупреждение импорта не влияет на геймплей; перевод в non-convex меняет столкновения таранящего дрона |
| — | Шейдеры деревьев террейна `Nature/Soft Occlusion` | оставлено (правка меняет внешний вид сцены), документировано |

### 25.2 Часы бункера идут между сценами

`BunkerTimeManager` переведён на **сессионную статику** (`sessionAbsoluteMinutes`, `sessionAccumulator`, `sessionMorningIndex`, `sessionSleeping`) + `BunkerTimeTicker` (`DontDestroyOnLoad`, создаётся один раз через `RuntimeInitializeOnLoadMethod.BeforeSceneLoad`). Тикер двигает часы в `Bunker(main)`, `PreparingDemo` и `FirstMission(Forest)`.

| Правило | Реализация |
|---|---|
| Пауза | `CanTimeRun()`: `Time.timeScale > 0`; `Time.deltaTime = 0` на паузе |
| Boot / MainMenu / Loading | эти состояния FSM исключены из тиканья |
| Сон | `SetSleeping(true)` останавливает тикер, кровать перематывает время через `SetTime` (без двойного хода) |
| Смена суток | `BunkerStoryProgress.AdvanceDayInSession()` ровно один раз на переход через `morningHour` (в т.ч. во время миссии) |
| Полночь | монотонные минуты, часы = `absolute % 1440` |
| Новый запуск | `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] ResetSessionState()` → 06:00, день 1 |
| Возврат в бункер | `Awake()` **не** сбрасывает время: `sessionInitialized` уже true → HUD и часы рабочего стола показывают актуальное значение |
| События HUD | статические `SessionMinuteChanged / SessionHourChanged` переизлучаются в `OnMinuteChanged / OnHourChanged` |

**Проверка (Play Mode, 03.12.2026):** в бункере `05:58` (день 1) → уход в `PreparingDemo` → в миссии `06:07`, **день 2** (переход через 06:00 отработал) → возврат в бункер: `BunkerTimeManager.FormattedTime = 06:25`, HUD `ДЕНЬ 2  |  06:25`. Пауза (`Esc`): время стоит (06:36 → 06:36), `timeScale = 0`.

### 25.3 Mission HUD (`Assets/Scripts/UI/MissionHud.cs`)

| Параметр | Значение |
|---|---|
| Канвас | рантайм-объект `MissionHUDCanvas`, ScreenSpaceOverlay, `sortingOrder 50`, `CanvasScaler ScaleWithScreenSize 1920×1080, match 0.5` |
| Панель | нижняя кромка **16 px**, высота **46 px**, отступы по 16 px; фон `TacticalUITheme.PanelFill α0.90`, рамка 1 px, акцент `#DB143D` 3 px, разделители 1 px |
| Типографика | TMP `LiberationSans SDF`, подписи 11 pt `α0.45` (`ДРОНЫ`, `ЗАДАЧА`, `ВРЕМЯ`), значения 15 pt; `raycastTarget = false`, без GraphicRaycaster |
| Данные | `DroneManager` (ударные/активный борт), `TrainingManager` (глава, шаг, кольца/модули) или `MissionController` + `AmbushMissionDirector` (цели/фаза), `MissionController.ElapsedTime` |
| Акценты | красный — остался последний ударный борт; зелёный `StatusCompleted` — задача выполнена |
| Скрытие | `MissionUIManager.IsHudHidden / IsModalOpen`, не `Gameplay`, `IsAwaitingDebrief`, `ScreenFader.IsFading`, `SceneLoader.IsLoading`, `TrainingManager.IsTransitioning` |
| Производительность | строки пересобираются только при изменении значений, таймер — раз в секунду; на кадр аллокаций нет |

Проверено: панель `x 16…1904, y 16…62` при 1080p; субтитры `y 150…260`, титр главы — центр, `InstructionText` — верх справа; пересечений нет (при 720p панель масштабируется до ≈41 px сверху, субтитры остаются на 150 px).

### 25.4 Единый стиль UI и субтитров

| Сцена | Элемент | Что сделано |
|---|---|---|
| `PreparingDemo`, `FirstMission(Forest)` | субтитры | обёртка `SubtitlePanel` (1200×110, `y = 150`): плашка `PanelFill α0.90`, рамка 1 px, акцент `#DB143D` 3 px, подпись `РАДИОСВЯЗЬ` 11 pt `α0.45`, строка TMP 22 pt `LiberationSans SDF` + `Outline 1.5`; скрипты включают/выключают контейнер целиком (`TrainingManager.subtitlePanel`, `AmbushMissionDirector.subtitlePanel`) |
| `PreparingDemo` | титр главы | `FadeText` 56 pt, `characterSpacing 6`, по центру + линия `#DB143D` 420×3 под заголовком (внутри того же `CanvasGroup`) |
| `Boot` / переходы | экран загрузки | плашка 520×220, рамка, акцент, `ЗАГРУЗКА` 30 pt, подпись `ПОДГОТОВКА ОПЕРАЦИИ` 11 pt, полоса прогресса (`Image.filled`, `SceneLoader.loadingProgressFill`), плавное появление/скрытие 0.2 с |
| обе миссии | плашка победы | `MissionVictoryPrompt` переведён с IMGUI (системный шрифт) на Canvas+TMP: тёмная пластина 640×92, зелёный акцент, `МИССИЯ ВЫПОЛНЕНА` 20 pt, подсказка 14 pt |
| `MainMenu`, `Bunker(main)` | эталон | не менялись |

### 25.5 Проверки

* Компиляция — **0 ошибок**; консоль Play Mode — **0 ошибок** (остались только сторонние варнинги шейдеров деревьев и импорта текстур).
* `Missing Script` по 5 сценам — **0**.
* `MissionUIManager.RestartMission()` / `DebriefController.RetryMission()` больше не грузят обучение из боевой миссии.
* Не тронуто: `ProjectSettings/ProjectSettings.asset` (Graphics API D3D11), `Packages/*`, `ProgressPolicy.PersistProgress = false`, `FpsCounterHud`, свет/тени `Bunker(main)`, стиль `ComputerOS`, физика дронов, аудиосистема, ассеты напарника.

---

## 26. Этап 3 QA: пустая плашка «РАДИОСВЯЗЬ», отклик по попаданиям и шторка загрузки (04.12.2026)

Прицельный аудит только `PreparingDemo` и `FirstMission(Forest)` + экран загрузки. `MainMenu`, `Bunker(main)`, `Boot.unity`, `ProjectSettings`, `Packages/*`, префабы, физика дронов и аудио — не затрагивались.

### 26.1 Пустая плашка «РАДИОСВЯЗЬ» (P0)

**Симптом.** Внизу над `MissionHUD` висела плашка с подписью `РАДИОСВЯЗЬ`, внутри пусто; при ударе по БТР не было ни текста о попадании, ни сообщения об уничтожении.

**Причина.** Дочерний `SubtitleText` был **выключен в сцене** (`m_IsActive: 0`), а скрипты включали только контейнер `SubtitlePanel`: `GameObject.SetActive(true)` на родителе не включает детей. Замер в Play Mode: `panel.activeSelf = true`, `text.activeSelf = false`, `TMP.text = "БТР УНИЧТОЖЕН! …"`, `textInfo.characterCount = 0`. При включении текста — `characterCount = 38`, углы `(378,162)…(1542,234)` при 1920×1080 (всё в кадре), т.е. вёрстка, шрифт `LiberationSans SDF`, цвет, перенос и порядок сиблингов изначально корректны.

**Исправление.**

| Что | Где |
|---|---|
| `SubtitleText` включён в сцене (`m_IsActive → 1`) | `PreparingDemo.unity`, `FirstMission(Forest).unity` |
| `TrainingManager.SetSubtitlePanelActive` включает/выключает **и** `subtitleText.gameObject`; `HideSubtitlePanel()` очищает текст | `Managers/TrainingManager.cs` |
| `AmbushMissionDirector.ShowSubtitle` включает текст до записи строки; `HideSubtitle()` очищает и выключает текст | `Managers/AmbushMissionDirector.cs` |
| Контейнер `SubtitlePanel` **выключен на старте** сцены — пустого прямоугольника до первого сообщения нет | обе сцены |
| `SubtitlePanel` опущен **под** модалки: `PreparingDemo` — сиблинг 1, `FirstMission` — сиблинг 0 (раньше плашка рисовалась поверх `PausePanel`/`CrashPanel`/`DebriefPanel`) | обе сцены |

### 26.2 Отклик по попаданиям в БТР/РСЗО (P1)

Цепочка урона была цела (`DroneCollision → ExplosionService → VehicleModule → VehicleHealth → GameEvents.VehicleDestroyed`), счётчик `MissionHUD` обновлялся (`0 / 2 · УДАР: БТР ПРИКРЫТИЯ` → `1 / 2 · ПОГОНЯ: РСЗО`), но сообщений о **попадании** в сценарии не существовало вовсе, а сообщение об уничтожении было невидимым (см. §26.1).

**Добавлено в `AmbushMissionDirector`:** сравнение прочности машин кадр к кадру (`VehicleHealth` не поднимает событие «получил урон» для корпуса) и реплика `ПОПАДАНИЕ · БТР · прочность 60 %` / `ПОПАДАНИЕ · РСЗО · прочность 45 %`:

* `hitReportCooldown = 2.5 с`, длительность `2.5 с`;
* процент `Mathf.Clamp(Mathf.RoundToInt(hp / maxHp * 100), 1, 99)` — при нелетальном попадании не бывает `0 %` и отрицательных значений;
* реплика не перебивает сценарные сообщения (`pendingSubtitles.Count == 0 && Time.time >= subtitleHideAt`);
* при `hp <= 0` реплика молчит — уничтожение озвучивает сценарий.

### 26.3 Мерцание/просвечивание экрана загрузки (P0)

**Причина.** `SceneLoader.LoadRoutine` вызывал `ShowLoading()` (fade 0 → 1 за 0.2 с) **одновременно** с `LoadSceneAsync`, а `isLoading` снимался сразу после `postLoadDelay`, до окончания fade-out. На быстрой сцене активация успевала произойти при `alpha ≈ 0.6…0.8`, и кадр новой сцены просвечивал сквозь шторку; кроме того, после `isLoading = false` HUD/IMGUI успевали проявиться под ещё не убранной плашкой.

**Исправление (`Core/SceneLoader.cs`, `Boot.unity` не менялся).**

| Шаг | Поведение |
|---|---|
| Клик | `ShowCurtainImmediately()`: `SetActive(true)`, `alpha = 1`, `blocksRaycasts = true`, `sortingOrder = 30000` + `overrideSorting` **до** `LoadSceneAsync` |
| Загрузка | `AssertCurtainOpaque()` каждый кадр прогресса и каждый кадр активации |
| После активации | одна выдержка `postActivationHold = 0.9 с` через `WaitForSecondsRealtime` (старое `postLoadDelay = 1.5 с` из Boot **не суммируется**, оставлено только фолбэком) |
| Ожидание бункера | `WaitForBunkerRestore()` (≤ 3 с) — тоже под шторкой |
| Уход | fade-out 0.2 с, затем `alpha = 0`, `blocksRaycasts = false` и только теперь `isLoading = false` |
| Защита | `operationId` (старый `finally` не гасит новую шторку), `SceneManager.sceneLoaded` пере-выставляет альфу и сортировку |

### 26.4 Прочее, найденное и исправленное

| Приоритет | Находка | Решение |
|---|---|---|
| P2 | `FirstMission(Forest)`: у `btrWithCopeCage` и `Himers` были пустые `wreckFireVFX/wreckSmokeVFX` — подбитая техника **не горела** (в `PreparingDemo` огонь был) | назначен `VFX_Fire_01_Medium_Smoke` (`wreckBurnScale 1.10`, `wreckBurnOffset (0, 0.9, 0)`, `wreckBurnLifetime 14`) |
| P2 | Плашка субтитров рисовалась поверх паузы/крэша/дебрифа | сиблинг-порядок исправлен (см. §26.1) |
| P3 | `MissionHud` возвращается на кадр позже после `ResumeGame()` (`SetHudVisible(true)` до перехода FSM в `Gameplay`) | не правилось: один кадр без HUD, через кадр `alpha = 1` |
| — | `VehicleHealth.OnModuleHit` не клампит HP (`250 → -50`) | не правилось: значение участвует только в сравнениях `<= 0` |
| — | В `FirstMission` `MissionUIManager.crashPanel = null` | не баг: поражение идёт через `Debrief` (§25.1) |

### 26.5 Проверки (Play Mode, 04.12.2026)

| Проверка | Результат |
|---|---|
| Компиляция | **0 ошибок** |
| `Missing Script` по двум сценам | **0** |
| Покадровый замер шторки, 5 переходов (`MainMenu → Bunker → PreparingDemo → FirstMission → Bunker → FirstMission`) | **0 кадров с `alpha < 1` до активации**; выдержка поверх новой сцены **0.99–1.19 с**; fade-out 0.15–0.2 с; финал `alpha = 0` |
| Субтитры `FirstMission(Forest)` | сообщение об уничтожении БТР: `panel = ON`, текст активен, `chars > 0`; скриншот — **5525 ярких пикселей** в области текста |
| Субтитры `PreparingDemo` | `chars = 50`, скриншот — **3989 ярких пикселей**; на старте сцены `panel = false`, `text = false`, текст пуст |
| Отклик по попаданию | `ПОПАДАНИЕ · БТР · прочность 60 %` (hp 160/250), `chars = 32`, плашка видна |
| `MissionHUD` | `0 / 2 · УДАР: БТР ПРИКРЫТИЯ` → `1 / 2 · ПОГОНЯ: РСЗО`; `УДАРНЫЕ 4 / 4 · РАЗВЕДЧИК`; на паузе `alpha 0`, `timeScale 0` |
| Победа | обе машины уничтожены → `awaitingDebrief = true`, `2 / 2`, `MissionVictoryPrompt alpha = 1.00`, `ConfirmDebrief()` → `Debrief` + «МИССИЯ ВЫПОЛНЕНА» |
| Поражение | 4 ударных борта уничтожены → через ~2 с `Debrief`, `Failed`, «МИССИЯ ПРОВАЛЕНА» |
| «Повторить» / «Вернуться в бункер» | повтор из дебрифа `FirstMission` → снова `FirstMission(Forest)` (4/4 борта, `destroyed 0`); повтор из дебрифа `PreparingDemo` → `PreparingDemo`; возврат → `Bunker(main)`, `timeScale 1` |
| `WreckBurnVfx` | огонь на `potujnojet` (11 систем), на `btrWithCopeCage` и `Himers`; `DestroyAll()` убирает за 1 кадр (`1 → 0`) |
| Консоль | **0 ошибок**; варнинги только сторонние (`WindowsMediaFoundation`, шейдеры деревьев `Nature/Soft Occlusion`, `Sub-emitters may not use stop actions` от префабов взрывов — не от `WreckBurnVfx`, проверено с очищенной консолью) |
| Временные файлы | `Temp/QA_Stage3/` со скриншотами удалены |

**Не тронуто:** `MainMenu.unity`, `Bunker(main).unity`, `Boot.unity`, `ProjectSettings/ProjectSettings.asset` (D3D11), `Packages/*`, `ProgressPolicy.PersistProgress = false`, `FpsCounterHud`, стиль `MissionHUD`, физика дронов, префабы и аудиосистема.

---

## 27. `FirstMission(Forest)`: ранний отъезд РСЗО, ложный провал и баланс (09.12.2026)

### 27.1 Симптом

Игрок первым ударным дроном снял с БТР ~48 % прочности, и **сразу после этого РСЗО начала уезжать**, хотя БТР был жив. На добивание БТР ушло ещё 2–3 борта, а в момент его уничтожения игра **мгновенно** выдала «МИССИЯ ПРОВАЛЕНА», хотя у игрока оставался ударный борт.

### 27.2 Причина

| # | Находка | Место |
|---|---|---|
| 1 | Отступление РСЗО запускалось **таймером залпа**, а не гибелью БТР: `HimarsStrike.FireAndRetreatSequence()` ждал `waitBeforeFiring 10 с` + 4 ракеты × `10 с` и вызывал `himarsPatrol.StartRetreat(15)` | `HimarsStrike.cs:60-64` (до правки) |
| 2 | Вызов директора после гибели БТР был **no-op**: `StartRetreat` начинался с `if (!IsFinished) return;`, а `IsFinished` к этому моменту уже был сброшен автономным отступлением (или ещё не выставлен, если БТР убили раньше) | `VehiclePatrol.cs:520` |
| 3 | Скорость отхода из директора (`himarsRetreatSpeed = 25`) поэтому **никогда не применялась** — работало 15 из `HimarsStrike` | сцена, `Himers` |
| 4 | Точка выхода `(738, 14.47, 1608)` совпадает с началом маршрута (WP0 = `(732.3, 1602.6)`, 7.9 м), а проверка провала идёт только в фазе «погоня» | `AmbushMissionDirector.MissionSequence` |

Итог: к моменту гибели БТР (обычно через 3+ минуты) РСЗО уже стояла в зоне выхода, и первый же кадр фазы «погоня» фиксировал провал. Тайминги «как было»: патруль ~60 с → залп 50 с → отход 1.15 км при 15 м/с ≈ 77 с ⇒ **провал на ~185–190 с** без всякого участия игрока.

Побочно: баланс. У БТР (250 HP, 13 модулей с долями урона в корпус 0.1…1.0) попадание в **мангал** (модуль `Armor`, доля 0.1) давало лишь ~35–60 урона корпусу, а повторный удар в уже выбитый модуль не наносит корпусу ничего (`VehicleModule.TakeDamage` → `if (isModuleDestroyed) return;`). При 4 ударных бортах и необходимости ещё и РСЗО (1 борт) миссия была фактически непроходимой при атаке сверху.

### 27.3 Исправление

| Область | Что сделано |
|---|---|
| `HimarsStrike` | Убран автономный `StartRetreat` (и поле `himarsRetreatSpeed`). Залп прерывается `yield break`, если РСЗО отступает или уничтожена — ракеты больше не летят с уезжающей машины |
| `VehiclePatrol.StartRetreat` | Отступать можно с любого места маршрута: индекс после `Array.Reverse` = `clamp(n − passedIndex, 1, n−1)`; `IsRetreating` делает вызов идемпотентным (защита от двойного разворота); `stopAtLastWaypoint = true` — отход заканчивается на точке выхода |
| `AmbushMissionDirector` | `TrackStrikeDepletion()`: причина провала по бортам пишется **только после 2-секундного grace** (как у `MissionController`) и только если РСЗО цела; `EndMission(false)` пишет `MissionContext.LastFailureReason`, текст «РСЗО покинула район», дебриф через 5 с; `WatchHimarsFiringPosition`/`TryReportHimarsFiringPosition` молчат во время отхода; причина прошлого прогона сбрасывается в `Start()` |
| `MissionContext` + `DebriefController` | Новое `LastFailureReason` и строка `Причина: …` в статистике дебрифа (только при `Failed`; в `PreparingDemo` строки нет) |
| Сцена | БТР `totalHealth` 250 → **120**; `himarsRetreatSpeed` 25 → **12**; `waitBeforeFiring` 10 → **3**; `delayBetweenRockets` 10 → **1.5**; РСЗО осталась 200 HP. `rocketVFX` не назначался: единственный подходящий по имени префаб — legacy `RocketTrail` из ParticlePack под Built-in шейдеры (в URP дал бы «розовые» квады), это хуже, чем тихий пуск |

**Баланс после правок:** БТР — 1 борт (корпус/башня) … 3 борта (атака на мангал), РСЗО — 1 борт ⇒ **2–4 из 4**, запас 0–2 на промахи. Окно погони: 1.15 км при 12 м/с ≈ **96 с**, перелёт дрона на этой дистанции ~20–40 с.

### 27.4 Проверки (Play Mode, 09.12.2026)

| # | Сценарий | Результат |
|---|---|---|
| 1 | Удар по БТР без уничтожения (120 → 60 HP) + **полный залп** РСЗО | `IsRetreating = false`, РСЗО стоит на огневой позиции, провала нет, HUD «УДАР: БТР ПРИКРЫТИЯ» |
| 2 | Уничтожение БТР | в следующем кадре `BtrDestroyed = true`, `ChasePhase = true`, `IsRetreating = true`, `speed = 12.00`, дистанция до выхода 1162 → 1122 м (едет назад), титр «БТР УНИЧТОЖЕН! …» |
| 3 | Уничтожение отступающей РСЗО | `AwaitingDebrief = true` (свободный осмотр), `MissionVictoryPrompt` создан; `ConfirmDebrief()` → `Debrief`, «МИССИЯ ВЫПОЛНЕНА», `2 / 2`, **строки «Причина» нет** |
| 4 | Намеренное упускание РСЗО | титр «МИССИЯ ПРОВАЛЕНА: РСЗО покинула район.», `LastFailureReason = «РСЗО покинула район и вышла из зоны перехвата»`, дебриф: `МИССИЯ ПРОВАЛЕНА` + `Причина: …` |
| 5 | Потеря всех 4 ударных бортов (цели целы) | причина и титр появляются **не мгновенно**: сразу после потери `LastFailureReason = null`; через 2.02 с — «Ударные борта исчерпаны, цели остались непоражёнными», `Failed`, строка в дебрифе |
| 5b | Последний борт уничтожил РСЗО **и погиб сам** | `LastFailureReason` остаётся `null`, `strikeDepletedReported = false`, ложного титра провала нет, миссия засчитана **победой** (`AwaitingDebrief`) |
| 6 | Гибель БТР **до** прибытия РСЗО на позицию | `IsRetreating = true` (старый код игнорировал вызов), `currentWaypointIndex = 70`, массив развёрнут (`wp0` = бывшая последняя точка), скорость 12 |
| 7 | Регресс `PreparingDemo` | `Missing Script = 0`, `TrainingManager` стартует `Chapter1_Basics / StartMotor`, `MissionController.failWhenNoStrikeDrones = false`, HP целей 150 / 100 / 5000 — без изменений, `LastFailureReason = null` |
| 8 | Консоль | **0 ошибок, 0 исключений**; ровно один лог `[Himers] НАЧИНАЕТ ОТСТУПЛЕНИЕ!` (двойного разворота нет); варнинги только сторонние (шейдеры деревьев `Nature/Soft Occlusion`); `Missing Script` по обеим сценам — **0** |

Компиляция: **0 ошибок** (только прежние предупреждения CS0618 про `FindFirstObjectByType`/`FindObjectsByType`, включая существовавшие до правок вызовы в `AmbushMissionDirector`).

**Не тронуто:** сцены `Boot.unity`, `MainMenu.unity`, `Bunker(main).unity`, `PreparingDemo.unity`; `ProjectSettings/ProjectSettings.asset`; `Packages/*`; физика полёта (PID, скорость, инерция); `ProgressPolicy.PersistProgress = false`; `FpsCounterHud`; стиль `MissionHUD`/`SubtitlePanel`; аудиосистема; префабы моделей и `btrWithCopeCage.prefab` (ХП БТР по-прежнему правится override-ом в сцене); `Mission2.asset` (4 ударных борта осталось).



---

## 28. Сохранения игры, «ПРОДОЛЖИТЬ / НОВАЯ ИГРА» и второй звонок командира (09.12.2026)

Задача: включить и достроить систему сохранений (прогресс, сюжет, время бункера) и добавить второй сюжетный звонок командира, который открывает `FirstMission(Forest)`.

### 28.1 Что сделано

| Область | Изменение |
|---|---|
| Персистентность | `ProgressPolicy.PersistProgress = true`; в сцене `Bunker(main)` у `BunkerStoryProgress` включён `persistProgress` |
| Координатор сохранений | Новый `Assets/Scripts/Data/GameSave.cs`: `SaveAll()`, `HasSave()`, `ResetAllProgress()`, ключи `BunkerSave.Exists/Schema`, флаг `SessionActive` (не даёт создать сейв из главного меню на чистом запуске) |
| Сюжет | `BunkerStoryProgress`: новые флаги и ключи `BunkerStory.CombatBriefingDone`, `AcknowledgedDay`, `BriefingAcknowledged`, `CombatAck`; ленивая загрузка `EnsureSessionLoaded()` в статических геттерах; `HasStoredStory()`, `DeleteAllStoredKeys()`, `SaveSession()` |
| Время бункера | `BunkerTimeManager`: `BunkerTime.AbsoluteMinutes`, `SaveSession()`, `ResetPersistedTime()`, восстановление с пересчётом индекса утра; `BunkerTimeTicker` пишет прогресс раз в 12 с, на `OnApplicationPause(true)`, `OnApplicationQuit` и `sceneUnloaded` |
| Точки сохранения | после сна (`BunkerBedInteractable`), в конце миссии (`MissionController.EndMission`), в дебрифе (в бункер / в меню / повтор), при выходе из паузы (`BunkerPauseController.ExitToMainMenu`) |
| Миссии | `MissionDefinition.requiresCombatBriefing` (+ `1` в `Resources/Missions/Mission2.asset`), `ProgressService.UnlockMission(id)`, гейт в `IsUnlocked()`, текст «ДОЖДИТЕСЬ ЗВОНКА КОМАНДИРА В БУНКЕРЕ» в `MissionDetailsPanel` |
| Второй звонок | `BunkerWalkieTalkieEvent`: `WalkieCallStage { None, IntroBriefing, CombatBriefing }`, `combatBriefingLine` (2 строки, 7 с), `combatCallDelay = 1.5` с, `CombatCallRoutine()`, `IsCombatBriefingFinished` |
| Субтитры | `briefingLine.text` — две строки с `\n`, `duration = 7`; плашка `StorySubtitles` 176 px; `BunkerStorySubtitles.FitPlateToText()` растит плашку под текст, `textWrappingMode = Normal`, `overflowMode = Overflow` |
| Бейдж | `DesktopIconBadge` зажигается и на второй звонок (`IsCombatBriefingFinished` + `IsCombatAcknowledged`), прочитанность сохраняется |
| Главное меню | `MainMenuController`: `continueButton` / `newGameButton` / `playButton`, `RefreshSaveButtons()` (взаимоисключающие наборы), `OnContinueGame()`, `OnNewGame()` с двойным подтверждением, общий `LoadBunker()` |
| Editor | `Assets/Scripts/Editor/MainMenuSaveButtonsBuilder.cs` (`Tools ▸ UI ▸ Build MainMenu Save Buttons`), `Assets/Scripts/Editor/SaveProgressMenu.cs` (`Tools ▸ Reset Save Progress`), расширенный `MissionGateValidator` |

### 28.2 Проверка (Play Mode, 09.12.2026)

| Шаг | Результат |
|---|---|
| 1-й звонок | `briefingLine` — 2 строки, `alpha = 1.00`, `GetPreferredValues = 68` при высоте плашки 176 (обрезки нет), `duration = 7`; после реплики `BriefingDone = true`, создан `progress.json`, записаны `BunkerStory.Day`, `BriefingDone`, `BunkerTime.AbsoluteMinutes` |
| Тренировка | `RecordResult(training_mission, Success)` → `IsCompleted = true`, `totalScore = 175`, но `IsUnlocked(mission_1) = false` (гейт закрыт) |
| Возврат в бункер | `ringing = true`, `CallStage = CombatBriefing`, миссия остаётся закрытой |
| 2-й звонок | Субтитр «Хорош, солдат…\nДля тебя есть задание — пройди первую миссию.» (2 строки), после: `CombatBriefingDone = true`, `unlockedMissionIds = [mission_1]`, ключ `CombatBriefingDone = 1` |
| Перезапуск (Stop → Play) | День 1, часы 09:17 восстановлены (не 06:00), `intro/briefing/combat = true`, рация молчит, миссия открыта, `totalScore` сохранён |
| «НОВАЯ ИГРА» | Первый клик — только подпись «НОВАЯ ИГРА?»; второй — `progress.json` удалён, ключей `BunkerStory.*`/`BunkerTime.*` нет, в бункере день 1, `06:00`, интро и 1-й звонок снова, `totalScore = 0`, миссия закрыта |
| Настройки | `settings.json` не изменился: тот же SHA-256, размер 3084 и mtime |
| Валидатор | `Tools ▸ Missions ▸ 1. Validate Mission Gating`: без тренировки — `false`, с тренировкой без звонка — `false`, с тренировкой и звонком — `true` |
| Консоль | **0 ошибок** |

### 28.3 Известные нюансы

* Сохранение создаётся только при `SessionActive == true`: игрок должен зайти в бункер или миссию. Выход из меню на чистом запуске диск не трогает.
* Отдельной кнопки «Сохранить» нет — пишем автоматически по событиям (см. 28.1).
* Позиция игрока и состояние полёта дрона посреди миссии не сохраняются: «ПРОДОЛЖИТЬ» всегда открывает `Bunker(main)`.
* `BunkerTime.AbsoluteMinutes` хранится как `int` (монотонные игровые минуты) — запаса хватает на годы игры.

