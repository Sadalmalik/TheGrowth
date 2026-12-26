namespace TheGrowth.Model.Locations
{
    // Отмена в сцене локации глазами UI. Подключает реализацию SceneCancel.Attach
    public interface ISceneCancel
    {
        // Отменить последнее, что начал игрок; false - отменять нечего
        bool TryCancel();
    }
}
