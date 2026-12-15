// Signatures only, so the plugin compiles without the game's files. Never shipped: the real game supplies these.
using System;
using UnityEngine.InputSystem.Controls;

namespace UnityEngine.InputSystem
{
    public abstract class InputControl { }
    public abstract class InputControl<TValue> : InputControl where TValue : struct { public TValue ReadValue() { throw null; } }
    public class InputDevice : InputControl { }
    public class Pointer : InputDevice { public Vector2Control position { get { throw null; } } }

    public class Mouse : Pointer
    {
        public static Mouse current { get { throw null; } }
        public ButtonControl leftButton { get { throw null; } }
        public ButtonControl rightButton { get { throw null; } }
    }

    public class Keyboard : InputDevice
    {
        public static Keyboard current { get { throw null; } }
        public event Action<char> onTextInput { add { } remove { } }
        public KeyControl f10Key { get { throw null; } }
        public KeyControl tabKey { get { throw null; } }
        public KeyControl escapeKey { get { throw null; } }
        public KeyControl backspaceKey { get { throw null; } }
    }
}

namespace UnityEngine.InputSystem.Controls
{
    public class Vector2Control : InputControl<Vector2> { }
    public class AxisControl : InputControl<float> { }
    public class KeyControl : ButtonControl { }
    public class ButtonControl : AxisControl
    {
        public bool wasPressedThisFrame { get { throw null; } }
        public bool wasReleasedThisFrame { get { throw null; } }
        public bool isPressed { get { throw null; } }
    }
}
