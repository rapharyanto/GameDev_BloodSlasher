using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Helper kecil buat semua SFX combat.
    ///
    /// Kenapa dipisah: biar tiap script suara (langkah, sabetan, darah, growl)
    /// nggak bikin AudioSource sendiri-sendiri dengan setting beda-beda.
    /// Semua suara di sini dibuat 3D (spatialBlend = 1) supaya terdengar dari
    /// posisi karakter di dunia, bukan nempel di telinga kamera.
    ///
    /// Catatan penting soal stereo:
    ///  - Clip HARUS mono. Clip stereo dipaksa Unity jadi 2D (nggak bisa diposisikan).
    ///  - "Stereo" di Unity 3D audio didapat dari posisi sumber + rolloff, bukan dari
    ///    channel file. Jadi mono + spatialBlend 1 = suara berarah kiri/kanan.
    /// </summary>
    public static class CombatSfx
    {
        /// <summary>
        /// Ambil (atau bikin) AudioSource anak bernama <paramref name="childName"/>,
        /// lalu set supaya jadi sumber 3D yang konsisten.
        /// </summary>
        public static AudioSource EnsureSource(GameObject owner, string childName, float heightOffset,
                                              float minDistance, float maxDistance, float volume)
        {
            if (owner == null) return null;

            Transform child = owner.transform.Find(childName);
            if (child == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(owner.transform, false);
                child = go.transform;
            }

            child.localPosition = new Vector3(0f, heightOffset, 0f);

            AudioSource src = child.GetComponent<AudioSource>();
            if (src == null) src = child.gameObject.AddComponent<AudioSource>();

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;                       // 3D
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = Mathf.Max(0.1f, minDistance);
            src.maxDistance = Mathf.Max(src.minDistance + 0.1f, maxDistance);
            src.volume = Mathf.Clamp01(volume);
            src.dopplerLevel = 0f;
            src.spread = 0f;
            src.priority = 128;

            return src;
        }

        /// <summary>Play satu clip dengan variasi pitch acak biar nggak kedengaran robotik.</summary>
        public static void Play(AudioSource src, AudioClip clip, float volumeScale, float pitchJitter)
        {
            if (src == null || clip == null) return;

            float jitter = Mathf.Max(0f, pitchJitter);
            src.pitch = 1f + Random.Range(-jitter, jitter);
            src.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        }

        /// <summary>Pilih satu clip acak dari array (null/kosong = nggak ngapa-ngapain).</summary>
        public static AudioClip Pick(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;

            // hitung dulu yang benar-benar keisi, biar slot kosong di Inspector nggak bikin error
            int valid = 0;
            for (int i = 0; i < clips.Length; i++) if (clips[i] != null) valid++;
            if (valid == 0) return null;

            int pick = Random.Range(0, valid);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                if (pick == 0) return clips[i];
                pick--;
            }
            return clips[0];
        }
    }
}
