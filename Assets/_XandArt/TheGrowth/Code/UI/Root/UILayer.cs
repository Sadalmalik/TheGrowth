namespace TheGrowth.UI.Root
{
    /// <summary>
    /// Слой UI: узел корневой вьюхи и свойство корневой VM (<see cref="UIRootViewModel"/>), одно окно на слой.
    /// Порядок значений - порядок отрисовки снизу вверх: всплывающие окна поверх всех, кроме экрана загрузки.
    /// </summary>
    public enum UILayer
    {
        Expedition = 0,
        CardInspect = 1,
        ExpeditionResult = 2,
        MainMenu = 3,
        Pause = 4,
        SaveLoad = 5,
        Popup = 6,
        Loading = 7,
    }

    public static class UILayers
    {
        // Число слоев (размер таблиц по слою)
        public const int Count = (int)UILayer.Loading + 1;
    }
}
