using System.Collections.Generic;
using UnityEngine;

namespace BloodSlasher.Mission
{
    public enum NpcKind { Blacksmith, Chief, Villager }

    /// <summary>
    /// Membangun aktor 3D dari primitif: blacksmith, kepala desa, warga,
    /// batu altar, dan item (Runic Flintstone, Blood Charm, Healing Brew).
    ///
    /// Catatan: paket karakter dari Asset Store (peasant, blacksmith, chief,
    /// monster mutan) belum di-import ke project ini, jadi NPC dibuat sebagai
    /// stand-in low-poly dari primitif. Semua warnanya sudah disamakan dengan
    /// referensi gambar supaya tetap terbaca sebagai karakter yang dimaksud.
    /// </summary>
    /// <summary>
    /// Pose dasar NPC: lengan DITURUNKAN dan badan tegak.
    ///
    /// Prefab armor Polytope di scene ini tidak punya Animator Controller
    /// (runtimeAnimatorController = null), jadi rig-nya berhenti di pose
    /// default dengan kedua tangan terangkat. Tidak ada animasi yang akan
    /// memperbaikinya, jadi pose dasarnya dirakit di sini: putar tulang
    /// upper-arm sampai lengan bawah mengarah ke bawah, lalu luruskan
    /// lengan bawah dan tangan.
    /// </summary>
    public static class NpcRig
    {
        public static void LowerArms(GameObject go)
        {
            if (go == null) return;

            Animator anim = go.GetComponentInChildren<Animator>(true);
            if (anim == null || !anim.isHuman) return;

            LowerArm(anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                     HumanBodyBones.LeftHand, new Vector3(-0.26f, -1f, 0.04f));
            LowerArm(anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                     HumanBodyBones.RightHand, new Vector3(0.26f, -1f, 0.04f));
        }

        private static void LowerArm(Animator anim, HumanBodyBones upper, HumanBodyBones lower,
                                     HumanBodyBones hand, Vector3 localDir)
        {
            Transform u = anim.GetBoneTransform(upper);
            Transform l = anim.GetBoneTransform(lower);
            if (u == null || l == null) return;

            // arah yang diinginkan, dalam ruang dunia (relatif ke badan karakter)
            Vector3 want = anim.transform.TransformDirection(localDir.normalized);

            Vector3 dir = l.position - u.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion rot = Quaternion.FromToRotation(dir.normalized, want);
                u.rotation = rot * u.rotation;
            }

            // luruskan lengan bawah supaya tidak terlipat
            Transform h = anim.GetBoneTransform(hand);
            if (h != null)
            {
                Vector3 dir2 = h.position - l.position;
                if (dir2.sqrMagnitude > 0.0001f)
                {
                    Quaternion rot2 = Quaternion.FromToRotation(dir2.normalized, want);
                    l.rotation = rot2 * l.rotation;
                }
            }
        }
    }

    /// <summary>Pose diam untuk NPC tanpa animator (blacksmith & kepala desa).</summary>
    public class NpcPose : MonoBehaviour
    {
        private void Start()
        {
            NpcRig.LowerArms(gameObject);
        }
    }

    /// <summary>
    /// Menghias klon Monster05 menjadi CURSED KING yang jelas berbeda dari
    /// monster biasa: tubuh lebih besar & gelap, mahkota berduri, pauldron baja,
    /// jubah, dan cahaya merah di dada.
    ///
    /// Catatan: project ini tidak punya prefab bos tersendiri (hanya paket
    /// Monster05), jadi siluet bos dirakit dari paket itu + ornamen primitif.
    /// </summary>
    public static class BossDecor
    {
        public static void Decorate(GameObject boss, float scale = 1.9f)
        {
            if (boss == null) return;

            boss.transform.localScale = Vector3.one * scale;

            // ---- tinggi & pusat tubuh dari renderer yang ada ----
            Renderer[] rs = boss.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(boss.transform.position, Vector3.one);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                if (rs[i] is ParticleSystemRenderer) continue;
                if (!has) { b = rs[i].bounds; has = true; }
                else b.Encapsulate(rs[i].bounds);
            }

            float height = has ? b.size.y : 2f;
            float halfWidth = has ? b.extents.x : 0.5f;
            float topY = has ? (b.max.y - boss.transform.position.y) : height;
            if (topY < 0.5f) topY = height;

            // bounds diukur dalam satuan DUNIA, sedangkan ornamen ditempel di
            // ruang LOKAL boss yang sudah diskalakan -> bagi dengan scale supaya
            // ukurannya tidak dobel (dulu jubahnya jadi raksasa dan menutupi kamera).
            float inv = 1f / Mathf.Max(0.01f, scale);
            height *= inv;
            halfWidth *= inv;
            topY *= inv;

            Vector3 basePos = boss.transform.position;

            Material iron = MissionActorFactory.Mat(new Color(0.10f, 0.09f, 0.11f), false, 1f, 0.55f);
            Material gold = MissionActorFactory.Mat(new Color(0.85f, 0.68f, 0.22f), true, 0.9f, 0.9f);
            Material ember = MissionActorFactory.Mat(new Color(1f, 0.18f, 0.12f), true, 2.2f);

            GameObject orn = new GameObject("BossOrnaments");
            orn.transform.SetParent(boss.transform, false);

            // ---- mahkota: cincin + 6 duri di atas kepala ----
            // 0.88 x topY: sedikit di bawah puncak mesh (mesh Monster05 punya
            // sirip/ekor di atas kepala, jadi puncak bounds bukan kepala).
            float crownY = topY * 0.88f;
            float crownR = Mathf.Max(0.16f, halfWidth * 0.42f);

            for (int i = 0; i < 6; i++)
            {
                float ang = Mathf.PI * 2f / 6f * i;
                Vector3 p = new Vector3(Mathf.Cos(ang) * crownR, crownY + 0.12f, Mathf.Sin(ang) * crownR);
                MissionActorFactory.Part(PrimitiveType.Cylinder, orn.transform, "CrownSpike" + i,
                                         p, new Vector3(0.045f, 0.16f, 0.045f), Quaternion.identity, gold);
            }

            MissionActorFactory.Part(PrimitiveType.Cylinder, orn.transform, "CrownRing",
                                     new Vector3(0f, crownY + 0.02f, 0f),
                                     new Vector3(crownR * 2f, 0.03f, crownR * 2f),
                                     Quaternion.identity, iron);

            // ---- pauldron (bahu) ----
            MissionActorFactory.Part(PrimitiveType.Sphere, orn.transform, "PauldronL",
                                     new Vector3(-halfWidth * 0.58f, topY * 0.66f, 0f),
                                     new Vector3(0.26f, 0.16f, 0.26f), Quaternion.Euler(0f, 0f, 18f), iron);
            MissionActorFactory.Part(PrimitiveType.Sphere, orn.transform, "PauldronR",
                                     new Vector3(halfWidth * 0.58f, topY * 0.66f, 0f),
                                     new Vector3(0.26f, 0.16f, 0.26f), Quaternion.Euler(0f, 0f, -18f), iron);

            // ---- rune merah di dada ----
            MissionActorFactory.Part(PrimitiveType.Sphere, orn.transform, "ChestRune",
                                     new Vector3(0f, topY * 0.55f, -halfWidth * 0.75f),
                                     new Vector3(0.20f, 0.20f, 0.08f), Quaternion.identity, ember);

            // ---- jubah: TIDAK dipakai ----
            // Kubus tipis sebagai jubah terbaca seperti papan besar dari dekat dan
            // menutupi kamera saat dialog. Siluet bos sudah dibentuk mahkota,
            // pauldron, rune dada, dan aura api, jadi jubah dihapus.

            // ---- aura: cahaya merah besar + partikel bara ----
            GameObject glowGo = new GameObject("BossGlow");
            glowGo.transform.SetParent(boss.transform, false);
            glowGo.transform.localPosition = Vector3.up * (topY * 0.9f);
            Light l = glowGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.16f, 0.12f);
            l.intensity = 7f;
            l.range = 16f;
            l.shadows = LightShadows.None;

            MissionActorFactory.MakeFire(boss.transform, Vector3.up * (topY * 1.05f), 0.22f, 26f,
                                         new Color(1f, 0.55f, 0.30f), new Color(1f, 0.10f, 0.08f));
        }
    }

    /// <summary>
    /// Membersihkan sisa sistem trail demo Drakkar pada aktor misi.
    ///
    /// Klip animasi pedang pemain membawa animation event "StartTrail"/"StopTrail"
    /// yang memanggil DrakkarTrail.Begin() -> DrakkarUpdater.TryAddLate().
    /// Kalau DrakkarUpdater tidak ada di scene, panggilan itu no-op (sudah diberi
    /// guard), tapi trail-nya juga tidak pernah tergambar.
    ///
    /// Sekarang: PEMain memakai DrakkarTrail asli (updater dinyalakan di
    /// MissionDirector), sedangkan monster tetap dibersihkan supaya tidak ada
    /// trail nyasar di tubuh mereka.
    /// </summary>
    public static class MissionTrailCleanup
    {
        /// <summary>
        /// Menyiapkan trail Drakkar milik pemain: komponen diaktifkan, material
        /// dibuat URP-safe (klip tidak magenta), dan referensi AnimationEvents
        /// disambungkan supaya event StartTrail/StopTrail benar-benar bekerja.
        /// </summary>
        public static void EnablePlayerTrail(GameObject player)
        {
            if (player == null) return;

            Drakkar.GameUtils.DrakkarTrail trail = player.GetComponentInChildren<Drakkar.GameUtils.DrakkarTrail>(true);
            if (trail == null)
            {
                Debug.LogWarning("[Mission] DrakkarTrail tidak ada di player; trail pedang dilewati.");
                return;
            }

            trail.enabled = true;

            // material runtime (JANGAN ubah aset): pastikan shader trail tetap
            // transparan & warnanya kelihatan di atas bilah yang menyala
            Material src = trail.TrailMaterial;
            if (src != null)
            {
                Material copy = new Material(src);
                copy.name = src.name + "_Runtime";
                if (copy.HasProperty("_Color1")) copy.SetColor("_Color1", new Color(1f, 0.96f, 0.90f, 0.85f));
                if (copy.HasProperty("_Color2")) copy.SetColor("_Color2", new Color(0.90f, 0.16f, 0.08f, 0f));
                trail.TrailMaterial = copy;
            }

            // AnimationEvents milik pedang harus menunjuk trail ini
            Drakkar.Examples.AnimationEvents[] events =
                player.GetComponentsInChildren<Drakkar.Examples.AnimationEvents>(true);
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i] == null) continue;
                if (events[i].Trail == null) events[i].Trail = trail;
                events[i].enabled = true;
            }

            // pastikan trail mulai dari kondisi bersih (tidak menyala saat idle)
            trail.Clear();
        }

        public static void StripDemoTrail(GameObject go)
        {
            if (go == null) return;

            MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour b = behaviours[i];
                if (b == null) continue;

                string typeName = b.GetType().Name;

                if (typeName == "DrakkarTrail")
                {
                    b.enabled = false;          // tidak mendaftar ke updater
                    continue;
                }

                if (typeName == "AnimationEvents")
                {
                    // kosongkan field referensi komponen (mis. Trail) -> no-op
                    System.Reflection.FieldInfo[] fields = b.GetType().GetFields();
                    for (int f = 0; f < fields.Length; f++)
                    {
                        if (typeof(Component).IsAssignableFrom(fields[f].FieldType))
                            fields[f].SetValue(b, null);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Pose "menunduk ketakutan" untuk NPC (blacksmith sebelum diselamatkan).
    /// Tidak butuh Animator: badan dimiringkan ke depan, direndahkan, dan
    /// tangannya diangkat menutupi kepala. Di-transisi halus saat berdiri.
    ///
    /// Penting: pose lengan DASAR (turun ke samping badan) dirakit lebih dulu,
    /// lalu ketakutan ditambahkan di atasnya — jadi ketika `crouching` dimatikan
    /// blacksmith benar-benar berdiri tegak dengan tangan di bawah, bukan
    /// kembali ke pose default rig yang kedua tangannya terangkat.
    /// </summary>
    public class FearPose : MonoBehaviour
    {
        public bool crouching = true;
        public float crouchTilt = 20f;      // derajat miring ke depan
        [Tooltip("Turun badan manual (meter). Biarkan 0: badan diturunkan otomatis oleh tekukan lutut.")]
        public float crouchDrop = 0f;
        [Tooltip("Sudut tekuk lutut (derajat) supaya terlihat jongkok, bukan tenggelam.")]
        public float kneeBend = 62f;
        [Tooltip("Sudut tekuk paha ke depan (derajat).")]
        public float thighBend = 38f;
        public float speed = 5f;
        public float tremble = 1.2f;        // getar kecil saat ketakutan

        private float _blend;               // 0 = tegak, 1 = menunduk

        /// <summary>
        /// Ambil rotasi badan SAAT INI sebagai dasar pose.
        /// WAJIB dipanggil setelah NPC dihadapkan ke pemain (BeginFirstPerson),
        /// karena Update() menulis transform.localRotation tiap frame — tanpa
        /// sinkronisasi ini badan blacksmith kembali menghadap arah lamanya dan
        /// dialog pemberian reward jadi tidak berhadapan dengan pemain.
        /// </summary>
        public void SyncBaseRotation()
        {
            _baseRot = transform.localRotation;
        }

        /// <summary>Hadapkan badan ke sebuah rotasi dunia (langsung, tanpa nunggu blend).</summary>
        public void FaceWorld(Quaternion worldRotation)
        {
            transform.rotation = worldRotation;
            _baseRot = transform.localRotation;
        }
        private Transform[] _arms;
        private Quaternion[] _armRest;
        private Transform[] _legs;
        private Quaternion[] _legRest;
        private Transform[] _thighs;
        private Quaternion[] _thighRest;
        private Transform[] _feet;
        private Transform _neck;
        private Quaternion _neckRest;
        private Quaternion _neckFear;
        private float _restFootY;
        private Vector3 _baseLocal;
        private Quaternion _baseRot;

        private void Start()
        {
            // NpcPose tidak boleh ikut menggerakkan tulang yang sama.
            NpcPose pose = GetComponent<NpcPose>();
            if (pose != null) pose.enabled = false;
            // pose dasar dulu: tangan turun, lalu disimpan sebagai "rest"
            NpcRig.LowerArms(gameObject);

            _baseLocal = transform.localPosition;
            _baseRot = transform.localRotation;

            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                Transform l = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform r = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if (l != null && r != null)
                {
                    _arms = new[] { l, r };
                    _armRest = new[] { l.localRotation, r.localRotation };
                }

                // lutut ditekuk supaya pose jongkok terlihat wajar (bukan mengapung)
                Transform ll = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                Transform rl = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                if (ll != null && rl != null)
                {
                    _legs = new[] { ll, rl };
                    _legRest = new[] { ll.localRotation, rl.localRotation };
                }

                Transform lt = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                Transform rt = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (lt != null && rt != null)
                {
                    _thighs = new[] { lt, rt };
                    _thighRest = new[] { lt.localRotation, rt.localRotation };
                }

                // tinggi kaki saat berdiri: dipakai untuk mengunci kaki di tanah
                Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lf != null && rf != null)
                {
                    _feet = new[] { lf, rf };
                    _restFootY = Mathf.Min(lf.position.y, rf.position.y);
                }

                // ------------------------------------------------------------
                // KEPALA MENUNDUK.
                // Rig Polytope punya sumbu lokal yang miring, jadi memakai
                // "localRotation * Euler(x,0,0)" bisa memutar kepala ke samping.
                // Di sini arah tulang leher->kepala diputar SEKALI dalam ruang
                // dunia, lalu hasilnya disimpan sebagai rotasi lokal target.
                // ------------------------------------------------------------
                Transform neckB = anim.GetBoneTransform(HumanBodyBones.Neck);
                Transform headB = anim.GetBoneTransform(HumanBodyBones.Head);
                if (neckB != null && headB != null)
                {
                    _neck = neckB;
                    _neckRest = neckB.localRotation;

                    Vector3 toHead = headB.position - neckB.position;
                    if (toHead.sqrMagnitude > 0.0001f)
                    {
                        Vector3 want = (Vector3.down + transform.forward * 0.45f).normalized;
                        Quaternion world = Quaternion.FromToRotation(toHead.normalized, want);
                        neckB.rotation = world * neckB.rotation;
                        _neckFear = neckB.localRotation;
                        neckB.localRotation = _neckRest;
                    }
                }
            }

            _blend = crouching ? 1f : 0f;   // langsung di pose yang benar
        }

        private void Update()
        {
            float target = crouching ? 1f : 0f;
            _blend = Mathf.MoveTowards(_blend, target, Time.unscaledDeltaTime * speed);

            float shake = crouching ? Mathf.Sin(Time.time * 22f) * tremble * _blend : 0f;

            transform.localRotation = _baseRot * Quaternion.Euler(crouchTilt * _blend + shake * 0.4f, shake, 0f);
            transform.localPosition = _baseLocal + Vector3.down * (crouchDrop * _blend);

            if (_arms != null)
            {
                // lengan diangkat ke depan-atas (menutup kepala)
                Quaternion lTarget = _armRest[0] * Quaternion.Euler(-95f * _blend, 0f, 28f * _blend);
                Quaternion rTarget = _armRest[1] * Quaternion.Euler(-95f * _blend, 0f, -28f * _blend);
                _arms[0].localRotation = Quaternion.Slerp(_arms[0].localRotation, lTarget, Time.unscaledDeltaTime * 8f);
                _arms[1].localRotation = Quaternion.Slerp(_arms[1].localRotation, rTarget, Time.unscaledDeltaTime * 8f);
            }

            if (_neck != null)
            {
                // kepala menunduk ke bawah (pose takut), ikut getar sedikit
                Quaternion want = Quaternion.Slerp(_neckRest, _neckFear, _blend);
                if (crouching) want *= Quaternion.Euler(0f, 0f, shake * 0.25f);
                _neck.localRotation = Quaternion.Slerp(_neck.localRotation, want, Time.unscaledDeltaTime * 8f);
            }

            if (_thighs != null)
            {
                Quaternion lTarget = _thighRest[0] * Quaternion.Euler(thighBend * _blend, 0f, 6f * _blend);
                Quaternion rTarget = _thighRest[1] * Quaternion.Euler(thighBend * _blend, 0f, -6f * _blend);
                _thighs[0].localRotation = Quaternion.Slerp(_thighs[0].localRotation, lTarget, Time.unscaledDeltaTime * 6f);
                _thighs[1].localRotation = Quaternion.Slerp(_thighs[1].localRotation, rTarget, Time.unscaledDeltaTime * 6f);
            }

            if (_legs != null)
            {
                // lutut ditekuk -> badan turun sedikit, kaki tetap di tanah
                Quaternion lTarget = _legRest[0] * Quaternion.Euler(-kneeBend * _blend, 0f, 0f);
                Quaternion rTarget = _legRest[1] * Quaternion.Euler(-kneeBend * _blend, 0f, 0f);
                _legs[0].localRotation = Quaternion.Slerp(_legs[0].localRotation, lTarget, Time.unscaledDeltaTime * 6f);
                _legs[1].localRotation = Quaternion.Slerp(_legs[1].localRotation, rTarget, Time.unscaledDeltaTime * 6f);
            }

            // ------------------------------------------------------------
            // AUTO-GROUNDING
            // Tekuk lutut membuat kaki naik; di sini posisi badan diturunkan
            // otomatis sebesar selisihnya supaya TELAPAK KAKI tetap menempel
            // di tanah. Inilah yang dulu bikin blacksmith "mendem" ke tanah:
            // badan diturunkan manual padahal kaki tidak ikut menyesuaikan.
            // ------------------------------------------------------------
            if (_feet != null && _feet[0] != null && _feet[1] != null)
            {
                float nowFootY = Mathf.Min(_feet[0].position.y, _feet[1].position.y);
                float delta = _restFootY - nowFootY;
                if (Mathf.Abs(delta) > 0.0005f)
                {
                    Vector3 p = transform.position;
                    p.y += Mathf.Clamp(delta, -0.35f, 0.35f);
                    transform.position = p;
                }
            }
        }
    }

    public static class MissionActorFactory
    {
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        // ------------------------------------------------------------------
        // Material
        // ------------------------------------------------------------------

        public static Material Mat(Color color, bool emissive = false, float emission = 1.2f, float smooth = 0.15f)
        {
            string key = color.r.ToString("F3") + "_" + color.g.ToString("F3") + "_" +
                         color.b.ToString("F3") + "_" + (emissive ? "e" + emission.ToString("F2") : "n");
            Material m;
            if (MatCache.TryGetValue(key, out m) && m != null) return m;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            m.name = "MissionMat_" + key;

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);

            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * emission);
            }

            MatCache[key] = m;
            return m;
        }

        /// <summary>
        /// Aset dari Asset Store kadang masih memakai shader Built-in
        /// ("Standard"), yang di URP dirender MAGENTA. Helper ini menyalin
        /// material ke Universal Render Pipeline/Lit dengan tekstur + warna +
        /// mode transparansi yang sama, jadi warnanya kembali normal.
        /// </summary>
        public static void EnsureUrpMaterials(GameObject go)
        {
            if (go == null) return;

            Shader urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp == null) return;

            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;

                Material src = r.sharedMaterial;
                if (src == null || src.shader == null) continue;

                string sn = src.shader.name;
                if (sn.IndexOf("Universal Render Pipeline") >= 0) continue;   // sudah URP
                if (sn.IndexOf("Polytope") >= 0) continue;                    // sudah URP (pack)
                if (sn.IndexOf("Sprites") >= 0) continue;
                if (sn.IndexOf("Particles") >= 0) continue;
                if (sn.IndexOf("Skybox") >= 0) continue;

                Material m = new Material(src);
                m.name = src.name + "_URP";
                m.shader = urp;

                Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);

                Color col = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);

                float gloss = src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") : 0.25f;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);

                // mode transparansi/cutout dari shader Standard ikut dipindahkan
                float mode = src.HasProperty("_Mode") ? src.GetFloat("_Mode") : 0f;
                bool transparent = mode >= 2f && mode <= 3f;
                if (transparent)
                {
                    m.SetOverrideTag("RenderType", "Transparent");
                    if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                    if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
                    m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetInt("_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }

                r.sharedMaterial = m;
            }
        }

        public static GameObject Part(PrimitiveType type, Transform parent, string name,
                                       Vector3 localPos, Vector3 localScale, Quaternion localRot,
                                       Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Object.Destroy(c);
                else Object.DestroyImmediate(c);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;

                // NPC primitif tidak perlu membayang: mematikan shadow casting
                // menghapus belasan draw call di shadow pass (scene ini padat).
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return go;
        }

        // ==================================================================
        // NPC
        // ==================================================================

        public static GameObject BuildNpc(NpcKind kind, int variant = 0, Transform parent = null)
        {
            GameObject root = new GameObject(kind + (variant > 0 ? "_" + variant : string.Empty));
            if (parent != null) root.transform.SetParent(parent, false);

            Color skin = new Color(0.78f, 0.60f, 0.45f);
            Color tunic, accent;
            Color beard = new Color(0.20f, 0.16f, 0.14f);
            bool hasBeard = false;
            bool hasHat = false;

            if (kind == NpcKind.Blacksmith)
            {
                tunic = new Color(0.30f, 0.19f, 0.12f);        // kulit gelap
                accent = new Color(0.42f, 0.28f, 0.16f);       // celemek
                beard = new Color(0.15f, 0.11f, 0.09f);
                hasBeard = true;
            }
            else if (kind == NpcKind.Chief)
            {
                tunic = new Color(0.16f, 0.18f, 0.27f);        // jubah biru tua
                accent = new Color(0.79f, 0.64f, 0.24f);       // trim emas
                beard = new Color(0.82f, 0.80f, 0.76f);
                hasBeard = true;
                hasHat = true;
            }
            else
            {
                Color[] pal =
                {
                    new Color(0.24f, 0.34f, 0.52f),
                    new Color(0.46f, 0.32f, 0.19f),
                    new Color(0.30f, 0.40f, 0.22f),
                    new Color(0.66f, 0.56f, 0.28f)
                };
                tunic = pal[Mathf.Abs(variant) % pal.Length];
                accent = new Color(0.55f, 0.42f, 0.26f);
            }

            Material matTunic = Mat(tunic);
            Material matAccent = Mat(accent);
            Material matSkin = Mat(skin);
            Material matBeard = Mat(beard);
            Material matDark = Mat(new Color(0.10f, 0.09f, 0.09f));

            float height = kind == NpcKind.Villager ? 0.92f : 1f;
            float width = kind == NpcKind.Blacksmith ? 1.16f : 1f;

            // badan
            Part(PrimitiveType.Capsule, root.transform, "Torso",
                 new Vector3(0f, 1.02f * height, 0f),
                 new Vector3(0.34f * width, 0.40f * height, 0.30f * width),
                 Quaternion.identity, matTunic);

            // pinggang / ikat
            Part(PrimitiveType.Cylinder, root.transform, "Belt",
                 new Vector3(0f, 0.74f * height, 0f),
                 new Vector3(0.30f * width, 0.045f, 0.28f * width),
                 Quaternion.identity, matDark);

            // kepala
            Part(PrimitiveType.Sphere, root.transform, "Head",
                 new Vector3(0f, 1.54f * height, 0f),
                 new Vector3(0.22f, 0.24f, 0.22f),
                 Quaternion.identity, matSkin);

            // leher
            Part(PrimitiveType.Cylinder, root.transform, "Neck",
                 new Vector3(0f, 1.36f * height, 0f),
                 new Vector3(0.10f, 0.055f, 0.10f),
                 Quaternion.identity, matSkin);

            if (hasBeard)
            {
                Part(PrimitiveType.Cube, root.transform, "Beard",
                     new Vector3(0f, 1.40f * height, 0.10f * height),
                     new Vector3(0.19f, 0.16f * (kind == NpcKind.Chief ? 2.1f : 1.2f), 0.10f),
                     Quaternion.identity, matBeard);
            }

            if (hasHat)
            {
                // helm kepala desa + tanduk
                Part(PrimitiveType.Cylinder, root.transform, "Helm",
                     new Vector3(0f, 1.68f * height, 0f),
                     new Vector3(0.25f, 0.05f, 0.25f),
                     Quaternion.identity, Mat(new Color(0.35f, 0.35f, 0.40f), false, 1f, 0.6f));
                Part(PrimitiveType.Cylinder, root.transform, "HelmTop",
                     new Vector3(0f, 1.76f * height, 0f),
                     new Vector3(0.16f, 0.05f, 0.16f),
                     Quaternion.identity, Mat(new Color(0.42f, 0.42f, 0.46f), false, 1f, 0.6f));
                Part(PrimitiveType.Cube, root.transform, "HornL",
                     new Vector3(-0.20f, 1.72f * height, 0f),
                     new Vector3(0.12f, 0.05f, 0.05f),
                     Quaternion.Euler(0f, 0f, 22f), Mat(new Color(0.80f, 0.76f, 0.66f)));
                Part(PrimitiveType.Cube, root.transform, "HornR",
                     new Vector3(0.20f, 1.72f * height, 0f),
                     new Vector3(0.12f, 0.05f, 0.05f),
                     Quaternion.Euler(0f, 0f, -22f), Mat(new Color(0.80f, 0.76f, 0.66f)));
            }

            if (kind == NpcKind.Blacksmith)
            {
                // celemek kulit
                Part(PrimitiveType.Cube, root.transform, "Apron",
                     new Vector3(0f, 0.92f, 0.17f),
                     new Vector3(0.44f, 0.62f, 0.04f),
                     Quaternion.identity, matAccent);
                // ikat kepala
                Part(PrimitiveType.Cylinder, root.transform, "Band",
                     new Vector3(0f, 1.62f, 0f),
                     new Vector3(0.235f, 0.022f, 0.235f),
                     Quaternion.identity, Mat(new Color(0.55f, 0.16f, 0.14f)));
            }

            if (kind == NpcKind.Chief)
            {
                // jubah menjuntai
                Part(PrimitiveType.Cylinder, root.transform, "Robe",
                     new Vector3(0f, 0.42f, 0f),
                     new Vector3(0.42f, 0.42f, 0.40f),
                     Quaternion.identity, matTunic);
                Part(PrimitiveType.Cylinder, root.transform, "RobeTrim",
                     new Vector3(0f, 0.06f, 0f),
                     new Vector3(0.44f, 0.05f, 0.42f),
                     Quaternion.identity, matAccent);
                // tongkat
                Part(PrimitiveType.Cylinder, root.transform, "Staff",
                     new Vector3(0.40f, 0.95f, 0.06f),
                     new Vector3(0.035f, 0.95f, 0.035f),
                     Quaternion.identity, Mat(new Color(0.28f, 0.20f, 0.13f)));
                Part(PrimitiveType.Sphere, root.transform, "StaffTop",
                     new Vector3(0.40f, 1.93f, 0.06f),
                     new Vector3(0.10f, 0.10f, 0.10f),
                     Quaternion.identity, Mat(new Color(0.85f, 0.25f, 0.20f), true, 1.6f));
            }

            if (kind == NpcKind.Blacksmith)
            {
                // palu di pinggang
                Part(PrimitiveType.Cylinder, root.transform, "HammerHandle",
                     new Vector3(0.34f, 0.72f, 0.02f),
                     new Vector3(0.03f, 0.26f, 0.03f),
                     Quaternion.Euler(0f, 0f, 12f), Mat(new Color(0.35f, 0.24f, 0.15f)));
                Part(PrimitiveType.Cube, root.transform, "HammerHead",
                     new Vector3(0.38f, 0.98f, 0.02f),
                     new Vector3(0.16f, 0.10f, 0.10f),
                     Quaternion.Euler(0f, 0f, 12f), Mat(new Color(0.30f, 0.31f, 0.34f), false, 1f, 0.7f));
            }

            // lengan
            Quaternion armRot = Quaternion.Euler(0f, 0f, 10f);
            Part(PrimitiveType.Capsule, root.transform, "ArmL",
                 new Vector3(-0.26f * width, 1.06f * height, 0f),
                 new Vector3(0.09f, 0.28f * height, 0.09f), armRot, matTunic);
            Part(PrimitiveType.Capsule, root.transform, "ArmR",
                 new Vector3(0.26f * width, 1.06f * height, 0f),
                 new Vector3(0.09f, 0.28f * height, 0.09f), Quaternion.Euler(0f, 0f, -10f), matTunic);

            // tangan
            Part(PrimitiveType.Sphere, root.transform, "HandL",
                 new Vector3(-0.33f * width, 0.80f * height, 0.02f),
                 new Vector3(0.09f, 0.09f, 0.09f), Quaternion.identity, matSkin);
            Part(PrimitiveType.Sphere, root.transform, "HandR",
                 new Vector3(0.33f * width, 0.80f * height, 0.02f),
                 new Vector3(0.09f, 0.09f, 0.09f), Quaternion.identity, matSkin);

            // kaki
            Part(PrimitiveType.Capsule, root.transform, "LegL",
                 new Vector3(-0.11f, 0.34f * height, 0f),
                 new Vector3(0.10f, 0.34f * height, 0.10f), Quaternion.identity, matDark);
            Part(PrimitiveType.Capsule, root.transform, "LegR",
                 new Vector3(0.11f, 0.34f * height, 0f),
                 new Vector3(0.10f, 0.34f * height, 0.10f), Quaternion.identity, matDark);

            NpcActor actor = root.AddComponent<NpcActor>();
            actor.torso = root.transform.Find("Torso");
            actor.head = root.transform.Find("Head");
            actor.root = root.transform;

            // warga punya perilaku "lari panik"; NPC lain cukup diam & menoleh
            if (kind == NpcKind.Villager) root.AddComponent<VillagerRunner>();

            return root;
        }

        // ==================================================================
        // Blacksmith dari prefab Polytope (aset milik user)
        // ==================================================================

        /// <summary>
        /// Menyalin template blacksmith (instance prefab PT_Lowpoly_Armors)
        /// lalu membuang semua set armor kecuali satu, supaya karakternya
        /// bersih (prefab master berisi 6 set yang saling menumpuk).
        /// </summary>
        /// <summary>Varian tampilan untuk model armor Polytope yang sama.</summary>
        public enum NpcLook
        {
            Blacksmith, // rompi merah, tanpa topeng/armor baja
            Chief       // baju coklat polos, tanpa topeng/armor baja, tanpa rompi merah
        }

        public static GameObject BuildBlacksmith(GameObject template, Transform parent, Vector3 worldPos,
                                                 string armorSetPrefix = "PT_Male_Armor_01_A")
        {
            return BuildNpcFromPrefab(template, NpcLook.Blacksmith, parent, worldPos);
        }

        /// <summary>
        /// Blacksmith / kepala desa dari prefab armor Polytope: buang semua set
        /// baja + topeng, sisakan baju (rompi) dengan warna per varian.
        /// </summary>
        public static GameObject BuildNpcFromPrefab(GameObject template, NpcLook look, Transform parent,
                                                    Vector3 worldPos)
        {
            if (template == null) return null;

            GameObject go = Object.Instantiate(template, parent);
            go.name = look == NpcLook.Blacksmith ? "Blacksmith" : "VillageChief";
            go.SetActive(true);
            go.transform.position = worldPos;

            // Bagian yang TIDAK dipakai: semua set baja, topeng/helm, cape,
            // gauntlet, dan kepala/hair/beard cadangan (prefab berisi banyak tumpukan).
            Transform[] children = go.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform c = children[i];
                if (c == null || c == go.transform) continue;
                string n = c.name;

                bool drop = false;
                if (n.Contains("_helmet")) drop = true;                       // topeng/helm baja
                if (n.StartsWith("PT_Male_Armor_01_A")) drop = true;          // set baja A
                if (n.StartsWith("PT_Male_Armor_05_C")) drop = true;          // set baja C
                if (n.Contains("_cape")) drop = true;                         // cape
                if (n.Contains("_gauntlets")) drop = true;                    // sarung tangan baja
                if (n == "PT_Male_Armor_head_10") drop = true;                // kepala bermasker
                if (n == "PT_Male_Armor_hair_20") drop = true;
                if (n == "PT_Male_Armor_beard_20") drop = true;

                if (drop) c.gameObject.SetActive(false);
            }

            // Warna baju: hitam → merah (blacksmith), coklat (chief).
            Color clothA = look == NpcLook.Blacksmith
                ? new Color(0.62f, 0.09f, 0.08f)     // rompi merah
                : new Color(0.42f, 0.27f, 0.15f);    // baju coklat polos
            Color clothB = look == NpcLook.Blacksmith
                ? new Color(0.78f, 0.13f, 0.11f)
                : new Color(0.50f, 0.33f, 0.19f);

            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                Material src = r.sharedMaterial;
                if (src == null) continue;
                Material m = new Material(src);
                if (m.HasProperty("_CLOTH1COLOR")) m.SetColor("_CLOTH1COLOR", clothA);
                if (m.HasProperty("_CLOTH2COLOR")) m.SetColor("_CLOTH2COLOR", clothB);
                if (m.HasProperty("_CLOTH3COLOR")) m.SetColor("_CLOTH3COLOR", clothA);
                if (m.HasProperty("_LEATHER1COLOR")) m.SetColor("_LEATHER1COLOR", new Color(0.30f, 0.18f, 0.10f));
                r.sharedMaterial = m;
            }

            // skala tinggi badan ~1.95 m
            float h = MeasureHeight(go);
            if (h > 0.1f) go.transform.localScale *= 1.95f / h;

            NpcActor actor = go.GetComponent<NpcActor>();
            if (actor == null) actor = go.AddComponent<NpcActor>();
            actor.root = go.transform;

            // Tangan diturunkan (pose tegak) + material dijamin URP (bukan pink)
            if (go.GetComponent<NpcPose>() == null) go.AddComponent<NpcPose>();
            EnsureUrpMaterials(go);

            return go;
        }

        /// <summary>Warga dari prefab peasant (4 model).</summary>
        public static GameObject BuildVillagerPrefab(GameObject prefab, Transform parent, Vector3 worldPos,
                                                     Quaternion rotation)
        {
            if (prefab == null) return null;

            GameObject go = Object.Instantiate(prefab, parent);
            go.name = "Villager";
            go.SetActive(true);
            go.transform.position = worldPos;
            go.transform.rotation = rotation;

            float h = MeasureHeight(go);
            if (h > 0.1f && h < 3.2f)
            {
                float f = 1.78f / h;
                if (f > 0.5f && f < 2f) go.transform.localScale *= f;
            }

            NpcActor actor = go.GetComponent<NpcActor>();
            if (actor == null) actor = go.AddComponent<NpcActor>();
            actor.root = go.transform;

            if (go.GetComponent<VillagerRunner>() == null) go.AddComponent<VillagerRunner>();
            EnsureUrpMaterials(go);

            return go;
        }

        /// <summary>Tinggi renderer gabungan (meter) untuk normalisasi skala.</summary>
        public static float MeasureHeight(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            bool first = true;
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null || !rs[i].gameObject.activeInHierarchy) continue;
                if (first) { b = rs[i].bounds; first = false; }
                else b.Encapsulate(rs[i].bounds);
            }
            return first ? 0f : b.size.y;
        }

        // ==================================================================
        // Runic Flintstone dari prefab batu LowlyPoly + api buatan sendiri
        // ==================================================================

        public static GameObject BuildFlintstoneFromStone(GameObject stoneTemplate, Transform parent,
                                                          Vector3 localPos, float scale = 0.85f)
        {
            if (stoneTemplate == null) return null;

            GameObject root = new GameObject("RunicFlintstone");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            GameObject stone = Object.Instantiate(stoneTemplate, root.transform);
            stone.name = "Stone";
            stone.SetActive(true);
            stone.transform.localPosition = Vector3.zero;
            stone.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);

            // mesh Stone_07 tidak berada di pivot (center offset ~2.6 m),
            // jadi digeser supaya benar-benar berputar di tempatnya.
            Renderer[] rs = stone.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0 && rs[0] != null)
            {
                Vector3 c = rs[0].bounds.center - stone.transform.position;
                stone.transform.localPosition -= c / Mathf.Max(0.001f, stone.transform.lossyScale.x);
            }

            Collider col = stone.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            stone.transform.localScale *= scale;
            EnsureUrpMaterials(stone);

            // efek api + cahaya hangat — api kecil & rapat di batu supaya pemain
            // yang memegangnya tidak terlihat terbakar
            MakeFire(root.transform, Vector3.zero, 0.12f, 34f);

            GameObject glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(root.transform, false);
            Light glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.52f, 0.18f);
            glow.intensity = 2.2f;
            glow.range = 5f;
            glow.shadows = LightShadows.None;
            glowGo.AddComponent<LightFlicker>();

            root.AddComponent<ItemSpin>();
            return root;
        }

        public static GameObject BuildFlintstone(Transform parent, Vector3 localPos)
        {
            GameObject root = new GameObject("RunicFlintstone");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Material rock = Mat(new Color(0.34f, 0.34f, 0.37f), false, 1f, 0.25f);

            // bongkahan batu: dua bola tidak beraturan
            GameObject a = Part(PrimitiveType.Sphere, root.transform, "RockA",
                                Vector3.zero, new Vector3(0.24f, 0.19f, 0.22f),
                                Quaternion.Euler(12f, 24f, 8f), rock);
            a.transform.localScale = new Vector3(0.24f, 0.19f, 0.22f);

            Part(PrimitiveType.Sphere, root.transform, "RockB",
                 new Vector3(0.06f, 0.02f, -0.04f), new Vector3(0.16f, 0.14f, 0.15f),
                 Quaternion.Euler(-20f, 60f, 15f), Mat(new Color(0.28f, 0.28f, 0.31f)));

            MakeFire(root.transform, Vector3.zero, 0.34f, 34f);

            Light glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(root.transform, false);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.52f, 0.18f);
            glow.intensity = 2.4f;
            glow.range = 5f;
            glow.shadows = LightShadows.None;
            glow.gameObject.AddComponent<LightFlicker>();

            root.AddComponent<ItemSpin>();
            return root;
        }

        public static GameObject BuildCharmFromPrefab(GameObject prefab, Transform parent, Vector3 localPos)
        {
            if (prefab != null)
            {
                // pusaka darah: menyala PINK, tanpa api oranye
                GameObject go = BuildItemFromPrefab(prefab, "AncestralBloodCharm", parent, localPos, 0.42f,
                                                   new Color(1f, 0.26f, 0.68f), 2.0f);
                if (go != null)
                {
                    MissionActorFactory.MakeFire(go.transform, Vector3.zero, 0.09f, 14f,
                                                 new Color(1f, 0.72f, 0.92f), new Color(1f, 0.20f, 0.62f));
                    return go;
                }
            }

            return BuildBloodCharm(parent, localPos);
        }

        public static GameObject BuildBloodCharm(Transform parent, Vector3 localPos)
        {
            GameObject root = new GameObject("AncestralBloodCharm");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Material cord = Mat(new Color(0.14f, 0.10f, 0.09f));
            Part(PrimitiveType.Cylinder, root.transform, "CordL",
                 new Vector3(-0.10f, 0.22f, 0f), new Vector3(0.012f, 0.14f, 0.012f),
                 Quaternion.Euler(0f, 0f, -26f), cord);
            Part(PrimitiveType.Cylinder, root.transform, "CordR",
                 new Vector3(0.10f, 0.22f, 0f), new Vector3(0.012f, 0.14f, 0.012f),
                 Quaternion.Euler(0f, 0f, 26f), cord);

            Material bone = Mat(new Color(0.86f, 0.82f, 0.72f));
            Part(PrimitiveType.Sphere, root.transform, "Bead1",
                 new Vector3(-0.05f, 0.36f, 0f), new Vector3(0.05f, 0.05f, 0.05f), Quaternion.identity, bone);
            Part(PrimitiveType.Sphere, root.transform, "Bead2",
                 new Vector3(0.05f, 0.36f, 0f), new Vector3(0.05f, 0.05f, 0.05f), Quaternion.identity, bone);

            Material gold = Mat(new Color(0.79f, 0.64f, 0.24f), false, 1f, 0.75f);
            Part(PrimitiveType.Cylinder, root.transform, "Rim",
                 new Vector3(0f, 0.10f, 0f), new Vector3(0.20f, 0.012f, 0.20f),
                 Quaternion.identity, gold);

            Material blood = Mat(new Color(0.62f, 0.06f, 0.10f), true, 1.1f, 0.85f);
            Part(PrimitiveType.Sphere, root.transform, "Gem",
                 new Vector3(0f, 0.06f, 0f), new Vector3(0.17f, 0.21f, 0.10f), Quaternion.identity, blood);
            Part(PrimitiveType.Sphere, root.transform, "Drip",
                 new Vector3(0f, -0.14f, 0f), new Vector3(0.09f, 0.16f, 0.08f), Quaternion.identity, blood);

            Light glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(root.transform, false);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.20f, 0.22f);
            glow.intensity = 1.8f;
            glow.range = 4.5f;
            glow.shadows = LightShadows.None;
            glow.gameObject.AddComponent<LightFlicker>();

            root.AddComponent<ItemSpin>();
            return root;
        }

        public static GameObject BuildPotion(Transform parent, Vector3 localPos)
        {
            return BuildPotionFromPrefab(null, parent, localPos);
        }

        /// <summary>
        /// Item dari prefab (botol ramuan / charm): instan, skala normal,
        /// glow sesuai warna, berputar & melayang.
        /// </summary>
        public static GameObject BuildItemFromPrefab(GameObject prefab, string name, Transform parent,
                                                     Vector3 localPos, float scale, Color glowColor,
                                                     float highlight, bool flame = false)
        {
            if (prefab == null) return null;

            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            GameObject model = Object.Instantiate(prefab, root.transform);
            model.name = "Model";
            model.SetActive(true);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            // pusatkan mesh (prefab botol kadang tidak di pivot 0)
            Renderer[] rs = model.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0 && rs[0] != null)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) if (rs[i] != null) b.Encapsulate(rs[i].bounds);
                Vector3 off = b.center - model.transform.position;
                model.transform.localPosition -= off;
            }

            float h = MeasureHeight(model);
            float f = (h > 0.05f && h < 6f) ? (scale / h) : 1f;
            model.transform.localScale *= Mathf.Clamp(f, 0.05f, 20f);

            // material botol dari Asset Store masih shader Built-in -> magenta
            EnsureUrpMaterials(model);

            // buang collider bawaan supaya tidak menabrak pemain
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            {
                if (c == null) continue;
                if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
            }

            // Api HANYA untuk item yang memang berapi (Runic Flintstone).
            // Ramuan & charm cukup berkilau sesuai warnanya: dulu ramuan diberi
            // api oranye sehingga terlihat "terbakar", padahal harusnya hijau.
            if (flame && highlight > 0f) MakeFire(root.transform, new Vector3(0f, 0.05f, 0f), 0.10f, 22f);

            GameObject glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(root.transform, false);
            Light glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = glowColor;
            glow.intensity = highlight;
            glow.range = 3.4f;
            glow.shadows = LightShadows.None;
            glowGo.AddComponent<LightFlicker>();

            root.AddComponent<ItemSpin>();
            return root;
        }

        public static GameObject BuildPotionFromPrefab(GameObject prefab, Transform parent, Vector3 localPos)
        {
            if (prefab != null)
            {
                // ramuan hijau terang: cahaya hijau + kilau hijau, TANPA api oranye
                GameObject go = BuildItemFromPrefab(prefab, "HealingPotion", parent, localPos, 0.55f,
                                                   new Color(0.30f, 1f, 0.42f), 2.6f);
                if (go != null)
                {
                    MissionActorFactory.MakeFire(go.transform, Vector3.zero, 0.08f, 12f,
                                                 new Color(0.80f, 1f, 0.80f), new Color(0.20f, 0.95f, 0.35f));
                    return go;
                }
            }

            return BuildPotionPrimitive(parent, localPos);
        }

        private static GameObject BuildPotionPrimitive(Transform parent, Vector3 localPos)
        {
            GameObject root = new GameObject("HealingBrew");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Material glass = Mat(new Color(0.70f, 0.84f, 0.80f), true, 0.35f, 0.95f);
            Material liquid = Mat(new Color(0.22f, 0.78f, 0.38f), true, 1.6f, 0.9f);
            Material cork = Mat(new Color(0.45f, 0.30f, 0.18f));

            Part(PrimitiveType.Cylinder, root.transform, "Body",
                 new Vector3(0f, 0.14f, 0f), new Vector3(0.13f, 0.14f, 0.13f), Quaternion.identity, glass);
            Part(PrimitiveType.Sphere, root.transform, "Shoulder",
                 new Vector3(0f, 0.28f, 0f), new Vector3(0.13f, 0.09f, 0.13f), Quaternion.identity, glass);
            Part(PrimitiveType.Cylinder, root.transform, "Neck",
                 new Vector3(0f, 0.36f, 0f), new Vector3(0.055f, 0.06f, 0.055f), Quaternion.identity, glass);
            Part(PrimitiveType.Cylinder, root.transform, "Liquid",
                 new Vector3(0f, 0.11f, 0f), new Vector3(0.115f, 0.10f, 0.115f), Quaternion.identity, liquid);
            Part(PrimitiveType.Cylinder, root.transform, "Cork",
                 new Vector3(0f, 0.43f, 0f), new Vector3(0.06f, 0.035f, 0.06f), Quaternion.identity, cork);

            Light glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(root.transform, false);
            glow.type = LightType.Point;
            glow.color = new Color(0.45f, 1f, 0.55f);
            glow.intensity = 1.2f;
            glow.range = 3.5f;
            glow.shadows = LightShadows.None;

            root.AddComponent<ItemSpin>();
            return root;
        }

        // ==================================================================
        // Api (partikel) untuk batu & altar
        // ==================================================================

        public static ParticleSystem MakeFire(Transform parent, Vector3 localPos, float radius, float rate,
                                             Color? core = null, Color? mid = null)
        {
            Color c0 = core.HasValue ? core.Value : new Color(1f, 0.94f, 0.66f);
            Color c1 = mid.HasValue ? mid.Value : new Color(1f, 0.52f, 0.13f);
            Color c2 = new Color(c1.r * 0.45f, c1.g * 0.22f, c1.b * 0.18f);

            GameObject go = new GameObject("FireVFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.40f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.14f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(1f, 0.78f, 0.35f, 0.95f);
            // Local: nyala mengikuti batu/obyeknya. World membuat api tertinggal
            // di tempat lama sehingga terlihat seperti karakternya yang terbakar.
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = -0.05f;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = rate;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = 1f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(c0, 0f),
                    new GradientColorKey(c1, 0.45f),
                    new GradientColorKey(c2, 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.15f),
                    new GradientAlphaKey(0.55f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = g;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, 0.45f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0.15f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            // tekstur lingkaran lembut: tanpa ini partikel tampil sebagai KOTAK
            pr.sharedMaterial = MissionFx.GlowMaterial;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;

            ps.Play();
            return ps;
        }

        // ==================================================================
        // Batu altar (lingkaran batu berdiri)
        // ==================================================================

        public static GameObject BuildAltar(Transform parent, Vector3 worldPos, float radius = 7f)
        {
            GameObject root = new GameObject("CursedAltar");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            Material stone = Mat(new Color(0.26f, 0.26f, 0.29f), false, 1f, 0.12f);
            Material rune = Mat(new Color(0.55f, 0.10f, 0.10f), true, 1.4f);

            // lingkaran 8 batu berdiri
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 2f / 8f;
                Vector3 p = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                float h = 1.5f + (i % 3) * 0.35f;

                GameObject stoneGo = Part(PrimitiveType.Cube, root.transform, "StandingStone" + i,
                                          p + Vector3.up * (h * 0.5f),
                                          new Vector3(0.8f, h, 0.45f),
                                          Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 4f * ((i % 2 == 0) ? 1 : -1)),
                                          stone);

                // ukiran merah menyala di sisi dalam
                Part(PrimitiveType.Cube, stoneGo.transform, "Rune",
                     new Vector3(0f, 0.1f, -0.52f), new Vector3(0.28f, 0.5f, 0.03f),
                     Quaternion.identity, rune);
            }

            // altar tengah
            Part(PrimitiveType.Cylinder, root.transform, "Slab",
                 new Vector3(0f, 0.18f, 0f), new Vector3(2.4f, 0.18f, 2.4f), Quaternion.identity, stone);
            Part(PrimitiveType.Cylinder, root.transform, "SlabTop",
                 new Vector3(0f, 0.40f, 0f), new Vector3(1.5f, 0.10f, 1.5f), Quaternion.identity,
                 Mat(new Color(0.32f, 0.30f, 0.33f)));

            // empat brazier api
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 p = new Vector3(Mathf.Cos(ang) * 3.2f, 0f, Mathf.Sin(ang) * 3.2f);
                Part(PrimitiveType.Cylinder, root.transform, "Brazier" + i,
                     p + Vector3.up * 0.55f, new Vector3(0.38f, 0.55f, 0.38f), Quaternion.identity, stone);
                MakeFire(root.transform, p + Vector3.up * 1.15f, 0.30f, 26f);

                Light l = new GameObject("BrazierLight" + i).AddComponent<Light>();
                l.transform.SetParent(root.transform, false);
                l.transform.localPosition = p + Vector3.up * 1.5f;
                l.type = LightType.Point;
                l.color = new Color(1f, 0.55f, 0.20f);
                l.intensity = 3.2f;
                l.range = 9f;
                l.shadows = LightShadows.None;
                l.gameObject.AddComponent<LightFlicker>();
            }

            return root;
        }
    }

    // ======================================================================
    // Perilaku aktor
    // ======================================================================

    /// <summary>Napas/anggukan halus untuk NPC, plus bisa menoleh ke pemain.</summary>
    public class NpcActor : MonoBehaviour
    {
        public Transform root;
        public Transform torso;
        public Transform head;

        [Header("Saat bicara")]
        public bool speaking;
        public Transform lookTarget;

        private Vector3 _torsoBase;
        private Quaternion _rootBase;
        private float _t;
        private float _nodPhase;

        private void Start()
        {
            if (root == null) root = transform;
            if (torso == null) torso = transform.Find("Torso");
            if (head == null) head = transform.Find("Head");

            _torsoBase = torso != null ? torso.localPosition : Vector3.zero;
            _rootBase = root.localRotation;
            _nodPhase = Random.Range(0f, 10f);
        }

        public void FacePoint(Vector3 point)
        {
            Vector3 dir = point - root.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            root.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            _rootBase = root.localRotation;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;

            if (torso != null)
            {
                float bob = Mathf.Sin(_t * (speaking ? 3.4f : 1.7f)) * (speaking ? 0.022f : 0.010f);
                torso.localPosition = _torsoBase + new Vector3(0f, bob, 0f);
            }

            if (head != null)
            {
                float nod = speaking ? Mathf.Sin(_t * 5.2f + _nodPhase) * 5f : Mathf.Sin(_t * 1.1f) * 1.5f;
                head.localRotation = Quaternion.Euler(nod, 0f, 0f);
            }

            if (lookTarget != null)
            {
                Vector3 dir = lookTarget.position - root.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    root.rotation = Quaternion.Slerp(root.rotation, want, dt * 4f);
                }
            }
        }
    }

    /// <summary>Warga yang berlari panik menjauh dari monster terdekat. Tidak pernah mati.</summary>
    public class VillagerRunner : MonoBehaviour
    {
        public float speed = 3.4f;
        public float panicRadius = 26f;
        public float areaRadius = 20f;
        public Vector3 areaCenter;

        [Tooltip("Monster yang dikejar (opsional). Diisi director supaya warga menjauh dari monster.")]
        public Transform threat;

        private Vector3 _dir;
        private float _retargetAt;
        private float _bob;
        private Transform _torso;
        private Quaternion _baseRot;

        public bool panic = true;

        private void Start()
        {
            _torso = transform.Find("Torso");
            _baseRot = transform.rotation;
            PickDirection();
        }

        private void PickDirection()
        {
            if (threat != null)
            {
                Vector3 awayFromThreat = transform.position - threat.position;
                awayFromThreat.y = 0f;
                if (awayFromThreat.sqrMagnitude < 0.01f) awayFromThreat = Random.insideUnitSphere;
                awayFromThreat = awayFromThreat.normalized;

                _dir = Quaternion.Euler(0f, Random.Range(-32f, 32f), 0f) * awayFromThreat;
                _retargetAt = Time.time + Random.Range(0.45f, 1.0f);
                return;
            }

            // menjauh dari pusat area + arah acak, supaya tidak menabrak dinding
            // terus-menerus tapi tetap di dalam area.
            Vector3 away = transform.position - areaCenter;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
            away = away.normalized;

            Vector3 jitter = Quaternion.Euler(0f, Random.Range(-55f, 55f), 0f) * away;
            _dir = Vector3.Slerp(away, jitter, 0.75f).normalized;

            _retargetAt = Time.time + Random.Range(1.1f, 2.6f);
        }

        private float _threatCheckAt;

        /// <summary>Cari monster terdekat (kalau ada). Aman kalau tag belum terdaftar.</summary>
        private void RefreshThreat()
        {
            if (Time.time < _threatCheckAt) return;
            _threatCheckAt = Time.time + 0.7f;

            System.Collections.Generic.List<Transform> monsters = MissionDirector.EnemyTransforms;

            Transform best = null;
            float bestDist = 30f * 30f;

            for (int i = 0; i < monsters.Count; i++)
            {
                if (monsters[i] == null) continue;
                var hp = monsters[i].GetComponent<EPCombat.Health>();
                if (hp != null && hp.IsDead) continue;
                float d = (monsters[i].position - transform.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = monsters[i]; }
            }

            threat = best;
        }

        private void Update()
        {
            if (!panic)
            {
                if (_torso != null)
                {
                    _bob += Time.deltaTime;
                    _torso.localPosition = new Vector3(0f, 1.02f + Mathf.Sin(_bob * 1.6f) * 0.008f, 0f);
                }
                return;
            }

            if (Time.time >= _retargetAt) PickDirection();
            RefreshThreat();

            Vector3 pos = transform.position;
            Vector3 next = pos + _dir * speed * Time.deltaTime;

            // jangan keluar area
            Vector3 flat = next - areaCenter;
            flat.y = 0f;
            if (flat.magnitude > areaRadius)
            {
                _dir = -flat.normalized;
                next = pos + _dir * speed * Time.deltaTime;
            }

            // dinding: raycast pendek ke depan
            if (Physics.Raycast(pos + Vector3.up * 0.9f, _dir, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                PickDirection();
                _dir = -_dir;
                next = pos + _dir * speed * Time.deltaTime;
            }

            // tempel ke tanah
            RaycastHit hit;
            if (Physics.Raycast(next + Vector3.up * 3f, Vector3.down, out hit, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                next.y = hit.point.y;
            }
            else
            {
                next.y = pos.y;
            }

            transform.position = next;

            if (_dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(_dir, Vector3.up), Time.deltaTime * 6f);

            // langkah: badan naik-turun
            if (_torso != null)
            {
                _bob += Time.deltaTime * 9f;
                _torso.localPosition = new Vector3(0f, 1.02f + Mathf.Abs(Mathf.Sin(_bob)) * 0.06f, 0f);
                _torso.localRotation = Quaternion.Euler(8f, 0f, Mathf.Sin(_bob * 0.5f) * 4f);
            }
        }
    }

    /// <summary>Item melayang & berputar pelan.</summary>
    public class ItemSpin : MonoBehaviour
    {
        public float degreesPerSecond = 55f;
        public float bobAmplitude = 0.06f;
        public float bobSpeed = 1.7f;

        private Vector3 _base;
        private float _t;

        private void Start() { _base = transform.localPosition; }

        private void Update()
        {
            _t += Time.deltaTime;
            transform.localRotation = Quaternion.Euler(0f, _t * degreesPerSecond, 0f);
            transform.localPosition = _base + new Vector3(0f, Mathf.Sin(_t * bobSpeed) * bobAmplitude, 0f);
        }
    }

    /// <summary>Api berkedip untuk sumber cahaya item/brazier.</summary>
    public class LightFlicker : MonoBehaviour
    {
        public float baseIntensity = -1f;
        public float amount = 0.35f;
        public float speed = 9f;

        private Light _light;
        private float _t;

        private void Start()
        {
            _light = GetComponent<Light>();
            if (_light != null && baseIntensity < 0f) baseIntensity = _light.intensity;
            _t = Random.Range(0f, 10f);
        }

        private void Update()
        {
            if (_light == null) return;
            _t += Time.deltaTime * speed;
            float n = Mathf.PerlinNoise(_t, baseIntensity) - 0.5f;
            _light.intensity = Mathf.Max(0f, baseIntensity * (1f + n * amount * 2f));
        }
    }
}
