namespace TheGrowth.UI.Root
{
    /// <summary>
    /// Слой UI: узел корневой вьюхи и свойство корневой VM (<see cref="UIRootViewModel"/>), одно окно на слой.
    /// Порядок значений - порядок отрисовки снизу вверх: всплывающие окна поверх всех, кроме экрана загрузки.
    /// </summary>
    public enum UILayer
    {
        Expedition = 0,
        ExpeditionResult = 1,
        MainMenu = 2,
        Pause = 3,
        SaveLoad = 4,
        Popup = 5,
        Loading = 6,
    }

    public static class UILayers
    {
        // Число слоев (размер таблиц по слою)
        public const int Count = (int)UILayer.Loading + 1;
    }
}
