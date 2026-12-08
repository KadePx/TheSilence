using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace Silence.View
{
    /// <summary>Types a label out a letter at a time with a soft blip, the way a comms line comes in.</summary>
    public static class Typewriter
    {
        /// <summary>
        /// Reveal <paramref name="t"/> at <paramref name="perSecond"/> letters a second; <paramref name="skip"/> true
        /// shows the rest at once. Per-frame time is capped, so a slow first frame cannot swallow the line.
        /// </summary>
        public static IEnumerator Play(TextMeshProUGUI t, float perSecond = 42f, Func<bool> skip = null)
        {
            t.ForceMeshUpdate();
            int total = t.textInfo.characterCount;
            t.maxVisibleCharacters = 0;
            float shown = 0f;
            for (int n = 0; n < total;)
            {
                if (skip != null && skip()) break;
                shown += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) * perSecond;
                while (n < Mathf.Min(total, (int)shown))
                {
                    char ch = t.textInfo.characterInfo[n].character;
                    n++;
                    if (!char.IsWhiteSpace(ch) && n % 2 == 0) Sfx.Play("sfx_type", 1f, 0f, 0.12f);
                }
                t.maxVisibleCharacters = n;
                yield return null;
            }
            t.maxVisibleCharacters = 99999;
        }

        /// <summary>True on the frame any key or the left button goes down.</summary>
        public static bool AnyPress()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var m = UnityEngine.InputSystem.Mouse.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame);
        }
    }
}
