using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BloodSlasher.Story
{
    /// <summary>
    /// Pembungkus input supaya kode cerita tidak bergantung pada satu sistem input.
    ///
    /// Project ini memakai Input System package (activeInputHandler = 1), jadi
    /// UnityEngine.Input akan melempar InvalidOperationException. Semua input
    /// di sini dibaca lewat Input System, dengan fallback ke Input lama kalau
    /// project suatu saat diubah ke "Both".
    /// </summary>
    public static class StoryInput
    {
        /// <summary>
        /// True kalau pemain menekan tombol lanjut.
        ///
        /// Hanya keyboard (Space / Enter). Klik mouse TIDAK dipakai karena
        /// klik dari UI/tool lain bisa memicu kemajuan cerita tanpa sengaja.
        /// </summary>
        public static bool AdvancePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            if (Keyboard.current.spaceKey.wasPressedThisFrame) return true;
            if (Keyboard.current.enterKey.wasPressedThisFrame) return true;
            if (Keyboard.current.numpadEnterKey.wasPressedThisFrame) return true;
            return false;
#else
            if (Input.GetKeyDown(KeyCode.Space)) return true;
            if (Input.GetKeyDown(KeyCode.Return)) return true;
            if (Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
            return false;
#endif
        }

        /// <summary>Klik mouse: dipakai untuk "klik di mana saja" saat narasi.</summary>
        public static bool ClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        /// <summary>ESC: lewati animasi ketik.</summary>
        public static bool SkipTypingPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        /// <summary>ESC untuk menutup panel achievement.</summary>
        public static bool CancelPressed()
        {
            return SkipTypingPressed();
        }
    }
}
