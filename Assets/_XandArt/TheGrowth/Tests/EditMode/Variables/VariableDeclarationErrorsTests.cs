using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Variables;
using TheGrowth.Tests.EditMode.Content;

namespace TheGrowth.Tests.EditMode.Variables
{
    // Ошибки правимого конфига по полям: вместе с остальными конфигами, порядок конфигов не важен
    public sealed class VariableDeclarationErrorsTests
    {
        private ContentTestKit m_Kit;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new ContentTestKit();
        }

        [TearDown]
        public void TearDown()
        {
            m_Kit.Dispose();
        }

        private static VariableDeclaration Variable(string name, params string[] previousNames)
        {
            return new VariableDeclaration(name, VariableScope.Game, VariableType.Int, null, null, previousNames);
        }

        private VariableDeclarationErrors Errors(VariableDeclaration[] edited, params VariableDeclaration[] other)
        {
            var editedConfig = VariableTestKit.Declarations(m_Kit, "Edited", edited);
            var otherConfig = VariableTestKit.Declarations(m_Kit, "Other", other);
            var errors = new VariableDeclarationErrors(editedConfig, new[] { editedConfig, otherConfig });
            Assert.IsNull(errors.Get(VariableErrorField.Name, ""), "nothing is checked before Update");
            errors.Update();
            return errors;
        }

        [TestCase("", "name is empty")]
        [TestCase("my coins", "is not an identifier")]
        [TestCase("coins", "is declared twice (also in 'Other')")]
        [TestCase("money", "is also a previous name of 'gold' (in 'Other')")]
        [TestCase("silver", null)]
        public void Name_InvalidOrTakenInOtherConfig(string name, string expected)
        {
            var errors = Errors(new[] { Variable(name) }, Variable("coins"), Variable("gold", "money"));

            var error = errors.Get(VariableErrorField.Name, name);

            if (expected == null)
                Assert.IsNull(error);
            else
                StringAssert.Contains(expected, error);
        }

        [Test]
        public void OtherConfig_OwnErrors_NotShown()
        {
            var errors = Errors(new[] { Variable("coins") }, Variable("bad name"), Variable("gold", "1bad"), Variable("gold"));

            Assert.IsNull(errors.Get(VariableErrorField.Name, "bad name"));
            Assert.IsNull(errors.Get(VariableErrorField.Name, "gold"));
            Assert.IsNull(errors.Get(VariableErrorField.PreviousNames, "gold"));
        }

        [Test]
        public void PreviousName_ErrorAtItsOwner_AndAtTakenName()
        {
            var errors = Errors(
                new[] { Variable("gold", "coins", "ok", "x y", "cash"), Variable("coins") },
                Variable("money", "cash"));

            Assert.AreEqual(
                "previous name 'coins' is the name of a declared variable (in 'Edited')",
                errors.GetPreviousName("gold", "coins"));
            Assert.IsNull(errors.GetPreviousName("gold", "ok"));
            StringAssert.Contains("is not an identifier", errors.GetPreviousName("gold", "x y"));
            StringAssert.Contains("is also a previous name of 'money'", errors.GetPreviousName("gold", "cash"));
            Assert.AreEqual(errors.GetPreviousName("gold", "coins"), errors.Get(VariableErrorField.PreviousNames, "gold"));
            Assert.AreEqual("is also a previous name of 'gold' (in 'Edited')", errors.Get(VariableErrorField.Name, "coins"));
        }

        [Test]
        public void OwnsName_ValidNotTaken_FirstOfRepeated()
        {
            var errors = Errors(
                new[]
                {
                    Variable("coins"),
                    Variable("coins"),
                    Variable("my coins"),
                    Variable("taken"),
                    Variable("money"),
                    Variable("gold", "silver"),
                    Variable("silver"),
                    Variable(""),
                },
                Variable("taken"),
                Variable("cash", "money"));

            Assert.That(Enumerable.Range(0, 8).Where(errors.OwnsName), Is.EqualTo(new[] { 0, 5 }));
        }

        [Test]
        public void Update_ReadsConfigsAgain()
        {
            var edited = VariableTestKit.Declarations(m_Kit, "Edited", Variable("coins"), Variable("coins"));
            var errors = new VariableDeclarationErrors(edited, Enumerable.Empty<VariableDeclarations>());
            errors.Update();
            StringAssert.Contains("declared twice", errors.Get(VariableErrorField.Name, "coins"));

            edited.SetVariables(new[] { Variable("coins"), Variable("gold") });
            errors.Update();

            Assert.IsNull(errors.Get(VariableErrorField.Name, "coins"));
        }
    }
}
