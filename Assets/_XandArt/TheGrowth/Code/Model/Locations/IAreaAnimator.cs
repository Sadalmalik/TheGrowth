using Cysharp.Threading.Tasks;

namespace TheGrowth.Model.Locations
{
    // Области сцены локации глазами модели. Подключает реализацию LocationSystem.Attach
    public interface IAreaAnimator
    {
        bool HasArea(string areaId);

        // Показать текущую область (LocationSystem.Area); завершено в конце перехода, в том числе уже начатого
        UniTask ShowArea();
    }
}
