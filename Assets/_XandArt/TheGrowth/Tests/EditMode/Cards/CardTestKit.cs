using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Events;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Rng;
using TheGrowth.Core.Saves;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Model;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Tests.EditMode.Content;
using TheGrowth.Tests.EditMode.Graphs;
using TheGrowth.Tests.EditMode.Saves;
using TheGrowth.Tests.EditMode.Scripting;
using UnityEditor;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Cards
{
#region Trace

    // Журнал тестовых скриптов карт (система сессии): записи команд trace и запуски, в которых они выполнены
    public sealed class CardTrace : SharedObject
    {
        public readonly List<string> Entries = new List<string>();
        public readonly List<ScriptExecution> Executions = new List<ScriptExecution>();

        public void Add(ScriptContext context, string entry)
        {
            Entries.Add(entry);
            Executions.Add(context.Execution);
        }

        public void Clear()
        {
            Entries.Clear();
            Executions.Clear();
        }

        public override string ToString()
        {
            return string.Join(" | ", Entries);
        }

        public static string Name(Entity card)
        {
            return card?.Model.Id ?? "none";
        }

        public static string Name(Slot slot)
        {
            return slot == null ? "none" : slot.Id.Substring(slot.Id.LastIndexOf('/') + 1);
        }
    }

    /// <summary>
    /// <c>trace [card] текст</c> - "ID конфига: текст", и <c> &lt;- ID</c>, если в контексте есть <c>[covering card]</c>
    /// (видно, что реакция не наследует данные вызвавшего скрипта).
    /// </summary>
    [Script("test_trace", "trace [Card] [Text...]")]
    public sealed class TraceCommand : InstantCommand
    {
        public Evaluator<Entity> Card;
        public string Text;

        protected override void Run(ScriptContext context)
        {
            var covering = context.GetOptional<CoveringCard>()?.Card;
            var suffix = covering == null ? string.Empty : " <- " + CardTrace.Name(covering);
            context.Get<CardTrace>().Add(context, $"{CardTrace.Name(Card.Evaluate(context))}: {Text}{suffix}");
        }
    }

    // trace cards [набор] - "cards: ID,ID" по порядку набора
    [Script("test_trace_cards", "trace cards [Cards]")]
    public sealed class TraceCardsCommand : InstantCommand
    {
        public Evaluator<CardSet> Cards;

        protected override void Run(ScriptContext context)
        {
            context.Get<CardTrace>().Add(
                context,
                "cards: " + string.Join(",", Cards.Evaluate(context).Select(CardTrace.Name)));
        }
    }

    // trace slots [набор] - "slots: a1,b2" по порядку набора
    [Script("test_trace_slots", "trace slots [Slots]")]
    public sealed class TraceSlotsCommand : InstantCommand
    {
        public Evaluator<SlotSet> Slots;

        protected override void Run(ScriptContext context)
        {
            context.Get<CardTrace>().Add(
                context,
                "slots: " + string.Join(",", Slots.Evaluate(context).Select(CardTrace.Name)));
        }
    }

    // trace slot [слот] - "slot: a1", пусто - "slot: none"
    [Script("test_trace_slot", "trace slot [Slot]")]
    public sealed class TraceSlotCommand : InstantCommand
    {
        public Evaluator<Slot> Slot;

        protected override void Run(ScriptContext context)
        {
            context.Get<CardTrace>().Add(context, "slot: " + CardTrace.Name(Slot.Evaluate(context)));
        }
    }

    // Ворота тестовых скриптов (система сессии): wait for gate ждет Open
    public sealed class CardGate : SharedObject
    {
        private readonly Gate m_Gate = new Gate();

        public UniTask Wait(ScriptContext context)
        {
            return m_Gate.Wait(context.Cancellation);
        }

        // Завершить текущие ожидания
        public void Open()
        {
            m_Gate.Open();
        }
    }

    // wait for gate - ждет CardGate.Open (действие или скрипт, который еще идет)
    [Script("test_wait_gate", "wait for gate")]
    public sealed class WaitGateCommand : Command
    {
        public override UniTask Execute(ScriptContext context)
        {
            return context.Get<CardGate>().Wait(context);
        }
    }

#endregion

    /// <summary>
    /// Контент и сессии для тестов скриптов карт без сцены: язык Core + Model (+ <see cref="TraceCommand"/>), теги
    /// (<c>PlayerSpawn</c>, <c>Exit</c>, <c>Hero</c>, <c>Monster</c>, <c>Resource</c>, <c>Obstacle</c>), переменная карты <c>charges</c> и
    /// переменная экспедиции <c>clues</c> (int, по умолчанию 1), тестовая
    /// карта героя <see cref="Hero"/> персонажа <see cref="HeroCharacter"/> (<see cref="HeroScript"/>), конфиги примеров контента
    /// (<see cref="Monster"/>, <see cref="Herb"/>, <see cref="Exit"/>) с текстами скриптов из <c>Content/</c>, общие скрипты <c>Content/Scripts/</c>, тестовые
    /// конфиги со скриптами из теста (<see cref="Model"/>, <see cref="HeroModel"/>, <see cref="AbilityModel"/>), настройки
    /// (<see cref="AddSlotsConfig"/>, <see cref="AddFieldConfig"/>) и конфиги контента проекта (<see cref="ContentModel"/>).
    /// Поле - граф size * size (по умолчанию 3 * 3), построенный здесь (не из ассета):
    /// клетки <c>a1..c3</c> (строки a, b, c, ... сверху вниз, столбцы 1..size слева направо, шаг stepX по X и stepZ по −Z), связи
    /// крестом; <c>a1</c> - <c>PlayerSpawn</c>, последняя клетка (<c>c3</c>) - <c>Exit</c>; отдельная клетка <c>x</c> без связей в
    /// (10, 0, 10). Seed ГСЧ новой сессии - <see cref="DefaultSeed"/>, если не задан другой.
    /// </summary>
    public sealed class CardTestKit : IDisposable
    {
        public const string ContentFolder = ContentRegistryBuilder.ContentRoot + "/Content";

        public const ulong DefaultSeed = 20261104;

        private static ScriptRegistry m_Language;

        private readonly List<ContentAsset> m_Assets = new List<ContentAsset>();
        private readonly List<ScriptFileEntry> m_Scripts = new List<ScriptFileEntry>();
        private ContentRegistry m_Registry;
        private LifetimeScope m_Global;

        public CardTestKit() : this(3, 1f, 1f)
        {
        }

        /// <param name="size">Поле size * size (строк не больше 26).</param>
        /// <param name="stepX">Шаг клеток по X графа (между столбцами).</param>
        /// <param name="stepZ">Шаг клеток по Z графа (между строками, строки - вниз по −Z).</param>
        public CardTestKit(int size, float stepX, float stepZ)
        {
            Content = new ContentTestKit();
            Graphs = new GraphTestKit();

            Tags = Content.Asset<TagDeclarations>("Tags");
            Tags.SetTags(
                new[] { "PlayerSpawn", "Exit", "Hero", "Monster", "Resource", "Obstacle" }.Select(
                    name => new TagDeclaration(name)));
            Variables = Content.Asset<VariableDeclarations>("Variables");
            Variables.SetVariables(new[]
            {
                new VariableDeclaration("charges", VariableScope.Card, VariableType.Int),
                new VariableDeclaration("clues", VariableScope.Expedition, VariableType.Int, "1"),
            });
            m_Assets.Add(Tags);
            m_Assets.Add(Variables);

            HeroCharacter = Character("TestHero");
            Hero = HeroModel("Hero", HeroCharacter, HeroScript);
            Monster = Model("Monster", ReadContent("Entities/Monster.script"), "Monster");
            Monster.VariableList.Add(new EntityVariable("charges", "3"));
            Herb = Model("Herb", ReadContent("Entities/Herb.script"), "Resource");
            Exit = Model("Exit", ReadContent("Entities/Exit.script"), "Exit");
            Script("Monsters", ReadContent("Scripts/Monsters.script"));
            Script("Cards", ReadContent("Scripts/Cards.script"));
            Script("Abilities", ReadContent("Scripts/Abilities.script"));
            Alpha = Model("Alpha", TracerScript);
            Beta = Model("Beta", TracerScript);
            Gamma = Model("Gamma", TracerScript);
            Plain = Model("Plain", null);
            Rock = Model("Rock", null, "Obstacle");
            Poison = Content.Asset<EntityModel>("Poison");
            EntityModelEditing.SetKind(Poison, EntityKind.Modifier);
            m_Assets.Add(Poison);

            Graph = Graphs.Graph("Field");
            var rows = Enumerable.Range(0, size).Select(row => ((char)('a' + row)).ToString()).ToArray();
            for (var row = 0; row < size; row++)
            {
                for (var column = 0; column < size; column++)
                    Graph.SlotList.Add(
                        new GraphSlot($"{rows[row]}{column + 1}", new Vector3(column * stepX, 0f, -row * stepZ)));
            }

            Graph.SlotList.Add(new GraphSlot("x", new Vector3(10f, 0f, 10f)));
            Graph.FindSlot("a1").TagList.Add("PlayerSpawn");
            Graph.FindSlot($"{rows[size - 1]}{size}").TagList.Add("Exit");
            for (var row = 0; row < size; row++)
            {
                for (var column = 0; column < size; column++)
                {
                    var id = $"{rows[row]}{column + 1}";
                    if (column < size - 1)
                        Graph.LinkList.Add(new GraphLink($"h{id}", id, $"{rows[row]}{column + 2}"));

                    if (row < size - 1)
                        Graph.LinkList.Add(new GraphLink($"v{id}", id, $"{rows[row + 1]}{column + 1}"));
                }
            }

            Location = GraphTestKit.Location(Content, "Field", "Field", Graph);
            m_Assets.Add(Location);
        }

        /// <summary>
        /// Скрипт тестовых карт: каждый хук пишет в журнал своё имя (<c>Alpha: OnPlaced</c>, с <c> &lt;- накрывшая</c> в
        /// <c>OnCovered</c> / <c>OnUnCovered</c>).
        /// </summary>
        public static readonly string TracerScript = string.Join(
            "\n",
            CardHooks.All.Select(hook => $"{hook.Name}:\n    trace [active card] {hook.Name}\n"));

        /// <summary>
        /// Скрипт тестового героя <see cref="Hero"/> (по графу, без фигур и хода экспедиции): ход - клетки вокруг на 1 связь с
        /// картами, кроме монстров и препятствий; положили (и при раскладке) - раскрывает карты вокруг на 1 связь и под собой.
        /// Герои контента - <c>Content/Entities/Heroes</c>.
        /// </summary>
        public const string HeroScript =
            "AllowedMoves -> [[slots around [active card] within 1] except [[slots of [[cards tagged Monster] or [cards tagged Obstacle]]] or [free slots]]]\n" +
            "\n" +
            "OnPlacedFirstTime:\n" +
            "    call OnPlaced\n" +
            "\n" +
            "OnPlaced:\n" +
            "    for each card in [cards in [slots around [active card] within 1]]\n" +
            "        reveal [iterating card]\n" +
            "    reveal [card under [active card]]\n";

        // Язык: команды и узлы Core и Model, расширение языка карт, тестовые команды trace
        public static ScriptRegistry Language
            => m_Language ??= ScriptRegistry.Build(
            ScriptRegistry.CollectTypes(new[] { typeof(Command).Assembly, typeof(CardSystem).Assembly })
                .Concat(
                    new[]
                    {
                        typeof(TraceCommand),
                        typeof(TraceCardsCommand),
                        typeof(TraceSlotsCommand),
                        typeof(TraceSlotCommand),
                        typeof(WaitGateCommand),
                    }));

        public ContentTestKit Content { get; }

        public GraphTestKit Graphs { get; }

        public TagDeclarations Tags { get; }

        public VariableDeclarations Variables { get; }

        // Персонаж карты героя Hero
        public CharacterModel HeroCharacter { get; }

        // Тестовая карта героя (тег Hero, компонент героя) со скриптом HeroScript
        public EntityModel Hero { get; }

        public EntityModel Monster { get; }

        public EntityModel Herb { get; }

        public EntityModel Exit { get; }

        // Тестовые карты с TracerScript
        public EntityModel Alpha { get; }

        public EntityModel Beta { get; }

        public EntityModel Gamma { get; }

        // Карта без файла скрипта
        public EntityModel Plain { get; }

        // Препятствие (тег Obstacle) без файла скрипта
        public EntityModel Rock { get; }

        // Модификатор (не карта)
        public EntityModel Poison { get; }

        public GraphModel Graph { get; }

        public LocationModel Location { get; }

        // Реестр контента; после первого обращения конфиги и скрипты больше не добавляются
        public ContentRegistry Registry
            => m_Registry ??= Content.Registry(m_Assets, m_Scripts);

        // Глобальная область: реестр, язык (Language), шина событий, объявления переменных
        public LifetimeScope Global
        {
            get
            {
                if (m_Global != null)
                    return m_Global;

                m_Global = new LifetimeScope("Global");
                var container = m_Global.Container;
                container.Add(Registry);
                container.Add(new ScriptLanguage(Language));
                container.Add(new EventBus());
                container.Add(new InputService());
                container.Add(VariableCatalog.FromContent(Registry));
                container.Init();
                return m_Global;
            }
        }

        // Конфиг карты (как из пресета) с тегами и файлом скрипта script (null - без файла)
        public EntityModel Model(string id, string script, params string[] tags)
        {
            if (m_Registry != null)
                throw new InvalidOperationException("The registry is already built");

            var model = Content.Asset<EntityModel>(id);
            EntityModelEditing.SetKind(model, EntityKind.Card);
            model.TagList.AddRange(tags);
            m_Assets.Add(model);
            if (script == null)
                return model;

            Script(id, script);
            model.SetScript(id);
            return model;
        }

        // Файл скрипта в реестре
        public void Script(string id, string text)
        {
            if (m_Registry != null)
                throw new InvalidOperationException("The registry is already built");

            m_Scripts.Add(Content.Script(id, text));
        }

        // Персонаж в реестре (имя - ID)
        public CharacterModel Character(string id)
        {
            var character = Add(Content.Asset<CharacterModel>(id));
            character.SetDisplayName(id);
            return character;
        }

        // Карта героя персонажа: тег Hero, компонент героя, файл скрипта script (null - без файла)
        public EntityModel HeroModel(string id, CharacterModel character, string script = null)
        {
            var model = Model(id, script, HeroCardSettings.Tag);
            model.ComponentList.Add(new HeroCardSettings(character));
            return model;
        }

        // Карта способности персонажа owner (null - игрока) с зарядами charges
        public EntityModel AbilityModel(string id, CharacterModel owner, string script = null, int charges = 1)
        {
            var model = Model(id, script);
            model.ComponentList.Add(new AbilityCardSettings(owner));
            model.VariableList.Add(new EntityVariable("charges", charges.ToString(CultureInfo.InvariantCulture)));
            return model;
        }

        // Объект сцены с файлом скрипта script (null - без файла)
        public EntityModel SceneObjectModel(string id, string script = null)
        {
            var model = Model(id, script);
            model.ComponentList.Clear();
            EntityModelEditing.SetKind(model, EntityKind.SceneObject);
            return model;
        }

        // Емкость слотов в реестре
        public SlotsConfig AddSlotsConfig(int inventory, int hand)
        {
            var config = Add(Content.Asset<SlotsConfig>("SlotsConfig"));
            config.SetCapacities(inventory, hand);
            return config;
        }

        // Настройки поля в реестре: размер карты (x - ширина, y - длина) и шаг сетки в размерах карты
        public FieldConfig AddFieldConfig(Vector2 cardSize, float gridStep = FieldConfig.DefaultGridStep)
        {
            var config = Add(Content.Asset<FieldConfig>("FieldConfig"));
            config.SetCardSize(cardSize);
            config.SetGridStep(gridStep);
            return config;
        }

        /// <summary>
        /// Конфиг сущности контента проекта (<c>Content/&lt;path&gt;</c>, сам ассет, не копия) и его файл скрипта
        /// <c>&lt;имя&gt;.script</c> рядом - в реестр набора.
        /// </summary>
        public EntityModel ContentModel(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<EntityModel>($"{ContentFolder}/{path}");
            Assert.IsNotNull(model, $"content asset '{ContentFolder}/{path}' not found");
            Add(model);
            if (!string.IsNullOrEmpty(model.ScriptId))
                Script(model.ScriptId, ReadContent(Path.ChangeExtension(path, ScriptSyntax.ScriptExtension)));

            return model;
        }

        // Конфиг в реестр набора (до первого обращения к Registry)
        public T Add<T>(T asset) where T : ContentAsset
        {
            if (m_Registry != null)
                throw new InvalidOperationException("The registry is already built");

            m_Assets.Add(asset);
            return asset;
        }

        // Колода в реестре - колода экспедиции локации Location
        public DeckModel Deck(params DeckEntry[] entries)
        {
            if (m_Registry != null)
                throw new InvalidOperationException("The registry is already built");

            var deck = Content.Asset<DeckModel>("Deck");
            deck.EntryList.AddRange(entries);
            m_Assets.Add(deck);
            var serialized = new UnityEditor.SerializedObject(Location);
            serialized.FindProperty("m_Deck").objectReferenceValue = deck;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return deck;
        }

        /// <summary>
        /// Сессия с журналом <see cref="CardTrace"/>, seed ГСЧ <paramref name="seed"/> и (если <paramref name="expeditionSlots"/>)
        /// слотами экспедиции на поле <see cref="Location"/> - без старта экспедиции (<c>ExpeditionSystem</c>).
        /// </summary>
        public Session NewSession(ulong seed = DefaultSeed, bool expeditionSlots = true)
        {
            var session = Session.Create(Global, new SaveGame(), configure =>
            {
                configure.Container.Add(new CardTrace());
                configure.Container.Add(new CardGate());
                configure.Get<RngSystem>().NewGameSeed = seed;
            });
            if (expeditionSlots)
                session.Get<SlotSystem>().CreateExpedition(Location);

            return session;
        }

        // Сохранить сессию (через архив, как в слот) и загрузить в новую; старая не уничтожается
        public Session Reload(Session session)
        {
            return Load(SaveTestKit.Unpack(SaveTestKit.Pack(session.Capture())));
        }

        // Сессия из сейва с журналом CardTrace и воротами CardGate
        public Session Load(SaveGame save)
        {
            return Session.Create(Global, save, configure =>
            {
                configure.Container.Add(new CardTrace());
                configure.Container.Add(new CardGate());
            });
        }

        public ScriptParser Parser()
        {
            return new ScriptParser(
                Language,
                new ContentScriptResolver(Registry),
                new VariableScriptResolver(Global.Get<VariableCatalog>()));
        }

        public ScriptPrinter Printer()
        {
            return new ScriptPrinter(
                Language,
                new ContentScriptResolver(Registry),
                new VariableScriptResolver(Global.Get<VariableCatalog>()));
        }

        // Текст файла контента проекта (Content/...)
        public static string ReadContent(string path)
        {
            var full = Path.Combine(ContentFolder, path);
            Assert.IsTrue(File.Exists(full), $"content file '{full}' not found");
            return File.ReadAllText(full);
        }

        // Одна секция файла контента: другие секции могут ссылаться на конфиги, которых нет в наборе
        public static string ReadContentSection(string path, string name)
        {
            var text = ReadContent(path).Replace("\r\n", "\n");
            var sections = ContentValidator.FindSections(text).ToList();
            var index = sections.FindIndex(section => section.Name == name);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"content file '{path}' has no section '{name}'");

            var lines = text.Split('\n');
            var start = sections[index].Line - 1;
            var end = index + 1 < sections.Count ? sections[index + 1].Line - 1 : lines.Length;
            return string.Join("\n", lines.Skip(start).Take(end - start)) + "\n";
        }

        public void Dispose()
        {
            m_Global?.Dispose();
            Graphs.Dispose();
            Content.Dispose();
        }
    }

    // Сессия теста карт: системы, клетки поля, создание карт без хуков, синхронный запуск
    public sealed class CardSession : IDisposable
    {
        private const float Timeout = 10f;

        public CardSession(CardTestKit kit, ulong seed = CardTestKit.DefaultSeed) : this(kit, kit.NewSession(seed))
        {
        }

        public CardSession(CardTestKit kit, Session session)
        {
            Kit = kit;
            Session = session;
            Slots = Session.Get<SlotSystem>();
            Cards = Session.Get<CardSystem>();
            Entities = Session.Get<EntityRegistry>();
            Trace = Session.Get<CardTrace>();
        }

        public CardTestKit Kit { get; }

        public Session Session { get; }

        public SlotSystem Slots { get; }

        public CardSystem Cards { get; }

        public EntityRegistry Entities { get; }

        public CardTrace Trace { get; }

        public CardGate Gate => Session.Get<CardGate>();

        public ScriptRunner Runner => Session.Scripts;

        public RngSystem Rng => Session.Get<RngSystem>();

        public DealSystem Dealer => Session.Get<DealSystem>();

        public ExpeditionSystem Expedition => Session.Get<ExpeditionSystem>();

        public Slot Cell(string id)
        {
            return Slots.Expedition.Field.GetCell(id) ?? throw new ArgumentException($"no cell '{id}'");
        }

        // Карта в клетке поля через систему слотов - без хуков, как раскладка
        public Entity Place(EntityModel model, string cell, bool faceUp = true)
        {
            return Place(model, Cell(cell), faceUp);
        }

        public Entity Place(EntityModel model, Slot slot, bool faceUp = true)
        {
            var card = Slots.Create(model, slot);
            card.GetRequired<CardBrain>().SetFaceUp(faceUp);
            return card;
        }

        // Карта героя в клетке - как раскладка: без хуков, затем явная ссылка экспедиции (SlotSystem.SetHero)
        public Entity PlaceHero(string cell)
        {
            return PlaceHero(Kit.Hero, cell);
        }

        // Карта героя model в клетке - без хуков, затем SlotSystem.SetHero
        public Entity PlaceHero(EntityModel model, string cell)
        {
            var hero = Place(model, cell);
            Slots.SetHero(hero);
            return hero;
        }

        public static bool IsFaceUp(Entity card)
        {
            return card.GetRequired<CardBrain>().IsFaceUp;
        }

        public int Charges(Entity card)
        {
            return card.Variables.Get<int>(Session.Get<VariableCatalog>().Get("charges"));
        }

        // Задача завершилась синхронно (анимаций нет) без исключения
        public static void Complete(UniTask task)
        {
            var probe = Probe.Watch(task);
            Assert.IsTrue(probe.IsCompleted, "the task is not completed synchronously");
            Assert.IsNull(probe.Exception, probe.Exception?.ToString());
        }

        // Задача завершилась без исключения за несколько кадров (в скрипте wait)
        public static IEnumerator WaitComplete(UniTask task)
        {
            return WaitComplete(Probe.Watch(task));
        }

        public static IEnumerator WaitComplete(Probe probe)
        {
            var end = Time.realtimeSinceStartup + Timeout;
            while (!probe.IsCompleted && Time.realtimeSinceStartup < end)
                yield return null;

            Assert.IsTrue(probe.IsCompleted, "timeout");
            Assert.IsNull(probe.Exception, probe.Exception?.ToString());
        }

        // Разбор секции Start из строк (отступ добавляется) - файл test
        public ScriptFile Parse(params string[] lines)
        {
            var result = Kit.Parser().Parse(
                "test",
                ScriptFileKind.Script,
                "Start:\n" + string.Join("\n", lines.Select(line => "    " + line)) + "\n");
            Assert.IsFalse(result.HasErrors, result.ToString());
            return result.File;
        }

        // Запуск секции Start из строк с [active card] (пусто - без активной карты); журнал очищается
        public void Run(Entity active, params string[] lines)
        {
            var file = Parse(lines);
            Trace.Clear();
            var context = active == null ? Runner.RootContext : Runner.RootContext.With(new ActiveCard(active));
            Complete(Runner.Run(file, "Start", context));
        }

        // Журнал после Run
        public string[] RunTrace(Entity active, params string[] lines)
        {
            Run(active, lines);
            return Trace.Entries.ToArray();
        }

        // Непустые слоты экспедиции: a1:[Hero,Herb] backpack:[Herb] (снизу вверх); экспедиции нет - no expedition
        public string Describe()
        {
            if (Slots.Expedition == null)
                return "no expedition";

            return string.Join(" ", Slots.Expedition.All
                .Where(slot => !slot.IsEmpty)
                .Select(
                    slot => $"{slot.Id.Substring(slot.Id.LastIndexOf('/') + 1)}:[{string.Join(",", slot.Entities.Select(entity => entity.Model.Id))}]"));
        }

        public void Dispose()
        {
            Session.Dispose();
        }
    }
}
