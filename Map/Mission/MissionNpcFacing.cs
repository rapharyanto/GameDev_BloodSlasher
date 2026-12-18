using UnityEngine;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Membuat badan NPC TERUS menghadap sebuah target (biasanya pemain).
    ///
    /// Dipakai saat adegan pemberian hadiah misi 2: seluruh warga di sekitar
    /// kepala desa berbalik menatap pemain, bukan menghadap arah jalan terakhir
    /// mereka seperti sebelumnya.
    ///
    /// Kenapa perlu komponen terpisah:
    ///  - VillagerRunner (saat panic = false) tidak menyentuh rotasi, jadi
    ///    men-set rotasi sekali saja sebenarnya sudah cukup,
    ///  - TAPI warga yang masih memakai NpcActor akan di-slerp ke lookTarget
    ///    miliknya sendiri, dan yang dibuat lewat BuildNpc() punya NpcActor
    ///    yang dimatikan.
    /// Jadi satu komponen LateUpdate yang sama dipakai untuk semua kasus.
    ///
    /// Set `enabled = false` (atau hancurkan komponennya) kalau warga harus
    /// kembali bebas berjalan.
    /// </summary>
    public class MissionNpcFacing : MonoBehaviour
    {
        [Tooltip("Target yang ditatap (diisi pemain oleh MissionDirector).")]
        public Transform target;

        [Tooltip("Seberapa cepat badan berputar (makin kecil makin halus). 0 = langsung.")]
        public float turnSpeed = 0f;

        [Tooltip("Rotasi langsung tanpa animasi halus (dipakai saat momen hadiah).")]
        public bool snap = true;

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 dir = target.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0004f) return;

            Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);

            // PENTING: komponen ini HARUS jadi penentu terakhir tiap frame.
            // VillagerRunner/NpcActor menulis transform.rotation di Update, jadi
            // kalau di sini cuma Slerp pelan (mis. 5% per frame), hasil akhirnya
            // "tarik-menarik" dan badan berhenti di sudut acak (terukur: dot ke
            // pemain cuma 0.33). snap atau turnSpeed tinggi = badan benar-benar
            // menghadap pemain.
            if (snap || turnSpeed <= 0.01f)
            {
                transform.rotation = want;
                snap = false;
                return;
            }

            transform.rotation = Quaternion.Slerp(transform.rotation, want,
                                                  Mathf.Clamp01(Time.deltaTime * turnSpeed));
        }

        /// <summary>Putar badan sekarang juga (dipanggil dari director).</summary>
        public void FaceNow()
        {
            if (target == null) return;

            Vector3 dir = target.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0004f) return;
            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }
}
