using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Kotak dialog saat kamera first-person menghadap NPC / bos.
    ///
    /// Posisi: tengah agak bawah layar (tidak menutupi wajah lawan bicara),
    /// lebar 1200 px, dengan efek ketik. Klik kiri / SPASI mempercepat lalu
    /// lanjut ke baris berikutnya.
    /// </summary>
    public class MissionDialogueUI : MonoBehaviour
    {
        private Canvas _canvas;
        private CanvasGroup _group;
        private GameObject _panel;
        private Text _speaker;
        private Text _body;
        private Text _hint;
        private Image _backdrop;

        private bool _advanceRequested;
        private bool _typing;
        private string _fullText = string.Empty;

        public float charsPerSecond = 52f;

        [Tooltip("Kalau > 0, baris dialog lanjut otomatis setelah sekian detik " +
                 "(0 = harus klik, perilaku normal).")]
        public float autoAdvanceAfter = 0f;

        public bool IsOpen { get; private set; }

        // ------------------------------------------------------------------

        public void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("DialogueCanvas", transform, 160);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _panel = new GameObject("DialoguePanel", typeof(RectTransform));
            _panel.transform.SetParent(_canvas.transform, false);
            RectTransform rt = _panel.GetComponent<RectTransform>();
            StoryUiStyle.Place(rt, new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(1200f, 240f));

            _backdrop = _panel.AddComponent<Image>();
            _backdrop.color = new Color(0.02f, 0.02f, 0.03f, 0.62f);
            _backdrop.raycastTarget = false;

            // garis merah di kiri
            GameObject accent = new GameObject("Accent", typeof(RectTransform));
            accent.transform.SetParent(_panel.transform, false);
            RectTransform art = accent.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(0f, 1f);
            art.pivot = new Vector2(0f, 0.5f);
            art.anchoredPosition = new Vector2(0f, 0f);
            art.sizeDelta = new Vector2(3f, 196f);
            Image ai = accent.AddComponent<Image>();
            ai.color = new Color(0.78f, 0.24f, 0.20f, 0.9f);
            ai.raycastTarget = false;

            _speaker = StoryUiStyle.MakeText(_panel.transform, "Speaker", string.Empty, 28,
                                             StoryUiStyle.Gold, TextAnchor.UpperLeft);
            StoryUiStyle.Place(_speaker.rectTransform, new Vector2(0f, 1f),
                               new Vector2(34f, -22f), new Vector2(1040f, 34f));

            _body = StoryUiStyle.MakeText(_panel.transform, "Body", string.Empty, 31,
                                          StoryUiStyle.Cream, TextAnchor.UpperLeft);
            _body.lineSpacing = 1.18f;
            StoryUiStyle.Place(_body.rectTransform, new Vector2(0f, 1f),
                               new Vector2(34f, -62f), new Vector2(1130f, 140f));

            _hint = StoryUiStyle.MakeText(_panel.transform, "Hint", string.Empty, 20,
                                          StoryUiStyle.CreamDim, TextAnchor.LowerRight);
            StoryUiStyle.Place(_hint.rectTransform, new Vector2(1f, 0f),
                               new Vector2(-24f, 12f), new Vector2(520f, 26f));
            _hint.text = MissionText.ClickToContinue;

            _panel.SetActive(false);
        }

        // ------------------------------------------------------------------

        public void SetVisible(bool visible)
        {
            IsOpen = visible;
            if (_panel != null) _panel.SetActive(visible);
            if (_group != null)
            {
                _group.alpha = visible ? 1f : 0f;
                _group.blocksRaycasts = false;
            }
        }

        /// <summary>Diminta pemain (klik / spasi).</summary>
        public void RequestAdvance()
        {
            if (!IsOpen) return;
            if (_typing) { _advanceRequested = true; return; }
            _advanceRequested = true;
        }

        private static bool AdvancePressedThisFrame()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) return true;
            return false;
        }

        // ------------------------------------------------------------------

        public IEnumerator Play(string speaker, string[] lines)
        {
            yield return Play(speaker, lines, null);
        }

        /// <summary>
        /// Menampilkan dialog sekaligus memutar suara pembicara.
        /// voices[i] diputar bersamaan dengan baris ke-i; kalau klipnya null,
        /// baris itu hanya teks (tidak ada suara).
        /// </summary>
        public IEnumerator Play(string speaker, string[] lines, AudioClip[] voices)
        {
            if (lines == null || lines.Length == 0) yield break;

            if (_voice == null)
            {
                _voice = gameObject.GetComponent<AudioSource>();
                if (_voice == null) _voice = gameObject.AddComponent<AudioSource>();
                _voice.playOnAwake = false;
                _voice.spatialBlend = 0f;
                _voice.volume = 1f;
                _voice.loop = false;
            }

            SetVisible(true);
            if (_speaker != null) _speaker.text = speaker ?? string.Empty;

            for (int i = 0; i < lines.Length; i++)
            {
                AudioClip clip = (voices != null && i < voices.Length) ? voices[i] : null;
                float voiceStart = Time.unscaledTime;

                // PlayOneShot: selalu berbunyi walau AudioSource baru dibuat /
                // baru diaktifkan, dan tidak saling mematikan antarbaris.
                if (clip != null) _voice.PlayOneShot(clip, 1f);

                yield return TypeLine(lines[i]);

                // tunggu narasi suara selesai supaya baris tidak terpotong
                // (dihitung dari waktu, bukan dari isPlaying)
                if (clip != null)
                {
                    float target = clip.length;
                    while (Time.unscaledTime - voiceStart < target)
                    {
                        if (_advanceRequested) { _voice.Stop(); break; }
                        yield return null;
                    }
                }

                yield return WaitForAdvance();
            }

            if (_voice != null) _voice.Stop();
            SetVisible(false);
        }

        private AudioSource _voice;

        private IEnumerator TypeLine(string line)
        {
            _fullText = line ?? string.Empty;
            _typing = true;
            _advanceRequested = false;

            if (_body != null) _body.text = string.Empty;
            if (_hint != null) _hint.text = string.Empty;

            float perChar = 1f / Mathf.Max(10f, charsPerSecond);

            for (int i = 0; i < _fullText.Length; i++)
            {
                if (_advanceRequested) break;   // klik = percepat
                if (_body != null) _body.text = _fullText.Substring(0, i + 1);

                float wait = perChar;
                char c = _fullText[i];
                if (c == '.' || c == '!' || c == '?' || c == ',') wait += 0.10f;
                yield return new WaitForSecondsRealtime(wait);
            }

            if (_body != null) _body.text = _fullText;
            _typing = false;
            _advanceRequested = false;
            if (_hint != null) _hint.text = MissionText.ClickToContinue;
        }

        private IEnumerator WaitForAdvance()
        {
            // klik pertama setelah baris selesai langsung lanjut; kalau pemain
            // diam, tunggu sampai dia klik (atau lanjut otomatis kalau diatur).
            yield return null;
            float t = 0f;
            while (true)
            {
                if (_advanceRequested || AdvancePressedThisFrame())
                {
                    _advanceRequested = false;
                    yield break;
                }

                if (autoAdvanceAfter > 0f)
                {
                    t += Time.unscaledDeltaTime;
                    if (t >= autoAdvanceAfter) yield break;
                }

                yield return null;
            }
        }
    }
}
