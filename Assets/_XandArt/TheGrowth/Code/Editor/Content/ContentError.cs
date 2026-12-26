using Object = UnityEngine.Object;

namespace TheGrowth.EditorTools.Content
{
    public enum ContentErrorKind
    {
        // Пустая (пропавшая) ссылка в реестре
        MissingAsset,
        EmptyId,
        InvalidId,
        DuplicateId,

        // Конфиг или файл скрипта есть в проекте, но не в реестре
        NotInRegistry,
        MissingScriptText,
        InvalidScriptId,
        DuplicateScriptId,

        // Объявление переменной: имя, дубль имени или прежнего имени, значение по умолчанию
        InvalidVariable,

        // Объявление тега: имя, дубль имени
        InvalidTag,

        // Граф поля локации: сцена, граф у двух локаций, данные графа, теги слотов; предупреждение - шаг сеток не из FieldConfig
        InvalidGraph,

        // Настройки поля (FieldConfig): в реестре проекта нет ни одного или их несколько
        InvalidFieldConfig,

        // Емкость слотов (SlotsConfig): в реестре проекта нет ни одного или их несколько
        InvalidSlotsConfig,

        // Вьюхи карт (CardViewConfig): в реестре проекта нет ни одного или их несколько
        InvalidCardViewConfig,

        /// <summary>
        /// Камеры локаций (LocationViewConfig): в реестре проекта нет ни одного конфига или их несколько; у типа локации
        /// несколько строк, нет камеры или места объектов экрана на ней; предупреждение - в объектах экрана экспедиции нет
        /// слота руки.
        /// </summary>
        InvalidLocationViewConfig,

        // Настройки игры (GameConfig): стартовая локация не задана или не хаб
        InvalidGameConfig,

        // Области сцены (CameraArea): имя пустое или повторяется, камера без места объектов экрана или смотрит вдоль плоскости
        InvalidArea,

        // Объекты в сцене локации: вьюхи (SceneObjectViewChecks), места локаций и столбцы карт колоды (ExpeditionStartChecks)
        InvalidSceneObject,

        // Вид карты (CardVisualChecks) или объекта механики (MechanicVisualChecks); предупреждение - вида нет или он неполный
        InvalidVisual,

        // Конфиг сущности: вид, компоненты (пустые, пропавшие типы, ключи), обязательные компоненты, теги, переменные
        InvalidEntity,

        /// <summary>
        /// Карта героя или способности: компонент не у карты, у героя нет персонажа, оба компонента сразу; предупреждение -
        /// компонент героя без тега <c>Hero</c> или тег без компонента.
        /// </summary>
        InvalidHero,

        // Поле с [ModelKind] ссылается на конфиг сущности другого вида
        WrongModelKind,

        // Тип компонента сущности: без ключа, неверный ключ, один ключ у двух типов, не сериализуется
        InvalidComponentType,

        /// <summary>
        /// Файл скрипта: свойства (<c>Имя -> [...]</c>) в файле, не привязанном к сущности; файл сущности не найден; секция
        /// <c>Game.script</c>, которая не является игровым событием; имя области или места объекта, которого нет в сценах.
        /// </summary>
        InvalidScript,

        // Колода (DeckModel): строка без конфига, количество меньше 1
        InvalidDeck,

        /// <summary>
        /// Раскладка локации с колодой: у поля нет клетки <c>PlayerSpawn</c>, нет поля; предупреждение - набор <c>SpawnSlot</c>
        /// карты колоды на пустом поле пуст или меньше числа её карт, у локации экспедиции с полем нет колоды.
        /// </summary>
        InvalidDeal,

        // Пресет экспедиции (предупреждения): не герой, карта не попадет в руку, пустой элемент или пресеты не у экспедиции
        InvalidPreset,

        // Локация (предупреждение): у экспедиции нет картинки для экрана старта
        InvalidLocation,
    }

    /// <summary>
    /// Ошибка валидации контента: вид, путь ассета, сообщение, объект для выделения в консоли. Предупреждение
    /// (<see cref="IsWarning"/>) показывается, но билд не останавливает.
    /// </summary>
    public readonly struct ContentError
    {
        public ContentErrorKind Kind { get; }

        public string Path { get; }

        public string Message { get; }

        public Object Context { get; }

        public bool IsWarning { get; }

        public ContentError(
            ContentErrorKind kind,
            string path,
            string message,
            Object context,
            bool isWarning = false)
        {
            Kind = kind;
            Path = path;
            Message = message;
            Context = context;
            IsWarning = isWarning;
        }

        public override string ToString()
        {
            return $"{Path}: {Message}";
        }
    }
}
