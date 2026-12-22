using System;
using System.Linq;
using UnityEngine.InputSystem;

namespace TheGrowth.Tests.PlayMode.Flow
{
    // Ввод только с виртуальных устройств: настоящие отключены, окно теста может быть без фокуса
    public sealed class VirtualInput : IDisposable
    {
        private readonly InputSettings.BackgroundBehavior m_Background;
        private readonly InputSettings.EditorInputBehaviorInPlayMode m_EditorBehavior;
        private readonly InputDevice[] m_Disabled;

        public VirtualInput()
        {
            var settings = InputSystem.settings;
            m_Background = settings.backgroundBehavior;
            m_EditorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            m_Disabled = InputSystem.devices
                .Where(device => device is Pointer or Gamepad or Keyboard && device.enabled)
                .ToArray();
            foreach (var device in m_Disabled)
                InputSystem.DisableDevice(device);
        }

        public void Dispose()
        {
            foreach (var device in m_Disabled)
                InputSystem.EnableDevice(device);

            InputSystem.settings.backgroundBehavior = m_Background;
            InputSystem.settings.editorInputBehaviorInPlayMode = m_EditorBehavior;
        }
    }
}
