# TheGrowth — архитектура: жизненный цикл игры

Часть детальной спецификации. Короткая версия — `CLAUDE.md` в корне. Связанные файлы:
- [architecture-data.md](architecture-data.md) — модель данных, карты, слоты, сохранения.
- [architecture-logic.md](architecture-logic.md) — исполнение логики (асинхронные команды).
- [architecture-scripting.md](architecture-scripting.md) — команды, `[SerializeReference]`, инспектор скриптов.
- [architecture-presentation.md](architecture-presentation.md) — 3D, карты на сцене, UI/MVVM.
- [architecture-code.md](architecture-code.md) — сборки, папки, конвенции, тесты.
- [prototype-review.md](prototype-review.md) — состояние прототипа и найденные баги.

Статус: согласовано 2026-10-10, уточнено 2026-10-17; кода по этой схеме ещё нет.

## Проблема прототипа

Состояние распределено между `GameManager`, `GameState` (сам грузит локации), `LocationManager`, `ExpeditionManager` и статикой (`Game.Container`, `Game.BaseContext`, `PersistentState.Active`). Три разных пути старта (`StartNewGame`, `TryLoadLastGame`, `LoadGame`) с разным порядком действий. Переходы между локациями — `async void` с параллельными Unload/Load. Подробности — [prototype-review.md](prototype-review.md).

## Решение: явный автомат состояний + сессия

```
Boot ──► MainMenu ◄────────────────┐
             │ NewGame / LoadGame  │ ExitToMenu
             ▼                     │
         ┌─ Session ───────────────┴────────────┐
         │  Loading ──► Hub ◄──► Expedition     │
         │              (через Transition)      │
         │  Dialogue — оверлей поверх Hub/Exp.  │
         └──────────────────────────────────────┘
```

### Сцены (решено 2026-10-17)

- **`Main`** — постоянная стартовая сцена: `GameStarter` (точка входа, слой Game), корень UI, EventSystem. Главное меню — UI-слой на ней (отдельная 3D-сцена меню — позже, если понадобится).
- Остальные сцены грузятся additive.
- **Хаб** — одна сцена с комнатами. Хабов может быть несколько для разных периодов игры (туторный хаб — с отключённой частью переходов); хаб — локация, как экспедиции.
- **Экспедиции** — сцена на локацию (локации разнообразные). Вместо жёсткой сетки — множество слотов, по умолчанию расставленных сеткой (переработка эвалуаторов и связей слотов — T057).

### Связь сцены с кодом: `LocationRoot` (решено 2026-10-17)

- У каждой сцены локации ровно один корневой компонент `LocationRoot` на корневом объекте сцены (вешать скрипты на сам ассет сцены Unity не умеет). Ссылок на объекты сцены в нём нет: системы локации находят нужное под корнем (`SlotView`, `CameraArea`). Камеры в сцене нет, её создаёт `LocationAreas` (T123). Валидатор проверяет, что он есть и он один.
- После загрузки сцены `GameFlow` берёт `LocationRoot` из корневых объектов сцены (без поиска по всем сценам), создаёт `LocationScope` и передаёт ему.
- Компоненты сцены, которым нужны зависимости, реализуют интерфейс (`ILocationBehaviour`). Корень находит их под собой, включая неактивные, инжектит и инициализирует в определённом порядке. Порядок явный, неактивные объекты инициализируются вместе со всеми, статики нет.
- `WidgetBase` (инжект в `Awake` из статического контейнера) и `InjectedMonoBehaviour` из GeekyHouse (контейнер по имени сцены) не используются.

### Области жизни (scopes) и контейнеры

Используется существующий `Container` (поддерживает `Parent`). Три уровня:

| Scope | Живёт | Содержимое |
|---|---|---|
| Global | всё время работы приложения | `GameFlow`, `SceneService`, `SaveService` (IO, слоты), `SettingsService`, `AudioService`, `UIRoot`/`UIManager`, `InputService` |
| Session | от NewGame/LoadGame до ExitToMenu | системы модели: `CardRegistry`, `SlotSystem`, `StorySystem`, `QuestSystem`, `VariablesSystem`, `CraftSystem`, `ExpeditionSystem`, `ScriptRunner`, `Rng` |
| Location | пока загружена сцена локации | презентеры сцены: `LocationAreas` (камера и рука), привязка `SlotView`, `CardViewPool`, `CardInteraction` |

Правила:
- Объект живёт в самом узком scope, где он нужен. Всё сессионное уничтожается вместе с сессией.
- Нет статики для игрового состояния. `Game.Container`, `Game.BaseContext`, `PersistentState.Active`, статические словари UI-групп — удаляются.
- Каждый scope владеет `CancellationTokenSource`. Все асинхронные операции (анимации, загрузки) берут токен своего scope. Выход из scope отменяет всё, что к нему относится.

### GameFlow

Единственный владелец переходов. Никто, кроме него, не грузит и не выгружает сцены, не создаёт и не уничтожает сессию, не меняет активную локацию. Команды (`GoToLocation`, кнопки хаба) отправляют запрос, а не выполняют переход.

- Запросы (`IFlowRequest`) ставятся в очередь. Переходы выполняются строго по одному.
- На время перехода ввод заблокирован, показывается экран загрузки; раздача карт экспедиции видна игроку (`GameFlow.RevealLocation`, T097).
- Состояние (`FlowState`): `Boot`, `MainMenu`, `Loading`, `Hub`, `Expedition`. Оверлеи: `IsDialogueActive`, `IsPaused` (флаги, не состояния автомата).

Набор запросов:

| Запрос | Из состояний | Действия |
|---|---|---|
| `NewGameRequest` | MainMenu | создать сессию из пустого `SaveGame` → `OnGameStarted` (T129; кроме Play из сцены экспедиции) → `StorySystem.Start(GameConfig.StartStep)` → войти в стартовую локацию |
| `LoadGameRequest(slot)` | MainMenu, Hub, Expedition | при наличии сессии — выгрузить локацию и уничтожить сессию → прочитать слот → создать сессию → войти в сохранённую локацию |
| `EnterLocationRequest(locationId)` | Hub, Expedition | выгрузить текущую локацию → загрузить новую → поднять location scope |
| `StartExpeditionRequest(locationId)` (2026-11-05, T077) | Hub | проверить выбор (ссылки на героя и способности, architecture-data.md) → выгрузить хаб → загрузить сцену экспедиции → location scope → `ExpeditionSystem.Start` (раскладка) → `OnExpeditionStarted` |
| `LeaveExpeditionRequest` (2026-11-05, T077) | Expedition (экспедиция закончена) | `OnExpeditionEnded` → выгрузить экспедицию → войти в хаб, из которого стартовали (`LocationSystem`, в сейве; нет — стартовая локация) |
| `ExitToMenuRequest` | Hub, Expedition | выгрузить локацию → уничтожить сессию → MainMenu |
| `QuitRequest` | любое | как ExitToMenu, затем `Application.Quit` |

Порядок выгрузки локации: отменить токен location scope (останавливает скрипты и анимации) → `Dispose` location-контейнера (презентеры отписываются, вьюхи возвращаются в пулы) → `UnloadSceneAsync`. Порядок загрузки — обратный.

### Session

Сессия = объект + дочерний контейнер. Создаётся только одним путём:

```
CreateSession(SaveGame save)
    container = new Container(global, "Session")
    SessionBuilder.Register(container)   // все системы модели, без сцены
    container.Init()
    foreach ISaveable по LoadOrder → Read(save)   // секции нет → значения по умолчанию
    foreach ISessionReady → OnSessionReady()      // разрешение ссылок между системами
```

- Новая игра = `CreateSession(SaveGame.Empty)` + `StorySystem.Start(startStep)`.
- Загрузка = `CreateSession(SaveService.Read(slot))`.
- Сессия всегда одна (решено 2026-10-20): новая создаётся только после уничтожения старой. Данные, нужные между сессиями, живут в области выше (Global).
- Отличие только в источнике данных и одном вызове старта сюжета. Класс багов «в новой игре работает, после загрузки нет» исключён конструкцией.
- `SessionBuilder` живёт в сборке Model и используется и игрой, и headless-тестами.
- Реализация (T060): `LifetimeScope` (Architecture) — контейнер + токен отмены, дочерние области отменяются вместе с родителем; порядок `Dispose`: отмена токена → дочерние области → контейнер. `Session : LifetimeScope` (Model, namespace `TheGrowth.Model`), `Session.Create(parent, configure)`: `SessionBuilder.Register` → `configure` (заглушки в тестах) → `Init` → `ISessionReady`. Чтение сейва (E02) встаёт между `Init` и `ISessionReady`. Интерфейсы-хуки (`ISessionReady`, будущий `ISaveable`) не наследуют `ISharedInterface` — иначе контейнер регистрировал бы их ключом. `LocationScope` строится так же, от сессии.
- **`EventBus`** (T052, 2026-10-21) — экземпляр в глобальном контейнере, инжектится; статического экземпляра и флагов нет (у прототипа своя копия шины). Событие без подписчиков никуда не уходит; рассылка — по снимку подписчиков. Шина одна на игру: подписчики сессии отписываются сами (у VM — через `AddTo`).
- **`ILifetime`** (решено 2026-10-18): каждая область кладёт в свой контейнер объект с её токеном отмены; система инжектит `ILifetime` и получает токен той области, где сама зарегистрирована. Токены не передаются параметрами и область целиком не инжектится.
- `Dispose` систем в контейнере — в порядке, обратном регистрации (решено 2026-10-18): поздние системы обычно зависят от ранних.

### Сохранение — запрос к `GameFlow` (решено 2026-10-17)

- Сохранение — `gameFlow.Request(new SaveGameRequest(slot))`, и для ручного сохранения, и для автосейва, и для команды `autosave` в скрипте. Запрос ждёт ближайшей точки сохранения (`CanSave`), затем сохраняет. Ввод на время ожидания не блокируется.
- Автосейв при выходе в меню и из игры, если можно сохраниться. Выход из приложения откладывается до конца записи (`Application.wantsToQuit`).

- Реализация (T065, 2026-10-19): сохранения — отдельная очередь `GameFlow`, в очередь переходов не попадают. Ждущее сохранение исполняется при `CanSave` в трёх случаях: сразу при запросе, после конца очереди переходов, по событию `ScriptRunner.BecameIdle`. Снимок состояния — синхронно в этот момент, запись — асинхронно. Переход, запрошенный скриптом, выполняется, пока сохранение ждёт конца этого скрипта. Скрипт не может ждать собственного сохранения. Сессия уничтожена до точки сохранения — ждущие сохранения завершаются без записи.
- Действие игрока, которое запускает несколько скриптов подряд, должно само считаться активностью — иначе сохранение встанет между скриптами (учесть в E03/E06).
- Автосейвы: выход в меню и из игры — сразу, до выгрузки, если сессия в точке сохранения (`IsAtSavePoint` = `CanSave` без условия перехода); вход в хаб через `EnterLocationRequest` — после перехода (с T077 — скриптом `OnHubEntered: autosave` в `Game.script`, см. «Реализация (T077)»). После новой игры и загрузки автосейва нет.
- Выход из приложения: первое закрытие окна откладывается (`Application.wantsToQuit`) до `QuitRequest` — автосейв, выгрузка, конец записи, `Application.Quit`; повторное не откладывается.
- `LoadGameRequest`: сначала полное чтение и проверка архива (meta и все секции); ошибка — лог, состояние не меняется. Ошибки после уничтожения старой сессии (версия секции новее кода, нет шага миграции, сцена) — возврат в главное меню.
- Точка расширения E12: `CanSave` учитывает `!IsDialogueActive || IsDialogueWaitingForPlayer`.
- Ошибка загрузки (T067): `GameFlow.LoadFailed(LoadGameFailure { SlotId, Kind, ReturnedToMenu })` — и до, и после уничтожения старой сессии; `UIFlowAdapter` показывает всплывающее окно. `GameFlow.ConfigureSession` — хук `configure` для `Session.Create` (сессионный наблюдатель UI).

### Точки сохранения

Сохранение разрешено, только когда `GameFlow.CanSave == true`:
- нет активного перехода;
- нет активных командных скриптов, кроме: диалог, который ждёт игрока (выведена реплика, открыт выбор или ввод текста) — см. architecture-dialogs.md.

Автосейв (пересмотрено 2026-11-04, T077; таймер — 300 с в `GameConfig`, считает только в Hub и Expedition без паузы, любое сохранение сбрасывает). В коде — только системный: по таймеру (интервал в конфиге; запрос ждёт точки сохранения, поэтому таймер безопасен — в прототипе `AutosaveManager` сохранял посреди перехода) и при выходе в меню и из игры. Остальное (вход в хаб, смена шага, конец экспедиции, конец хода) — скриптами: игровое событие + команда `autosave` (architecture-scripting.md, «Игровые события в скриптах»); команда разрешена в любых скриптах. Слоты и ротация автосейвов — в [architecture-data.md](architecture-data.md).

### Запуск из любой сцены в редакторе (решено 2026-10-17, T058)

- Переключатель «Run as game» в тулбаре рядом с Play (решено 2026-10-19, T064): включён — Play начинается с `Main` (`EditorSceneManager.playModeStartScene`); выключен — обычный Play Unity открытой сцены. Хранится в `UserSettings` проекта (не в VCS), по умолчанию включён.
- Пресет экспедиции (T111): рядом с «Run as game» — выпадающий список пресетов локации открытой сцены (`ExpeditionPresetToolbar` — `MainToolbarDropdown`); нет открытой локации экспедиции или пресетов — неактивен, `No presets`. Выбор — отдельно для каждой локации, в `UserSettings` (`ExpeditionPresetSelection`); не выбран или удалён — первый из списка (`LocationModel.FindPreset`). Пресет выбирается по ID: копия с тем же ID не выбирается, инспектор показывает, что ID занят.
- Сборка стартует с `Main` (первая сцена Build Settings).
- Если была открыта сцена локации — создаётся новая сессия, к ней применяется пресет и игра входит в эту локацию.
- Пресет — отдельный конфиг `StoryStep`, настраивающий игру под локацию (карты, переменные, шаг сюжета).

## Реализация (T061, 2026-10-18)

Код: `Code/Game/Flow/` (`GameFlow`, запросы), `Code/Game/Scenes/` (`ISceneService`), `Code/Game/Bootstrap/` (`GameStarter`), `Code/Model/Locations/` (`LocationModel`, `LocationScope`), `Code/Presentation/Locations/` (`LocationRoot`, `ILocationBehaviour`), `Code/Architecture/Input/` (`InputService`), `Code/UI/Loading/` (`ILoadingScreen`). Сцены: `Scenes/Main.unity`, `Scenes/Locations/TestLocation.unity`. Конфиги: `Content/Game/GameConfig.asset` (стартовая локация; вместо `RootConfig` прототипа), `Content/Locations/`.

- `GameFlow(global, config)` — глобальная область передаётся конструктором: только он создаёт дочерние области. `UniTask Request(IFlowRequest)` завершается после обработки и не бросает.
- `IFlowRequest { bool IsAllowedIn(FlowState); UniTask ExecuteAsync(GameFlow, CancellationToken) }`. Недопустимый в текущем состоянии запрос пропускается с предупреждением. `NewGameRequest` разрешён и из Boot (для Play из сцены).
- Блокировка ввода — один раз на всю очередь запросов. Экран загрузки показывается перед каждым запросом и при возврате в меню после ошибки: предыдущий шаг мог открыть локацию (`RevealLocation`).
- Скрипты и локация (T097): хуки карт и ход экспедиции связаны с токеном загруженной локации (`LocationSystem.Scope`, задаёт `LocationScope.Create`): выгрузка останавливает их и остаток хода, новые хуки до входа в следующую локацию не выполняются. Остальные скрипты сессии (события, шаги сюжета) переживают смену локации.
- `ISceneService.LoadAdditiveAsync` возвращает корневые объекты сцены (в тестах — объекты в памяти).
- `LocationRoot` регистрируется в контейнере локации; `Initialize` вызывается из `configure` в `LocationScope.Create`; инжект и `OnLocationInit` — при `Init` контейнера, `OnLocationDispose` — в обратном порядке через `Dispose` контейнера после отмены токена.
- `InputService` — Architecture (понятий игры нет); `ILoadingScreen` — UI (Game использует сверху вниз); `LocationModel`, `LocationScope` — Model; `GameConfig` — Game.
- Play из любой сцены: `PlayModeStart` (редактор) пишет ID локации открытой сцены в `SessionState` (при включённом «Run as game», `RunAsGameToolbar` — `MainToolbarToggle`); `GameStarter` под `#if UNITY_EDITOR` вызывает делегат `EditorStartHook.CreateRequest`; `EditorStartHook.SavesFolder` — папка сохранений вместо папки игрока (PlayMode-тесты, T068). Несохранённая сцена и сцена PlayMode-тестов запускаются как есть. Для локации `PlayModeStart.CreateStartRequest` передаёт в `NewGameRequest` и ID выбранного пресета экспедиции. Пресет шага сюжета встанет между созданием сессии и входом в локацию.
- E02 (сделано в T065): `CreateSession(SaveGame)`; загрузка — в очереди переходов, сохранение — в своей очереди, без блокировки ввода и экрана загрузки.

## Реализация (T077, 2026-11-14)

Код: `Code/Game/Flow/Requests/` (`StartExpeditionRequest`, `LeaveExpeditionRequest`, изменены `EnterLocationRequest`, `NewGameRequest`), `Code/Game/Flow/GameFlow.cs` (операции экспедиции, `IAutosaveRequests`, событие `Saved`), `Code/Game/Flow/GameConfig.cs`, `Code/Game/Saves/AutosaveTimer.cs`, `Code/Game/Bootstrap/GameStarter.cs`. Выбор для экспедиции, последний хаб — architecture-data.md; игровые события, `autosave` — architecture-scripting.md. Контент: `Content/Locations/TestHub.asset` + `Scenes/Locations/TestHub.unity` (стартовый хаб, в Build Settings), `TestLocation` — экспедиция, `Content/Scripts/Game.script`. Тесты: `Tests/EditMode/Flow/ExpeditionFlowTests.cs`, `GameFlowSaveTests.cs` (команда `autosave`, таймер), `Tests/PlayMode/Flow/MainSceneTests.cs`.

- **`StartExpeditionRequest(locationId)`** — только из Hub. Проверки до любых изменений — в модели (`LoadoutSystem.CanStartExpedition`): локация — экспедиция, выбор готов (герой выбран, герой и способности в инвентаре), проверки `ExpeditionSystem.CanStart` (экспедиция не идёт и её слотов нет, герой — живая карта, у локации есть поле; ими же проверяет `ExpeditionSystem.Start`). Нарушение — предупреждение `[Flow] ... refused: <причина>`, состояние не меняется. Неизвестный ID локации — исключение, как у `EnterLocationRequest` (возврат в меню). Порядок: Loading → выгрузить хаб → загрузить сцену экспедиции (`LoadLocationAsync`: `LocationSystem.Enter`, область локации, состояние Expedition) → `LoadoutSystem.StartExpedition(location)` (`ExpeditionSystem.Start` с героем и способностями выбора) — раскладка и `OnExpeditionStarted` одним запуском кода исполнителя. Хаб старта запоминать отдельно не нужно: `LocationSystem.Enter` хаба уже записал его в `LastHub`. Ошибка раскладки после загрузки сцены (контент) — как любой переход: возврат в меню. Отправляет команда `start expedition` (T131).
- **`LeaveExpeditionRequest`** — только из Expedition и только при `ExpeditionSystem.IsActive == false`, иначе предупреждение и отказ. Смена локации на хаб возврата (`GameFlow.GetReturnHub`: `LocationSystem.LastHub`; нет — `GameConfig.StartLocation`, лог).
- **Смена локации** — `GameFlow.ChangeLocationAsync` (T106), её вызывают `LeaveExpeditionRequest` и `EnterLocationRequest`: Loading → `OnExpeditionEnded`, если итог экспедиции ждёт игрока (`ExpeditionSystem.ConfirmEnd`) → выгрузка → загрузка → `OnHubEntered` у хаба. Скрипты событий переход ждёт, их ошибки его не прерывают; идут под экраном загрузки, поэтому диалог в `OnExpeditionEnded` потребует отдельного решения (E12).
- **`EnterLocationRequest`** — автосейв входа в хаб убран; после входа в хаб — игровое событие `OnHubEntered`. Вход в локацию экспедиции экспедицию не начинает (состояние Expedition без активной экспедиции; выход — `LeaveExpeditionRequest`).
- **Загрузка**: `GameFlow.GetSessionLocation` — текущая локация сейва — экспедиция, а экспедиция не идёт: итог ждёт игрока (`PendingEnd`, сейв при открытом экране итогов) → сцена экспедиции, снова экран итогов; не ждёт (сейвы до T106, вход через `EnterLocationRequest`) → хаб возврата. `OnHubEntered` при загрузке и новой игре не вызывается (прежнее решение «после новой игры и загрузки автосейва нет»).
- **`NewGameRequest(locationId, presetId)` в локацию экспедиции** (Play из сцены экспедиции с «Run as game»): после создания сессии `DebugExpeditionSetup` (Game) создаёт в инвентаре героя и карты руки пресета (`ExpeditionPreset`, Model; список — `LocationModel.Presets`) и назначает их в выбор; карта, которая не попадает в руку, не создаётся и места не занимает — предупреждение. После входа — тот же `LoadoutSystem.StartExpedition`, без хаба. Пресетов нет, героя нельзя выбрать или `CanStartExpedition` отказал — предупреждение, созданные карты уничтожаются, вход без экспедиции. `LastHub` пуст — выход ведёт в стартовую локацию. `OnGameStarted` не вызывается: карты только из пресета, открытых локаций нет, в том числе после выхода в хаб (T129).
- **События скриптов из запросов** ждутся внутри перехода (как раскладка): `OnHubEntered` — под экраном загрузки, раздача и `OnExpeditionStarted` — на глазах у игрока (T097). Диалог в событии (E12) потребует решения — сейчас так же устроены хуки раскладки.
- **`autosave`**: `GameFlow` реализует `IAutosaveRequests` (Core) — `Request(SaveGameRequest.Autosave())` без ожидания. Автосейв уже ждёт в очереди — второй не ставится, уже пишется — ставится (T106). `OnExpeditionEnded` и `OnHubEntered` при выходе в хаб дают один автосейв, в хабе.
- **Таймер** — `AutosaveTimer` (Game, глобальная область, `GameStarter` тикает в `Update`): интервал `GameConfig.AutosaveInterval` (300 с; 0 — выключен), часы — `Func<double>` конструктора (по умолчанию `Time.realtimeSinceStartupAsDouble`, в тестах — подменные). Время копится только в Hub и Expedition при `!GameFlow.IsPaused`; по истечении — один `SaveGameRequest.Autosave()`, пока он не исполнен — новых нет (`IsPending`). Любое успешное сохранение (`GameFlow.Saved`, ручное и автосейв выхода тоже) обнуляет время; запрос таймера, завершившийся без записи, — тоже (следующая попытка — через интервал); новая сессия (новая игра, загрузка — `GameFlow.SessionCreated`) — тоже (2026-11-22). `IsPaused` выставляет UI (решено 2026-11-22): `SessionUIObserver` держит `IUIFlow.IsPaused` = «окно паузы открыто»; `GameFlow.DestroySession` снимает паузу.
- `GameConfig`: `StartLocation` — `TestHub`; `AutosaveInterval` — в секундах.
- Пресеты `TestLocation` (`Content/Locations/`): `TestLocation_Lucia` (по умолчанию) — Lucia; Vision, Teleport, Talisman; `TestLocation_Stefan` — Stefan; Revolver, Teleport, Talisman. ID пресетов уникальны на весь проект, поэтому имя — с префиксом локации.
- `FlowSceneSetup.CreateAll` создаёт и `TestHub` (сцена: корень с `LocationRoot`, свет, земля; локация типа Hub) и добавляет сцену в Build Settings; `TestLocation` создаётся типом Expedition, с объектом `CameraArea`.

## Набросок кода

Набросок, не финальный API. Стиль — по глобальным правилам (Allman, 4 пробела, guard-if, `#region` без отступа).

```csharp
public sealed class GameFlow : SharedObject
{
    [Inject]
    private SceneService m_Scenes;

    [Inject]
    private SaveService m_Saves;

    [Inject]
    private InputService m_Input;

    private readonly Queue<IFlowRequest> m_Requests = new();
    private bool m_IsProcessing;

    public FlowState State { get; private set; } = FlowState.Boot;
    public Session Session { get; private set; }
    public LocationScope Location { get; private set; }

    internal SaveService Saves => m_Saves;

    // Unity 6 = C# 9: extended property patterns (Actions.IsIdle) недоступны, только вложенные
    public bool CanSave => !m_IsProcessing
                           && Session is { Scripts: { IsIdle: true } }
                           && (!IsDialogueActive || IsDialogueWaitingForPlayer);

    public void Request(IFlowRequest request)
    {
        m_Requests.Enqueue(request);
        if (!m_IsProcessing)
            ProcessAsync().Forget();
    }

    private async UniTask ProcessAsync()
    {
        m_IsProcessing = true;
        using var inputBlock = m_Input.Block(this);

        while (m_Requests.Count > 0)
        {
            var request = m_Requests.Dequeue();
            try
            {
                await request.ExecuteAsync(this);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                await RecoverToMainMenuAsync();
            }
        }

        m_IsProcessing = false;
    }

#region Operations used by requests

    internal async UniTask UnloadLocationAsync()
    {
        if (Location == null)
            return;

        Location.Dispose();
        await m_Scenes.UnloadAsync(Location.SceneName);
        Location = null;
    }

    internal async UniTask LoadLocationAsync(LocationModel model)
    {
        var scene = await m_Scenes.LoadAdditiveAsync(model.Scene);
        Location = LocationScope.Create(Session, scene, model);
        State = model.Type == LocationType.Expedition ? FlowState.Expedition : FlowState.Hub;
    }

    internal void CreateSession(SaveGame save)
    {
        Session = Session.Create(container, save);
    }

    internal void DestroySession()
    {
        Session?.Dispose();
        Session = null;
    }

#endregion
}

public sealed class LoadGameRequest : IFlowRequest
{
    public string SlotId;

    public async UniTask ExecuteAsync(GameFlow flow)
    {
        await flow.UnloadLocationAsync();
        flow.DestroySession();

        var save = await flow.Saves.ReadAsync(SlotId);
        flow.CreateSession(save);

        var location = flow.Session.Get<LocationSystem>().CurrentLocation;
        await flow.LoadLocationAsync(location);
    }
}
```

```csharp
public sealed class Session : IDisposable
{
    private readonly CancellationTokenSource m_Lifetime = new();

    public Container Container { get; }
    public CancellationToken Lifetime => m_Lifetime.Token;

    // Счётчик активных командных скриптов сессии
    public ScriptRunner Scripts => Container.Get<ScriptRunner>();

    public T Get<T>() where T : ISharedInterface => Container.Get<T>();

    public static Session Create(Container parent, SaveGame save)
    {
        var session = new Session(new Container(parent, "Session"));
        SessionBuilder.Register(session.Container);
        session.Container.Init();

        var saveables = session.Container.GetAll<ISaveable>();
        saveables.Sort((a, b) => a.LoadOrder.CompareTo(b.LoadOrder));
        foreach (var saveable in saveables)
            saveable.Read(save.GetSection(saveable.SaveKey));

        foreach (var ready in session.Container.GetAll<ISessionReady>())
            ready.OnSessionReady();

        return session;
    }

    public SaveGame Capture()
    {
        var save = new SaveGame();
        foreach (var saveable in Container.GetAll<ISaveable>())
            save.SetSection(saveable.SaveKey, saveable.SaveVersion, saveable.Write());
        return save;
    }

    public void Dispose()
    {
        m_Lifetime.Cancel();
        Container.Dispose();
        m_Lifetime.Dispose();
    }
}
```

## Связь с остальными частями

- Логика игры (действия игрока, скрипты карт) не знает о `GameFlow`. Команда `GoToLocation` вызывает `IFlowRequests.Request(new EnterLocationRequest(...))` через интерфейс из Model.
- Диалоги: диалоговая система (см. architecture-dialogs.md) выставляет `IsDialogueActive`.
- UI-слои переключаются по смене `FlowState` (см. architecture-presentation.md).
