using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.Model.Decks;
using UnityEditor;
using UnityEngine;

namespace TheGrowth.EditorTools.Decks
{
    /// <summary>
    /// Создание колоды в меню Create: <c>[Game]/Deck</c> - карта-заполнитель (<see cref="DeckModel.FillerCard"/>) сразу задана
    /// пустой картой <see cref="DefaultFillerId"/> из реестра контента проекта.
    /// </summary>
    public static class DeckPresets
    {
        public const string DefaultFillerId = "Empty";

        // Приоритет - как у пунктов CreateAssetMenu остальных конфигов
        [MenuItem("Assets/Create/[Game]/Deck", priority = 0)]
        public static void CreateDeck()
        {
            ProjectWindowUtil.CreateAsset(CreatePreset(), "Deck.asset");
        }

        internal static DeckModel CreatePreset()
        {
            var deck = ScriptableObject.CreateInstance<DeckModel>();
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            if (registry != null && registry.TryGet(DefaultFillerId, out EntityModel filler))
                deck.SetFillerCard(filler);
            else
                Debug.LogWarning($"[Content] Filler card '{DefaultFillerId}' of the new deck is not in the content registry");

            return deck;
        }
    }
}
