using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Silence.View
{
    // Choice adds a hover tick. Outcome also lets the action supply its own success or failure sound.
    public enum ButtonSound { Click, Choice, Outcome }

    /// <summary>One dwell timer for all marked choices on a menu or map, including the hangar.</summary>
    public sealed class ChoiceAudio : MonoBehaviour
    {
        const float Dwell = 0.07f, Spacing = 0.13f;

        // Put the marker on the whole interaction. Moving across its text, art and icon is one visit.
        sealed class Target : MonoBehaviour
        {
            public Behaviour Control;
            public System.Action Dwell;
            public bool Available => Control != null && Control.isActiveAndEnabled &&
                (!(Control is Button button) || button.IsInteractable());
        }

        public static void Watch(Behaviour control) => control.gameObject.AddComponent<Target>().Control = control;

        // An inspected card can share the sound's dwell and cancellation rules, even with Effects muted.
        public static void OnDwell(Button button, System.Action action)
        {
            if (button.TryGetComponent<Target>(out var target)) target.Dwell = action;
        }

        Target current;
        Vector2 position;
        float due, next;
        bool pending, alternate, focused = true;

        void OnEnable() => ResetPointer();

        void OnApplicationFocus(bool focus)
        {
            focused = focus;
            ResetPointer();
        }

        void ResetPointer()
        {
            current = null;
            pending = false;
            if (Mouse.current != null) position = Mouse.current.position.ReadValue();
        }

        void LateUpdate()
        {
            var mouse = Mouse.current;
            if (!focused || mouse == null || EventSystem.current == null ||
                !(EventSystem.current.currentInputModule is InputSystemUIInputModule input))
            {
                ResetPointer();
                return;
            }

            float now = Time.unscaledTime;
            if (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame ||
                mouse.rightButton.isPressed || mouse.middleButton.isPressed ||
                mouse.scroll.ReadValue() != Vector2.zero || Keyboard.current?.anyKey.wasPressedThisFrame == true)
            {
                ResetPointer();
                next = now + Spacing;
                return;
            }

            var point = mouse.position.ReadValue();
            bool moved = point != position;
            position = point;
            if (!moved && (!pending || now < due)) return;

            // Reuse the input module's top hit. A covered, replaced or newly enabled choice must
            // see real pointer motion before it can sound, even if the old timer just expired.
            var hit = input.GetLastRaycastResult(mouse.deviceId).gameObject;
            var target = hit != null ? hit.GetComponentInParent<Target>() : null;
            if (target == null || !target.Available)
            {
                current = null;
                pending = false;
                return;
            }
            if (target != current)
            {
                current = moved ? target : null;
                pending = moved;
                due = Mathf.Max(next, now + Dwell);
                return;
            }
            if (!pending || now < due) return;
            pending = false;
            current.Dwell?.Invoke();
            if (Sfx.Volume <= 0f) return;
            Sfx.Play(alternate ? "sfx_ui_hover_b" : "sfx_ui_hover_a", vary: 0.015f);
            alternate = !alternate;
            next = now + Spacing;
        }
    }
}
