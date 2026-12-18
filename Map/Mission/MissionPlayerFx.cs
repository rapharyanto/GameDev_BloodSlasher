using UnityEngine;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Tekstur &amp; material bantu untuk semua efek misi.
    ///
    /// Partikel bawaan Unity memakai tekstur KOTAK kalau tidak diberi peta
    /// alpha, jadi api terlihat seperti kotak-kotak. Di sini dibuat tekstur
    /// lingkaran lembut (radial gradient) sekali saja, lalu dipakai semua
    /// efek api/aura.
    /// </summary>
    public static class MissionFx
    {
        private static Texture2D _softCircle;
        private static Material _additiveMat;

        /// <summary>Tekstur lingkaran lembut 64x64 (alpha memudar ke tepi).</summary>
        public static Texture2D SoftCircle
        {
            get
            {
                if (_softCircle != null) return _softCircle;

                const int size = 64;
                _softCircle = new Texture2D(size, size, TextureFormat.RGBA32, false);
                _softCircle.name = "MissionFx_SoftCircle";
                _softCircle.wrapMode = TextureWrapMode.Clamp;
                _softCircle.filterMode = FilterMode.Bilinear;

                Color[] px = new Color[size * size];
                float centre = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - centre) / centre;
                        float dy = (y - centre) / centre;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        // inti terang, tepi lembut
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a);          // smoothstep
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                _softCircle.SetPixels(px);
                _softCircle.Apply(false, false);
                return _softCircle;
            }
        }

        /// <summary>Material aditif (partikel menyala) dengan tekstur lingkaran lembut.</summary>
        public static Material GlowMaterial
        {
            get
            {
                if (_additiveMat != null) return _additiveMat;

                // Sprites/Default dipakai lebih dulu: shader ini PASTI alpha-blend
                // dan membaca alpha tekstur, jadi partikel tampil sebagai bulatan
                // lembut (bukan kotak). URP Particles/Unlit butuh setelan
                // _Surface/_Blend manual dan mudah salah -> kotak opaque.
                Shader sh = Shader.Find("Sprites/Default");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");

                _additiveMat = new Material(sh);
                _additiveMat.name = "MissionFx_Glow";
                if (_additiveMat.HasProperty("_MainTex")) _additiveMat.SetTexture("_MainTex", SoftCircle);
                if (_additiveMat.HasProperty("_BaseMap")) _additiveMat.SetTexture("_BaseMap", SoftCircle);
                if (_additiveMat.HasProperty("_BaseColor")) _additiveMat.SetColor("_BaseColor", Color.white);
                if (_additiveMat.HasProperty("_Color")) _additiveMat.SetColor("_Color", Color.white);

                // jaga-jaga kalau yang terpakai shader URP: paksa transparan
                if (_additiveMat.HasProperty("_Surface")) _additiveMat.SetFloat("_Surface", 1f);
                if (_additiveMat.HasProperty("_Blend")) _additiveMat.SetFloat("_Blend", 0f);
                if (_additiveMat.HasProperty("_ZWrite")) _additiveMat.SetFloat("_ZWrite", 0f);
                _additiveMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _additiveMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _additiveMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _additiveMat.renderQueue = 3000;
                return _additiveMat;
            }
        }
    }

    /// <summary>
    /// Efek pada pemain setelah memakai pusaka:
    ///   Runic Flintstone -> bilah pedang menyala + trail api di belakang tebasan.
    ///   Ancestral Blood Charm -> aura merah menyala di seluruh tubuh.
    ///
    /// Semua efek dimatikan sampai itemnya benar-benar dipakai, jadi sebelum
    /// itu pemain terlihat normal.
    /// </summary>
    public class MissionPlayerFx : MonoBehaviour
    {
        private TrailRenderer _bladeTrail;
        private Light _bladeLight;
        private ParticleSystem _aura;
        private ParticleSystem _auraSparks;
        private Light _auraLight;

        private bool _fireBlade;
        private bool _bloodAura;

        // ------------------------------------------------------------------

        /// <summary>Bilah pedang menyala terang dengan trail di belakang tebasan.</summary>
        public void SetFireBlade(bool on)
        {
            _fireBlade = on;
            EnsureBladeFx();
            if (_bladeTrail != null)
            {
                _bladeTrail.emitting = on;
                if (!on) _bladeTrail.Clear();
            }
            if (_bladeLight != null)
            {
                _bladeLight.enabled = on;
                _bladeLight.intensity = on ? 3.2f : 0f;
            }
        }

        /// <summary>Aura merah menyala mengelilingi karakter.</summary>
        public void SetBloodAura(bool on)
        {
            _bloodAura = on;
            EnsureAuraFx();
            if (_aura != null)
            {
                if (on) { if (!_aura.isPlaying) _aura.Play(); }
                else { _aura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
            }
            if (_auraSparks != null)
            {
                if (on) { if (!_auraSparks.isPlaying) _auraSparks.Play(); }
                else { _auraSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
            }
            if (_auraLight != null)
            {
                _auraLight.enabled = on;
                _auraLight.intensity = on ? 2.1f : 0f;
            }
        }

        public bool FireBladeActive { get { return _fireBlade; } }
        public bool BloodAuraActive { get { return _bloodAura; } }

        // ------------------------------------------------------------------

        private Transform FindSword()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                string n = all[i].name.ToLowerInvariant();
                if (n.Contains("sword") || n.Contains("blade")) return all[i];
            }
            return null;
        }

        private void EnsureBladeFx()
        {
            if (_bladeTrail != null) return;

            Transform sword = FindSword();
            if (sword == null) return;

            // trail dipasang di ujung bilah; blade memanjang di sumbu Y lokal
            GameObject tip = new GameObject("BladeTrailTip");
            tip.transform.SetParent(sword, false);
            tip.transform.localPosition = new Vector3(0f, 0.55f, 0f);

            TrailRenderer tr = tip.AddComponent<TrailRenderer>();
            tr.time = 0.20f;
            tr.minVertexDistance = 0.02f;
            tr.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.11f), new Keyframe(0.45f, 0.055f), new Keyframe(1f, 0f));
            tr.colorGradient = BuildFireTrailGradient();
            tr.material = MissionFx.GlowMaterial;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;
            tr.numCapVertices = 2;
            tr.alignment = LineAlignment.View;
            _bladeTrail = tr;

            GameObject lightGo = new GameObject("BladeGlow");
            lightGo.transform.SetParent(sword, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.62f, 0.22f);
            l.range = 5.5f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            _bladeLight = l;
        }

        private static Gradient BuildFireTrailGradient()
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(1f, 0.98f, 0.86f), 0f),
                    new GradientColorKey(new Color(1f, 0.62f, 0.16f), 0.35f),
                    new GradientColorKey(new Color(0.55f, 0.12f, 0.03f), 0.75f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.4f),
                    new GradientAlphaKey(0f, 1f)
                });
            g.mode = GradientMode.Blend;
            return g;
        }

        private void EnsureAuraFx()
        {
            if (_aura != null) return;

            GameObject go = new GameObject("BloodAura");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.15f, 0f);   // dari kaki

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);   // naik seperti api
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.19f);    // kecil-kecil, bukan balok
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = Color.white;                                   // warna dari gradient
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = -0.18f;
            main.maxParticles = 220;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 70f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.42f;
            shape.rotation = new Vector3(-90f, 0f, 0f);     // kerucut mengarah ke atas

            // bara bergerak sedikit keluar sambil naik -> terlihat hidup
            //
            // BUG YANG DIPERBAIKI: dulu dipakai vel.radial (mode TwoConstants)
            // sementara vel.x / vel.z masih Constant. Unity menolak campuran mode
            // itu dan melempar error "Particle Velocity must all be in the same
            // mode" tepat saat Ancestral Blood Charm dipakai di misi 2.
            // Sekarang x, y, z memakai mode yang SAMA (TwoConstants); dorongan
            // radial diganti lewat bentuk kerucut + sedikit sebaran x/z.
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            // warna: putih-kuning di dasar -> oranye -> merah -> hilang
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(1f, 0.92f, 0.62f), 0f),
                    new GradientColorKey(new Color(1f, 0.48f, 0.12f), 0.35f),
                    new GradientColorKey(new Color(0.85f, 0.08f, 0.06f), 0.75f),
                    new GradientColorKey(new Color(0.15f, 0.01f, 0.01f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.15f),
                    new GradientAlphaKey(0.55f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = g;

            // mengecil di akhir umur (seperti lidah api yang mati)
            ParticleSystem.SizeOverLifetimeModule szl = ps.sizeOverLifetime;
            szl.enabled = true;
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.35f, 1.15f), new Keyframe(1f, 0.15f));
            szl.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = MissionFx.GlowMaterial;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.sortingFudge = -1f;
            _aura = ps;

            // percikan bara kecil yang terbang lebih tinggi
            GameObject sparkGo = new GameObject("BloodAuraSparks");
            sparkGo.transform.SetParent(transform, false);
            sparkGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            ParticleSystem sp = sparkGo.AddComponent<ParticleSystem>();
            sp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule sm = sp.main;
            sm.duration = 2f;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.045f);
            sm.startColor = new Color(1f, 0.55f, 0.25f, 1f);
            sm.simulationSpace = ParticleSystemSimulationSpace.Local;
            sm.gravityModifier = -0.35f;
            sm.maxParticles = 60;

            ParticleSystem.EmissionModule se = sp.emission;
            se.rateOverTime = 12f;

            ParticleSystem.ShapeModule ss = sp.shape;
            ss.shapeType = ParticleSystemShapeType.Sphere;
            ss.radius = 0.45f;

            ParticleSystemRenderer spr = sparkGo.GetComponent<ParticleSystemRenderer>();
            spr.renderMode = ParticleSystemRenderMode.Billboard;
            spr.sharedMaterial = MissionFx.GlowMaterial;
            spr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spr.receiveShadows = false;
            _auraSparks = sp;

            GameObject lightGo = new GameObject("AuraGlow");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.28f, 0.12f);
            l.range = 5f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            _auraLight = l;
        }
    }
}
