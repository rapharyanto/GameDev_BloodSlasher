using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Menampilkan satu blok narasi di atas layar hitam: judul bab, paragraf
    /// yang muncul dengan efek diketik, suara ketikan, hujan, dan guntur.
    ///
    /// Script ini hanya mengurus TAMPILAN. Urutan cerita ada di StoryFlow.
    /// </summary>
    public class StoryNarrationView : MonoBehaviour
    {
        [Header("Teks")]
        public Text chapterLabel;      // "MISSION I"
        public Text titleLabel;        // "SCREAMS BEHIND THE WOODEN WALLS"
        public Text bodyLabel;         // isi narasi
        public Text speakerLabel;      // nama pembicara (boleh kosong)
        public Text hintLabel;         // "CLICK OR PRESS SPACE TO CONTINUE"

        [Header("Kecepatan ketik")]
        [Tooltip("Jumlah karakter per detik saat teks diketik.")]
        public float charsPerSecond = 42f;

        [Tooltip("Jeda tambahan setelah tanda baca (detik).")]
        public float punctuationPause = 0.16f;

        [Header("Audio")]
        public AudioSource rainSource;
        public AudioSource thunderSource;
        public AudioSource typeSource;
        public AudioSource uiSource;

        [Tooltip("Volume suara ketikan. Dinaikkan supaya jelas terdengar di atas hujan.")]
        [Range(0f, 1f)] public float typeVolume = 0.95f;

        [Tooltip("Setiap karakter yang diketik membunyikan SFX (1 = semua karakter).")]
        [Range(1, 6)] public int typeEveryNthChar = 1;

        [Tooltip("Rentang pitch acak supaya bunyi ketikan tidak monoton.")]
        public float typePitchMin = 0.94f;
        public float typePitchMax = 1.10f;

        [Tooltip("Peluang memutar guntur tiap detik selama narasi.")]
        [Range(0f, 1f)] public float thunderChancePerSecond = 0.22f;
        [Tooltip("Jeda minimum antar guntur (detik).")]
        public float thunderMinGap = 3.5f;

        [Header("Fade")]
        public CanvasGroup rootGroup;
        public Image fadeImage;

        // state
        private float _nextThunderAllowed;
        private Coroutine _thunderRoutine;
        private bool _thunderEnabled = true;

        private static readonly HashSet<char> PauseChars = new HashSet<char> { '.', '!', '?', ',', ';', ':' };

        // ------------------------------------------------------------------

        public void SetVisible(bool visible)
        {
            if (rootGroup != null)
            {
                rootGroup.alpha = visible ? 1f : 0f;
                rootGroup.blocksRaycasts = visible;
                rootGroup.interactable = visible;
            }
        }

        public void ClearText()
        {
            if (chapterLabel != null) chapterLabel.text = string.Empty;
            if (titleLabel != null) titleLabel.text = string.Empty;
            if (bodyLabel != null) bodyLabel.text = string.Empty;
            if (speakerLabel != null) speakerLabel.text = string.Empty;
            if (hintLabel != null) hintLabel.text = string.Empty;
        }

        // ------------------------------------------------------------------
        // Efek ketik
        // ------------------------------------------------------------------

        /// <summary>
        /// Menampilkan satu blok narasi. Coroutine selesai ketika teks sudah
        /// selesai diketik (atau dilewati). Pemanggil yang mengurus input.
        /// </summary>
        public IEnumerator PlayBlock(string chapter, string title, string speaker,
                                     string body, bool showHint)
        {
            if (chapterLabel != null) chapterLabel.text = chapter ?? string.Empty;
            if (titleLabel != null) titleLabel.text = title ?? string.Empty;
            if (speakerLabel != null) speakerLabel.text = string.IsNullOrEmpty(speaker) ? string.Empty : speaker;
            if (hintLabel != null) hintLabel.text = string.Empty;
            if (bodyLabel != null) bodyLabel.text = string.Empty;

            yield return TypeText(body);

            if (showHint && hintLabel != null)
                hintLabel.text = StoryText.ContinueHint;
        }

        /// <summary>Menampilkan teks sekaligus tanpa animasi (dipakai saat skip).</summary>
        public void ShowImmediate(string body)
        {
            if (bodyLabel != null) bodyLabel.text = body ?? string.Empty;
        }

        /// <summary>
        /// Menulis teks karakter demi karakter sambil memutar SFX ketikan.
        /// </summary>
        public IEnumerator TypeText(string body)
        {
            if (bodyLabel == null) yield break;
            bodyLabel.text = string.Empty;
            if (string.IsNullOrEmpty(body)) yield break;

            float perChar = 1f / Mathf.Max(1f, charsPerSecond);
            int i = 0;

            while (i < body.Length)
            {
                char c = body[i];
                bodyLabel.text = body.Substring(0, i + 1);
                i++;

                // Bunyi ketikan mengikuti SETIAP karakter yang muncul (spasi
                // dilewati supaya tidak jadi desis). Volume dinaikkan dan pitch
                // divariasikan agar tetap jelas di atas suara hujan.
                if (!char.IsWhiteSpace(c) && typeSource != null && typeSource.clip != null)
                {
                    if (i % Mathf.Max(1, typeEveryNthChar) == 0)
                    {
                        typeSource.pitch = Random.Range(typePitchMin, typePitchMax);
                        typeSource.volume = typeVolume;
                        typeSource.PlayOneShot(typeSource.clip, typeVolume);
                    }
                }

                float wait = perChar;
                if (PauseChars.Contains(c)) wait += punctuationPause;
                yield return new WaitForSecondsRealtime(wait);
            }
        }

        // ------------------------------------------------------------------
        // Suasana: hujan + guntur
        // ------------------------------------------------------------------

        public void SetStormActive(bool active)
        {
            _thunderEnabled = active;

            if (rainSource != null)
            {
                if (active)
                {
                    rainSource.loop = true;
                    rainSource.mute = false;
                    // clip bisa belum ter-assign kalau dipanggil sangat awal
                    if (rainSource.clip == null)
                        rainSource.clip = Resources.Load<AudioClip>("Mission/rain_bgm_sound");
                    if (rainSource.clip != null && !rainSource.isPlaying)
                        rainSource.Play();
                }
                else
                {
                    rainSource.mute = true;
                }
            }

            if (!active && _thunderRoutine != null)
            {
                StopCoroutine(_thunderRoutine);
                _thunderRoutine = null;
            }
            else if (active && _thunderRoutine == null)
            {
                _thunderRoutine = StartCoroutine(ThunderLoop());
            }
        }

        private IEnumerator ThunderLoop()
        {
            // guntur pertama agak cepat supaya suasananya langsung terasa
            yield return new WaitForSecondsRealtime(Random.Range(1.2f, 2.4f));

            while (_thunderEnabled)
            {
                PlayThunder();
                float gap = Random.Range(thunderMinGap, thunderMinGap + 4.5f);
                yield return new WaitForSecondsRealtime(gap);
            }
            _thunderRoutine = null;
        }

        public void PlayThunder()
        {
            if (!_thunderEnabled) return;
            if (thunderSource == null || thunderSource.clip == null) return;
            if (Time.unscaledTime < _nextThunderAllowed) return;

            _nextThunderAllowed = Time.unscaledTime + thunderMinGap;
            thunderSource.pitch = Random.Range(0.92f, 1.06f);
            thunderSource.volume = Random.Range(0.55f, 0.9f);
            thunderSource.Play();
        }

        public void PlayUiClick()
        {
            if (uiSource != null && uiSource.clip != null) uiSource.Play();
        }

        [Header("Musik ending")]
        public AudioSource musicSource;

        /// <summary>
        /// Memutar musik penutup: hangat untuk happy ending, mencekam untuk bad ending.
        /// </summary>
        public void PlayEndingStinger(bool happy)
        {
            if (musicSource == null) return;

            AudioClip clip = Resources.Load<AudioClip>(happy ? "Story/ending_hope" : "Story/ending_dark");
            if (clip == null) return;

            musicSource.clip = clip;
            musicSource.loop = false;
            musicSource.volume = 0.45f;
            musicSource.Play();
        }

        // ------------------------------------------------------------------
        // Fade layar
        // ------------------------------------------------------------------

        public IEnumerator FadeTo(float targetAlpha, float duration)
        {
            if (fadeImage == null) yield break;
            Color c = fadeImage.color;
            float start = c.a;

            if (duration <= 0.01f)
            {
                c.a = targetAlpha;
                fadeImage.color = c;
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                c.a = Mathf.Lerp(start, targetAlpha, t / duration);
                fadeImage.color = c;
                yield return null;
            }
            c.a = targetAlpha;
            fadeImage.color = c;
        }
    }
}
