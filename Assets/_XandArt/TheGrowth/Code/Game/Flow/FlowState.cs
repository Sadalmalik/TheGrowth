namespace TheGrowth.Game.Flow
{
    // Состояние автомата GameFlow. Диалог и пауза - флаги-оверлеи, не состояния
    public enum FlowState
    {
        Boot = 0,
        MainMenu = 1,
        Loading = 2,
        Hub = 3,
        Expedition = 4,
    }
}
