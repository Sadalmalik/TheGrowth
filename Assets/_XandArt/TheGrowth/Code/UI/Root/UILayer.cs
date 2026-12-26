namespace TheGrowth.UI.Root
{
    /// <summary>
    /// Слой UI: узел корневой вьюхи и свойство корневой VM (<see cref="UIRootViewModel"/>), одно окно на слой.
    /// Порядок значений - порядок отрисовки снизу вверх: всплывающие окна поверх всех, кроме экрана загрузки.
    /// </summary>
    public enum UILayer
    {
        Expedition = 0,
        Hub = 1,
        CardInspect = 2,
        ExpeditionResult = 3,
        MainMenu = 4,
        Pause = 5,
        SaveLoad = 6,
        Popup = 7,
        Loading = 8,
    }

    public static class UILayers
    {
        // Число слоев (размер таблиц по слою)
        public const int Count = (int)UILayer.Loading + 1;
    }
}
