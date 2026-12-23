using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Entities;
using TheGrowth.EditorTools.Expeditions;
using TheGrowth.EditorTools.Flow;
using TheGrowth.Game.Bootstrap;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Expeditions
{
    /// <summary>
    /// Пресеты экспедиции без сессии: какие карты не попадут в руку (<see cref="ExpeditionPreset.CheckHand"/>), предупреждения
    /// валидатора контента, выбор пресета локации в редакторе (тулбар, запрос старта Play), пресеты <c>TestLocation</c>.
    /// Герои - Lucia и Stefan, способности - Vision (Lucia), Revolver (Stefan), Talisman (игрока).
    /// </summary>
    public sealed class ExpeditionPresetTests
    {
        private CardTestKit m_Kit;
        private EntityModel m_Lucia;
        private EntityModel m_Vision;
        private EntityModel m_Revolver;
        private EntityModel m_Talisman;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            var lucia = m_Kit.Character("Lucia");
            var stefan = m_Kit.Character("Stefan");
            m_Lucia = m_Kit.HeroModel("LuciaCard", lucia);
            m_Vision = m_Kit.AbilityModel("Vision", lucia);
            m_Revolver = m_Kit.AbilityModel("Revolver", stefan);
            m_Talisman = m_Kit.AbilityModel("Talisman", null);
            SetLocationType(LocationType.Expedition);
        }

        [TearDown]
        public void TearDown()
        {
            ExpeditionPresetSelection.Set(m_Kit.Location, null);
            SessionState.EraseString(PlayModeStart.LocationKey);
            m_Kit.Dispose();
        }

        private ExpeditionPreset Preset(string id, EntityModel hero, params EntityModel[] hand)
        {
            var preset = m_Kit.Add(m_Kit.Content.Asset<ExpeditionPreset>(id));
            preset.Set(hero, hand);
            m_Kit.Location.PresetList.Add(preset);
            return preset;
        }

        private void SetLocationType(LocationType type)
        {
            var location = new SerializedObject(m_Kit.Location);
            location.FindProperty("m_Type").intValue = (int)type;
            location.ApplyModifiedPropertiesWithoutUndo();
        }

        // Сообщения о пресетах; все - предупреждения
        private List<string> Validate()
        {
            var errors = ContentValidator.Validate(m_Kit.Registry.Assets, m_Kit.Registry.Scripts)
                .Where(error => error.Kind == ContentErrorKind.InvalidPreset)
                .ToList();
            Assert.IsTrue(errors.All(error => error.IsWarning));
            return errors.Select(error => error.Message).ToList();
        }

        [Test]
        public void CheckHand_ReasonPerCard_SkippedCardTakesNoPosition()
        {
            var cards = new[] { m_Vision, m_Revolver, m_Kit.Plain, m_Kit.Poison, null, m_Talisman, m_Talisman, m_Vision };

            var reasons = Preset("Mixed", m_Lucia, cards).CheckHand(3);

            Assert.That(
                reasons,
                Is.EqualTo(
                    new[]
                    {
                        null,
                        "'Revolver' belongs to Stefan and does not fit the hero 'LuciaCard'",
                        "'Plain' is not an ability card",
                        "'Poison' is a modifier, not a card",
                        "no card is set",
                        null,
                        null,
                        "the position is beyond the hand capacity 3",
                    }));
        }

        [Test]
        public void CheckHand_ZeroCapacity_Unlimited()
        {
            var cards = Enumerable.Repeat(m_Talisman, 10).ToArray();

            Assert.That(Preset("Many", m_Lucia, cards).CheckHand(0), Is.All.Null);
        }

        [Test]
        public void CanBeHero_OnlyHeroCard()
        {
            Assert.IsTrue(HeroRules.CanBeHero(m_Lucia, out string reason), reason);
            Assert.IsFalse(HeroRules.CanBeHero(null, out reason));
            Assert.AreEqual("no hero is set", reason);
            Assert.IsFalse(HeroRules.CanBeHero(m_Vision, out reason));
            Assert.AreEqual("'Vision' is not a hero card", reason);
            Assert.IsFalse(HeroRules.CanBeHero(m_Kit.Poison, out reason));
            Assert.AreEqual("'Poison' is a modifier, not a card", reason);
        }

        [Test]
        public void Validator_GoodPreset_NoWarnings()
        {
            Preset("Good", m_Lucia, m_Vision, m_Talisman);

            Assert.IsEmpty(Validate());
        }

        [Test]
        public void Validator_SkippedCards_Warnings()
        {
            m_Kit.AddSlotsConfig(0, 1);
            Preset("Bad", m_Lucia, m_Revolver, m_Vision, m_Talisman);

            Assert.That(
                Validate(),
                Is.EqualTo(
                    new[]
                    {
                        "hand[0] is skipped: 'Revolver' belongs to Stefan and does not fit the hero 'LuciaCard'",
                        "hand[2] is skipped: the position is beyond the hand capacity 1",
                    }));
        }

        [Test]
        public void Validator_NoHero_EmptyPresetOfLocation_Warnings()
        {
            Preset("NoHero", null, m_Talisman);
            m_Kit.Location.PresetList.Add(null);

            Assert.That(
                Validate(),
                Is.EqualTo(new[] { "no hero is set: the expedition does not start", "expedition preset 1 is not set" }));
        }

        [Test]
        public void Validator_LocationIsNotExpedition_PresetsIgnored()
        {
            SetLocationType(LocationType.Hub);
            Preset("Good", m_Lucia, m_Vision);

            Assert.That(Validate(), Is.EqualTo(new[] { "expedition presets are ignored: the location is not an expedition" }));
        }

        [Test]
        public void IsIdFree_CopyWithSameId_Taken()
        {
            var preset = Preset("First", m_Lucia);
            var other = Preset("Second", m_Lucia);
            var assets = new ContentAsset[] { m_Lucia, preset, other };
            Assert.IsTrue(ExpeditionPresetChecks.IsIdFree(preset, assets, out string reason), reason);

            other.SetId("First");
            other.name = "First 1";

            Assert.IsFalse(ExpeditionPresetChecks.IsIdFree(preset, assets, out reason));
            Assert.AreEqual("the id is taken by the preset 'First 1'", reason);
        }

        [Test]
        public void Selection_PerLocation_RemovedOrNotSelected_First()
        {
            var location = m_Kit.Location;
            Assert.IsNull(ExpeditionPresetSelection.Get(location), "no presets");
            location.PresetList.Add(null);
            var first = Preset("First", m_Lucia);
            var second = Preset("Second", m_Lucia);
            Assert.AreSame(first, ExpeditionPresetSelection.Get(location));

            ExpeditionPresetSelection.Set(location, second);

            Assert.AreSame(second, ExpeditionPresetSelection.Get(location));
            Assert.That(ExpeditionPresetSelection.GetId("OtherLocation"), Is.Null.Or.Empty);

            location.PresetList.Remove(second);
            Assert.AreSame(first, ExpeditionPresetSelection.Get(location), "the selected preset is removed");
        }

        [Test]
        public void Toolbar_ShowsSelectedPreset_DisabledWithoutPresets()
        {
            var empty = ExpeditionPresetToolbar.Create(m_Kit.Location);
            Assert.IsFalse(empty.enabled);
            Assert.AreEqual("No presets", empty.content.text);
            Assert.IsFalse(ExpeditionPresetToolbar.Create(null).enabled);

            Preset("First", m_Lucia);
            ExpeditionPresetSelection.Set(m_Kit.Location, Preset("Second", m_Lucia));

            var element = ExpeditionPresetToolbar.Create(m_Kit.Location);
            Assert.IsTrue(element.enabled);
            Assert.AreEqual("Second", element.content.text);

            SetLocationType(LocationType.Hub);
            Assert.IsFalse(ExpeditionPresetToolbar.Create(m_Kit.Location).enabled, "the presets are ignored");
        }

        [Test]
        public void PlayFromLocationScene_RequestHasSelectedPreset()
        {
            Preset("First", m_Lucia);
            ExpeditionPresetSelection.Set(m_Kit.Location, Preset("Second", m_Lucia));
            SessionState.SetString(PlayModeStart.LocationKey, m_Kit.Location.Id);

            var request = (NewGameRequest)EditorStartHook.CreateRequest();

            Assert.AreEqual(m_Kit.Location.Id, request.LocationId);
            Assert.AreEqual("Second", request.PresetId);
        }

        [Test]
        public void Project_TestLocation_PresetsWithoutWarnings()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            var location = AssetDatabase.LoadAssetAtPath<LocationModel>(FlowSceneSetup.TestLocationPath);
            var capacity = SlotsConfig.GetHandCapacity(registry.GetAll<SlotsConfig>());

            Assert.That(location.Presets.Select(preset => preset.Hero.Id), Is.EqualTo(new[] { "Lucia", "Stefan" }));
            foreach (var preset in location.Presets)
            {
                Assert.IsTrue(registry.Contains(preset), $"{preset} is in the registry");
                Assert.IsNotEmpty(preset.Hand);
                Assert.IsEmpty(ExpeditionPresetChecks.Check(preset, capacity), preset.ToString());
            }
        }

        // Поле карты строки перепривязывается при перестановке и удалении: показывает и меняет карту своей строки
        [UnityTest]
        public IEnumerator Inspector_HandFields_FollowRows()
        {
            var preset = Preset("Hand", m_Lucia, m_Vision, m_Revolver, m_Talisman);
            var editor = UnityEditor.Editor.CreateEditor(preset);
            var inspector = new InspectorElement(editor);
            var window = ControlsTestKit.OpenWindow(inspector);
            try
            {
                yield return Wait(() => Shown(inspector).Count == 4);
                Assert.That(Shown(inspector), Is.EqualTo(new[] { m_Lucia, m_Vision, m_Revolver, m_Talisman }));

                preset.Set(m_Lucia, new[] { m_Talisman, m_Vision });
                yield return Wait(() => Shown(inspector).Count == 3 && Shown(inspector)[1] == m_Talisman);
                Assert.That(Shown(inspector), Is.EqualTo(new[] { m_Lucia, m_Talisman, m_Vision }));

                inspector.Query<ModelField>().ToList()[2].SetModel(m_Revolver);
                Assert.That(preset.Hand, Is.EqualTo(new[] { m_Talisman, m_Revolver }));
                Assert.AreEqual(m_Lucia, preset.Hero);
            }
            finally
            {
                window.Close();
                UnityEngine.Object.DestroyImmediate(editor);
                Undo.ClearUndo(preset);
            }
        }

        private static List<EntityModel> Shown(VisualElement inspector)
        {
            return inspector.Query<ModelField>()
                .ToList()
                .Select(field => (EntityModel)field.Q<ObjectField>().value)
                .ToList();
        }

        // Привязки обновляются по времени, а не по кадрам
        private static IEnumerator Wait(Func<bool> isDone)
        {
            var end = EditorApplication.timeSinceStartup + 5;
            while (!isDone() && EditorApplication.timeSinceStartup < end)
                yield return null;
        }

        [Test]
        public void Project_Inspector_CopyWithIdOfProjectPreset_ShowsReasons()
        {
            var copy = Preset("TestLocation_Lucia", m_Vision);
            var editor = UnityEditor.Editor.CreateEditor(copy);

            var labels = editor.CreateInspectorGUI().Query<Label>(className: "expedition-preset-reason").ToList();
            UnityEngine.Object.DestroyImmediate(editor);

            Assert.That(
                labels.Where(label => label.style.display == DisplayStyle.Flex).Select(label => label.text),
                Is.EqualTo(new[] { "the id is taken by the preset 'TestLocation_Lucia'", "'Vision' is not a hero card" }));
        }
    }
}
