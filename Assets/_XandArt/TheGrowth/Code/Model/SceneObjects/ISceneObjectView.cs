using Cysharp.Threading.Tasks;

namespace TheGrowth.Model.SceneObjects
{
    // Вьюха объекта сцены глазами модели. Подключает себя сама: SceneObject.Attach
    public interface ISceneObjectView
    {
        string Place { get; }

        // Видна в сцене
        bool IsShown { get; }

        // Уже в этом состоянии - ничего
        void SetVisible(bool isVisible);

        bool HasAnimation(string name);

        // Один раз; false - прервана, true - доиграла или у модели такой анимации нет
        UniTask<bool> PlaySpine(string animation);
    }
}
