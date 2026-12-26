using System;
using NUnit.Framework;
using TheGrowth.Model.Locations;

namespace TheGrowth.Tests.EditMode.Locations
{
    public sealed class SceneCancelTests
    {
        private SceneCancel m_Cancel;
        private TestHandler m_First;
        private TestHandler m_Second;

        [SetUp]
        public void SetUp()
        {
            m_Cancel = new SceneCancel();
            m_First = new TestHandler();
            m_Second = new TestHandler();
            m_Cancel.Attach(m_First);
            m_Cancel.Attach(m_Second);
        }

        [Test]
        public void TryCancel_FirstWithSomethingToCancel()
        {
            m_First.CanCancel = true;
            m_Second.CanCancel = true;
            Assert.IsTrue(m_Cancel.TryCancel());
            Assert.AreEqual((1, 0), (m_First.CallCount, m_Second.CallCount));

            m_First.CanCancel = false;
            Assert.IsTrue(m_Cancel.TryCancel());
            Assert.AreEqual((2, 1), (m_First.CallCount, m_Second.CallCount));

            m_Second.CanCancel = false;
            Assert.IsFalse(m_Cancel.TryCancel());
        }

        [Test]
        public void Detach_OthersStay()
        {
            m_First.CanCancel = true;
            m_Cancel.Detach(m_First);
            Assert.IsFalse(m_Cancel.TryCancel());
            Assert.AreEqual((0, 1), (m_First.CallCount, m_Second.CallCount));

            m_Cancel.Attach(m_First);
            Assert.IsTrue(m_Cancel.TryCancel());
        }

        [Test]
        public void Attach_Twice_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => m_Cancel.Attach(m_First));
            Assert.Throws<ArgumentNullException>(() => m_Cancel.Attach(null));
        }

        private sealed class TestHandler : ISceneCancel
        {
            public bool CanCancel { get; set; }
            public int CallCount { get; private set; }

            public bool TryCancel()
            {
                CallCount++;
                return CanCancel;
            }
        }
    }
}
