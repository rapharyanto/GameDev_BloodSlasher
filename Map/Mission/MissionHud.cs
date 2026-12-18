using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// HUD gameplay: panel misi (pojok kiri atas, TIDAK pernah hilang selama
    /// bermain), bar nyawa, subtitle narasi, prompt interaksi, dan kartu judul.
    ///
    /// Semua dibuat dari kode dengan gaya yang sama seperti menu (font bloodcrow,
    /// judul merah, teks krem) supaya menyatu dengan UI yang sudah ada.
    /// </summary>
    public class MissionHud : MonoBehaviour
    {
        private const int SortingOrder = 150;
        private const float ReferenceW = 1920f;

        private Canvas _canvas;
        private CanvasGroup _group;

        private GameObject _objectivePanel;
        private Text _chapterLabel;
        private Text _titleLabel;
        private Text _objectiveLabel;
        private Text _counterLabel;
        private Text _hintLabel;
        private Image _accent;

        private Image _healthBg, _healthFill;
        private Text _healthLabel;

        private Text _subtitle;
        private CanvasGroup _subtitleGroup;
        private Text _prompt;

        private Image _vignette;
        private Image _crosshair;
        private Image _objectiveBg;
        private Text _youDied;
        private CanvasGroup _youDiedGroup;

        // --- penunjuk arah objective (panah di sekitar tengah layar) ---
        private const int ArrowMax = 12;

        private readonly List<RectTransform> _arrowRoots = new List<RectTransform>();
        private readonly List<CanvasGroup> _arrowGroups = new List<CanvasGroup>();
        private readonly List<Vector3> _arrowTargets = new List<Vector3>();
        private readonly List<Vector3> _arrowLive = new List<Vector3>();

        private bool _arrowActive;
        private bool _arrowDynamicEnemies;      // mis. semua monster misi 2 (bisa bergerak/mati)
        private Transform _arrowPlayer;
        private Camera _arrowCamera;

        private GameObject _titleCard;
        private Text _titleCardTitle, _titleCardSub;
        private CanvasGroup _titleCardGroup;

        private Coroutine _subtitleRoutine;
        private Coroutine _titleRoutine;
        private float _flashUntil;

        // ------------------------------------------------------------------

        public void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("MissionCanvas", transform, SortingOrder);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 1f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            BuildVignette();
            BuildCrosshair();
            BuildObjectiveArrow();
            BuildObjective();
            BuildSubtitle();
            BuildPrompt();
            BuildTitleCard();
            BuildYouDied();

            SetVisible(false);
        }

        // ==================================================================
        // Bagian-bagian HUD
        // ==================================================================

        private void BuildVignette()
        {
            GameObject go = new GameObject("Vignette", typeof(RectTransform));
            go.transform.SetParent(_canvas.transform, false);
            StoryUiStyle.Stretch(go.GetComponent<RectTransform>());

            _vignette = go.AddComponent<Image>();
            _vignette.color = new Color(0.55f, 0.02f, 0.02f, 0f);
            _vignette.raycastTarget = false;
        }

        private void BuildCrosshair()
        {
            GameObject go = new GameObject("Crosshair", typeof(RectTransform));
            go.transform.SetParent(_canvas.transform, false);
            StoryUiStyle.Center(go.GetComponent<RectTransform>(), Vector2.zero, new Vector2(6f, 6f));

            _crosshair = go.AddComponent<Image>();
            _crosshair.sprite = MissionIcons.EmptySlot;   // dibiarkan kosong: pakai warna saja
            _crosshair.color = new Color(0.95f, 0.90f, 0.82f, 0.30f);
            _crosshair.raycastTarget = false;
            _crosshair.sprite = null;
        }

        // ==================================================================
        // Panah penunjuk arah objective
        //
        // Sebuah panah kecil berputar mengelilingi titik tengah layar dan selalu
        // menghadap ke lokasi objective di dunia (mis. posisi blacksmith di
        // mission 1). Dipakai supaya pemain tahu harus ke arah mana walau
        // objective-nya tertutup bangunan.
        // ==================================================================

        private const float ArrowRadius = 178f;      // jarak panah dari titik tengah layar
        private const float ArrowHideDistance = 3f;  // sudah di samping objective -> panah disembunyikan

        private void BuildObjectiveArrow()
        {
            for (int i = 0; i < ArrowMax; i++)
            {
                GameObject root = new GameObject("ObjectiveArrow" + i, typeof(RectTransform));
                root.transform.SetParent(_canvas.transform, false);
                RectTransform rt = root.GetComponent<RectTransform>();
                StoryUiStyle.Center(rt, Vector2.zero, new Vector2(8f, 8f));   // titik putar

                CanvasGroup group = root.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.blocksRaycasts = false;
                group.interactable = false;

                GameObject glyph = new GameObject("Glyph", typeof(RectTransform));
                glyph.transform.SetParent(root.transform, false);
                // panah ke-dua dst digeser sedikit keluar supaya tidak tumpuk
                float radius = ArrowRadius + (i % 4) * 22f;
                StoryUiStyle.Center(glyph.GetComponent<RectTransform>(), new Vector2(0f, radius),
                                    new Vector2(52f, 52f));

                Image img = glyph.AddComponent<Image>();
                img.sprite = MissionIcons.ObjectiveArrow;
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = new Color(1f, 1f, 1f, 0.95f);

                Shadow sh = glyph.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);

                root.SetActive(false);

                _arrowRoots.Add(rt);
                _arrowGroups.Add(group);
            }
        }

        /// <summary>Nyalakan SATU panah penunjuk arah ke sebuah titik di dunia.</summary>
        public void SetObjectiveArrow(Vector3 worldPos, Transform player, Camera cam)
        {
            _arrowTargets.Clear();
            _arrowTargets.Add(worldPos);
            _arrowDynamicEnemies = false;
            _arrowPlayer = player;
            _arrowCamera = cam;
            _arrowActive = true;
            ShowArrowRoots(1);
        }

        /// <summary>Nyalakan BANYAK panah sekaligus (mis. semua monster misi 2).</summary>
        public void SetObjectiveArrows(List<Vector3> worldPositions, Transform player, Camera cam)
        {
            _arrowTargets.Clear();
            if (worldPositions != null)
                for (int i = 0; i < worldPositions.Count && i < ArrowMax; i++) _arrowTargets.Add(worldPositions[i]);

            _arrowDynamicEnemies = false;
            _arrowPlayer = player;
            _arrowCamera = cam;
            _arrowActive = _arrowTargets.Count > 0;
            ShowArrowRoots(_arrowTargets.Count);
        }

        /// <summary>
        /// Panah otomatis mengikuti SEMUA monster yang masih hidup (misi 2).
        /// Dibaca tiap frame dari MissionDirector.EnemyTransforms, jadi monster
        /// yang mati langsung hilang panahnya tanpa perlu diatur ulang.
        /// </summary>
        public void SetObjectiveArrowEnemies(Transform player, Camera cam)
        {
            _arrowTargets.Clear();
            _arrowDynamicEnemies = true;
            _arrowPlayer = player;
            _arrowCamera = cam;
            _arrowActive = true;
            ShowArrowRoots(ArrowMax);
        }

        public void ClearObjectiveArrow()
        {
            _arrowActive = false;
            _arrowDynamicEnemies = false;
            _arrowTargets.Clear();
            ShowArrowRoots(0);
        }

        /// <summary>Berapa panah yang benar-benar dipakai (debug / validasi).</summary>
        public int ActiveArrowCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _arrowGroups.Count; i++)
                    if (_arrowGroups[i] != null && _arrowGroups[i].alpha > 0.3f) n++;
                return n;
            }
        }

        private void ShowArrowRoots(int count)
        {
            for (int i = 0; i < _arrowRoots.Count; i++)
            {
                if (_arrowRoots[i] == null) continue;
                bool on = _arrowActive && i < count;
                if (_arrowRoots[i].gameObject.activeSelf != on)
                    _arrowRoots[i].gameObject.SetActive(on);
                if (!on && _arrowGroups[i] != null) _arrowGroups[i].alpha = 0f;
            }
        }

        private void SetArrowAlpha(int index, float target)
        {
            if (index < 0 || index >= _arrowGroups.Count) return;
            CanvasGroup g = _arrowGroups[index];
            if (g == null) return;
            if (Mathf.Abs(g.alpha - target) < 0.01f) return;   // hindari canvas rebuild
            g.alpha = target;
        }

        /// <summary>Isi _arrowLive dengan posisi target yang aktif sekarang.</summary>
        private int CollectArrowTargets()
        {
            _arrowLive.Clear();

            if (_arrowDynamicEnemies)
            {
                List<Transform> enemies = MissionDirector.EnemyTransforms;
                for (int i = 0; i < enemies.Count && _arrowLive.Count < ArrowMax; i++)
                {
                    Transform t = enemies[i];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;

                    EPCombat.Health hp = t.GetComponent<EPCombat.Health>();
                    if (hp != null && hp.IsDead) continue;

                    _arrowLive.Add(t.position);
                }
                return _arrowLive.Count;
            }

            for (int i = 0; i < _arrowTargets.Count && i < ArrowMax; i++) _arrowLive.Add(_arrowTargets[i]);
            return _arrowLive.Count;
        }

        private void UpdateObjectiveArrow()
        {
            if (_arrowRoots.Count == 0) return;

            if (!_arrowActive || !IsVisible)
            {
                for (int i = 0; i < _arrowGroups.Count; i++) SetArrowAlpha(i, 0f);
                return;
            }

            Camera cam = _arrowCamera != null ? _arrowCamera : Camera.main;
            if (cam == null)
            {
                for (int i = 0; i < _arrowGroups.Count; i++) SetArrowAlpha(i, 0f);
                return;
            }

            int count = CollectArrowTargets();
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            for (int i = 0; i < _arrowRoots.Count; i++)
            {
                if (i >= count)
                {
                    SetArrowAlpha(i, 0f);
                    continue;
                }

                Vector3 target = _arrowLive[i];

                // sudah sampai di target -> panah itu tidak perlu
                if (_arrowPlayer != null)
                {
                    Vector3 a = _arrowPlayer.position;
                    Vector3 b = target;
                    a.y = 0f; b.y = 0f;
                    if (Vector3.Distance(a, b) < ArrowHideDistance)
                    {
                        SetArrowAlpha(i, 0f);
                        continue;
                    }
                }

                Vector3 sp = cam.WorldToScreenPoint(target + Vector3.up * 1.35f);
                Vector2 dir = new Vector2(sp.x - cx, sp.y - cy);
                bool behind = sp.z < 0f;                 // target di belakang kamera
                if (behind) dir = -dir;
                if (dir.sqrMagnitude < 1f) dir = Vector2.up;

                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                _arrowRoots[i].localRotation = Quaternion.Euler(0f, 0f, angle - 90f);

                // target terlihat langsung di layar -> panah agak transparan
                bool onScreen = !behind
                                && sp.x > Screen.width * 0.12f && sp.x < Screen.width * 0.88f
                                && sp.y > Screen.height * 0.12f && sp.y < Screen.height * 0.88f;

                SetArrowAlpha(i, onScreen ? 0.40f : 1f);
            }
        }

        private void BuildObjective()
        {
            _objectivePanel = new GameObject("ObjectivePanel", typeof(RectTransform));
            _objectivePanel.transform.SetParent(_canvas.transform, false);

            RectTransform rt = _objectivePanel.GetComponent<RectTransform>();
            // Pojok KIRI ATAS (permintaan: font misi di kiri, bukan kanan)
            StoryUiStyle.Place(rt, new Vector2(0f, 1f), new Vector2(44f, -40f), new Vector2(520f, 210f));

            // ---- LATAR KOTAK HITAM transparan ----
            // Tanpa ini teks objective tenggelam di atas rumput/bangunan desa.
            // Ukuran mengikuti blok teks: chapter (y=0) sampai hint (y=-288),
            // plus garis merah di x=-26. Opacity 42% (permintaan 30-50%).
            GameObject bgGo = new GameObject("Bg", typeof(RectTransform));
            bgGo.transform.SetParent(_objectivePanel.transform, false);
            RectTransform brt = bgGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 1f);
            brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0f, 1f);
            brt.anchoredPosition = new Vector2(-46f, 14f);
            brt.sizeDelta = new Vector2(604f, 322f);
            _objectiveBg = bgGo.AddComponent<Image>();
            _objectiveBg.color = new Color(0f, 0f, 0f, 0.42f);
            _objectiveBg.raycastTarget = false;

            // garis merah di sisi kiri sebagai penanda misi aktif
            GameObject accent = new GameObject("Accent", typeof(RectTransform));
            accent.transform.SetParent(_objectivePanel.transform, false);
            RectTransform art = accent.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 1f);
            art.anchorMax = new Vector2(0f, 1f);
            art.pivot = new Vector2(0f, 1f);
            art.anchoredPosition = new Vector2(-26f, 0f);
            art.sizeDelta = new Vector2(4f, 168f);
            _accent = accent.AddComponent<Image>();
            _accent.color = new Color(0.75f, 0.22f, 0.20f, 0.95f);
            _accent.raycastTarget = false;

            _chapterLabel = MakeLeft("Chapter", 26, new Color(0.86f, 0.36f, 0.32f), 0f, 0f, 470f, 30f);
            _chapterLabel.text = string.Empty;

            // jarak antar baris dilonggarkan: dulu judul dan objektif hanya
            // berjarak ~14 px sehingga terlihat menempel.
            _titleLabel = MakeLeft("Title", 32, StoryUiStyle.Cream, 0f, -34f, 470f, 90f);
            _titleLabel.lineSpacing = 1.15f;
            _titleLabel.fontStyle = FontStyle.Normal;

            GameObject line = new GameObject("Line", typeof(RectTransform));
            line.transform.SetParent(_objectivePanel.transform, false);
            RectTransform lrt = line.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -128f);
            lrt.sizeDelta = new Vector2(300f, 2f);
            Image img = line.AddComponent<Image>();
            img.color = new Color(0.75f, 0.22f, 0.20f, 0.45f);
            img.raycastTarget = false;

            _objectiveLabel = MakeLeft("Objective", 28, StoryUiStyle.Gold, 0f, -146f, 470f, 72f);
            _objectiveLabel.lineSpacing = 1.12f;

            _counterLabel = MakeLeft("Counter", 25, StoryUiStyle.CreamDim, 0f, -226f, 470f, 30f);
            _counterLabel.text = string.Empty;

            _hintLabel = MakeLeft("Hint", 22, new Color(0.90f, 0.80f, 0.62f, 0.75f), 0f, -262f, 470f, 26f);
            _hintLabel.text = string.Empty;

            // Panel misi baru muncul setelah pemain benar-benar masuk gerbang
            // (sebelum itu tidak ada satu kata pun tentang misi di layar).
            _objectivePanel.SetActive(false);
        }

        private Text MakeLeft(string name, int size, Color color, float x, float y, float w, float h)
        {
            Text t = StoryUiStyle.MakeText(_objectivePanel.transform, name, string.Empty, size, color,
                                           TextAnchor.UpperLeft);
            StoryUiStyle.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x + 18f, y), new Vector2(w, h));
            return t;
        }

        private void BuildHealth()
        {
            GameObject root = new GameObject("HealthBar", typeof(RectTransform));
            root.transform.SetParent(_canvas.transform, false);
            StoryUiStyle.Place(root.GetComponent<RectTransform>(), new Vector2(0f, 0f),
                               new Vector2(44f, 44f), new Vector2(360f, 26f));

            GameObject bg = new GameObject("BG", typeof(RectTransform));
            bg.transform.SetParent(root.transform, false);
            StoryUiStyle.Stretch(bg.GetComponent<RectTransform>());
            _healthBg = bg.AddComponent<Image>();
            _healthBg.color = new Color(0f, 0f, 0f, 0.65f);
            _healthBg.raycastTarget = false;

            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(root.transform, false);
            RectTransform frt = fill.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 1f);
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);
            _healthFill = fill.AddComponent<Image>();
            _healthFill.color = new Color(0.82f, 0.10f, 0.10f, 1f);
            _healthFill.raycastTarget = false;

            _healthLabel = StoryUiStyle.MakeText(root.transform, "Label", string.Empty, 20,
                                                 StoryUiStyle.CreamDim, TextAnchor.MiddleLeft);
            StoryUiStyle.Place(_healthLabel.rectTransform, new Vector2(0f, 0f),
                               new Vector2(8f, 30f), new Vector2(340f, 22f));
        }

        private void BuildSubtitle()
        {
            _subtitle = StoryUiStyle.MakeText(_canvas.transform, "Subtitle", string.Empty, 30,
                                              StoryUiStyle.Cream, TextAnchor.LowerCenter);
            StoryUiStyle.Place(_subtitle.rectTransform, new Vector2(0.5f, 0f),
                               new Vector2(0f, 210f), new Vector2(1240f, 120f));

            Shadow sh = _subtitle.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(2f, -2f);

            _subtitleGroup = _subtitle.gameObject.AddComponent<CanvasGroup>();
            _subtitleGroup.alpha = 0f;
        }

        private void BuildPrompt()
        {
            _prompt = StoryUiStyle.MakeText(_canvas.transform, "Prompt", string.Empty, 26,
                                            StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Place(_prompt.rectTransform, new Vector2(0.5f, 0f),
                               new Vector2(0f, 150f), new Vector2(900f, 40f));
        }

        private void BuildTitleCard()
        {
            _titleCard = new GameObject("TitleCard", typeof(RectTransform));
            _titleCard.transform.SetParent(_canvas.transform, false);
            StoryUiStyle.Stretch(_titleCard.GetComponent<RectTransform>());

            _titleCardGroup = _titleCard.AddComponent<CanvasGroup>();
            _titleCardGroup.alpha = 0f;

            _titleCardTitle = StoryUiStyle.MakeText(_titleCard.transform, "Name", string.Empty, 86,
                                                    StoryUiStyle.Cream, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(_titleCardTitle.rectTransform, new Vector2(0f, 60f), new Vector2(1500f, 120f));

            _titleCardSub = StoryUiStyle.MakeText(_titleCard.transform, "Sub", string.Empty, 30,
                                                  StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(_titleCardSub.rectTransform, new Vector2(0f, -30f), new Vector2(1300f, 60f));

            _titleCard.SetActive(false);
        }

        // ==================================================================
        // API
        // ==================================================================

        public void SetVisible(bool visible)
        {
            if (_group == null) return;
            _group.alpha = visible ? 1f : 0f;
        }

        public bool IsVisible { get { return _group != null && _group.alpha > 0.5f; } }

        /// <summary>Panel misi selalu tampil; ini yang membuat misi tidak hilang.</summary>
        public void SetObjective(string chapter, string title, string objective)
        {
            if (_chapterLabel != null) _chapterLabel.text = chapter ?? string.Empty;
            if (_titleLabel != null) _titleLabel.text = title ?? string.Empty;
            if (_objectiveLabel != null) _objectiveLabel.text = objective ?? string.Empty;
            if (_counterLabel != null) _counterLabel.text = string.Empty;
            if (_objectivePanel != null) _objectivePanel.SetActive(true);
        }

        public void SetObjectiveText(string objective)
        {
            if (_objectiveLabel != null) _objectiveLabel.text = objective ?? string.Empty;
        }

        public void SetCounter(int current, int total)
        {
            if (_counterLabel == null) return;
            _counterLabel.text = total > 0
                ? string.Format(MissionText.CounterFormat, current, total)
                : string.Empty;
            _counterLabel.color = current >= total && total > 0
                ? StoryUiStyle.Gold
                : StoryUiStyle.CreamDim;
        }

        public void SetHint(string hint)
        {
            if (_hintLabel == null) return;
            if (_hintLabel.text == hint) return;      // hindari rebuild canvas
            _hintLabel.text = hint ?? string.Empty;
        }

        public void PulseObjective()
        {
            if (_accent == null) return;
            // StopCoroutine(string) tidak boleh dipakai: kalau namanya meleset,
            // coroutine lama terus menumpuk. Simpan handle-nya.
            if (_pulseRoutine != null) StopCoroutine(_pulseRoutine);
            _pulseRoutine = StartCoroutine(PulseAccent());
        }

        private Coroutine _pulseRoutine;

        private float _lastHintValue = -1f;
        private Color _accentBase = new Color(0.75f, 0.22f, 0.20f, 0.95f);

        private IEnumerator PulseAccent()
        {
            float t = 0f;
            while (t < 0.9f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Abs(Mathf.Sin(t * 6f));
                _accent.color = new Color(0.95f, 0.35f, 0.30f, Mathf.Lerp(0.55f, 1f, k));
                yield return null;
            }
            _accent.color = new Color(0.75f, 0.22f, 0.20f, 0.95f);
            _pulseRoutine = null;
        }

        /// <summary>Sembunyikan panel misi sepenuhnya (dipakai sebelum masuk gerbang).</summary>
        public void ClearObjective()
        {
            if (_chapterLabel != null) _chapterLabel.text = string.Empty;
            if (_titleLabel != null) _titleLabel.text = string.Empty;
            if (_objectiveLabel != null) _objectiveLabel.text = string.Empty;
            if (_counterLabel != null) _counterLabel.text = string.Empty;
            if (_hintLabel != null) _hintLabel.text = string.Empty;
            if (_objectivePanel != null) _objectivePanel.SetActive(false);
        }

        public void SetHealth(float current, float max)
        {
            // Bar nyawa sekarang memakai HUD milik project (Canvas.prefab +
            // HeroHUD + HUD_forHealth.png), jadi MissionHud tidak menggambar
            // bar lagi. Method ini sengaja dibiarkan kosong supaya pemanggil
            // lama tidak perlu diubah.
        }

        public void FlashDamage()
        {
            _flashUntil = Time.unscaledTime + 0.35f;
        }

        public void ShowSubtitle(string text, float hold = 4.5f)
        {
            if (_subtitleRoutine != null) StopCoroutine(_subtitleRoutine);
            _subtitleRoutine = StartCoroutine(SubtitleRoutine(text, hold));
        }

        private IEnumerator SubtitleRoutine(string text, float hold)
        {
            if (_subtitle != null) _subtitle.text = text;
            yield return FadeGroup(_subtitleGroup, 0f, 1f, 0.35f);
            yield return new WaitForSecondsRealtime(hold);
            yield return FadeGroup(_subtitleGroup, 1f, 0f, 0.5f);
        }

        public void SetPrompt(string text)
        {
            if (_prompt != null) _prompt.text = text ?? string.Empty;
        }

        // ==================================================================
        // YOU DIED — tulisan besar di tengah atas layar
        // ==================================================================

        private void BuildYouDied()
        {
            _youDied = StoryUiStyle.MakeText(_canvas.transform, "YouDied", MissionText.YouDied,
                                             118, new Color(0.72f, 0.06f, 0.05f, 1f),
                                             TextAnchor.MiddleCenter);
            _youDied.fontStyle = FontStyle.Bold;
            StoryUiStyle.Center(_youDied.rectTransform, new Vector2(0f, 300f), new Vector2(1500f, 150f));

            Shadow sh = _youDied.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(3f, -3f);

            _youDiedGroup = _youDied.gameObject.AddComponent<CanvasGroup>();
            _youDiedGroup.alpha = 0f;
        }

        /// <summary>Tampilkan tulisan "YOU DIED" (dipanggil saat pemain mati).</summary>
        public void ShowYouDied()
        {
            if (_youDiedGroup == null) return;
            StopYouDiedRoutine();
            _youDiedRoutine = StartCoroutine(FadeGroup(_youDiedGroup, _youDiedGroup.alpha, 1f, 0.35f));
        }

        public void HideYouDied()
        {
            if (_youDiedGroup == null) return;
            StopYouDiedRoutine();
            _youDiedRoutine = StartCoroutine(FadeGroup(_youDiedGroup, _youDiedGroup.alpha, 0f, 0.3f));
        }

        private Coroutine _youDiedRoutine;

        private void StopYouDiedRoutine()
        {
            if (_youDiedRoutine != null) { StopCoroutine(_youDiedRoutine); _youDiedRoutine = null; }
        }

        public void ShowTitleCard(string title, string sub, float hold)
        {
            if (_titleRoutine != null) StopCoroutine(_titleRoutine);
            _titleRoutine = StartCoroutine(TitleRoutine(title, sub, hold));
        }

        private IEnumerator TitleRoutine(string title, string sub, float hold)
        {
            if (_titleCardTitle != null) _titleCardTitle.text = title;
            if (_titleCardSub != null) _titleCardSub.text = sub;
            if (_titleCard != null) _titleCard.SetActive(true);
            yield return FadeGroup(_titleCardGroup, 0f, 1f, 0.6f);
            yield return new WaitForSecondsRealtime(hold);
            yield return FadeGroup(_titleCardGroup, 1f, 0f, 0.7f);
            if (_titleCard != null) _titleCard.SetActive(false);
        }

        private static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float duration)
        {
            if (g == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                g.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            g.alpha = to;
        }

        private bool _crosshairShown = true;
        private float _vignetteAlpha;

        private void Update()
        {
            if (_vignette != null)
            {
                float target = Time.unscaledTime < _flashUntil ? 0.30f : 0f;
                if (!Mathf.Approximately(_vignetteAlpha, target))
                {
                    // hanya tulis warna kalau nilainya berubah: menulis color tiap
                    // frame memaksa Canvas rebuild dan itu sumber patah-patah.
                    _vignetteAlpha = Mathf.MoveTowards(_vignetteAlpha, target, Time.unscaledDeltaTime * 2.2f);
                    Color c = _vignette.color;
                    c.a = _vignetteAlpha;
                    _vignette.color = c;
                }
            }

            if (_crosshair != null)
            {
                bool show = IsVisible;
                if (show != _crosshairShown)
                {
                    _crosshairShown = show;
                    _crosshair.enabled = show;
                }
            }

            UpdateObjectiveArrow();
        }
    }
}
