using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Spawner musuh dengan pola LOOPING SATU-PER-SATU.
    ///
    /// Cara kerja (default):
    ///  - Muncul 1 musuh.
    ///  - Tunggu musuh itu MATI.
    ///  - Beri jeda <see cref="delayAfterDeath"/> detik (biar animasi mati sempat selesai).
    ///  - Munculkan 1 musuh lagi. Begitu seterusnya, tanpa batas.
    ///
    /// Jadi tidak pernah ada dua musuh hidup bersamaan selama maxAlive = 1.
    /// Kalau mau beberapa musuh sekaligus, tinggal naikkan maxAlive.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [Header("Prefab")]
        public GameObject enemyPrefab;

        [Header("Titik Spawn")]
        [Tooltip("Kosongkan = otomatis pakai GameObject ini + cari object bernama 'spawn' di scene.")]
        public Transform[] spawnPoints;
        public bool autoFindByName = true;
        public string spawnPointName = "spawn";
        [Tooltip("Musuh muncul dalam radius acak di sekitar titik spawn.")]
        public float spawnRadius = 0.6f;

        [Header("Loop Spawn")]
        [Tooltip("ON = spawner jalan otomatis begitu scene mulai.")]
        public bool spawnOnStart = true;

        [Tooltip("Jeda sebelum musuh pertama muncul (detik).")]
        public float startDelay = 1.5f;

        [Tooltip("Jeda setelah musuh mati sebelum musuh berikutnya muncul (detik).")]
        public float delayAfterDeath = 1.2f;

        [Tooltip("Jeda antar spawn kalau maxAlive lebih dari 1 (detik).")]
        public float spawnInterval = 1.5f;

        [Tooltip("Jumlah maksimal musuh yang hidup bersamaan. 1 = satu per satu.")]
        public int maxAlive = 1;

        [Tooltip("Total musuh yang akan di-spawn. 0 = tanpa batas (looping selamanya).")]
        public int maxTotal = 0;

        [Tooltip("Musuh menghadap ke arah hero saat muncul.")]
        public bool facePlayerOnSpawn = true;

        [Header("Debug")]
        public bool debugLogs = true;

        private readonly List<GameObject> _alive = new List<GameObject>();
        private int _spawnedTotal;
        private Coroutine _loop;

        public int AliveCount { get { return CountAlive(); } }
        public int SpawnedTotal { get { return _spawnedTotal; } }
        public bool IsRunning { get { return _loop != null; } }

        private void Start()
        {
            if (autoFindByName && (spawnPoints == null || spawnPoints.Length == 0))
                AutoFindSpawnPoints();

            if (spawnOnStart) StartLoop();
        }

        /// <summary>Mulai (atau lanjutkan) loop spawn. Dipanggil otomatis dari Start.</summary>
        public void StartLoop()
        {
            if (_loop != null) return;
            _loop = StartCoroutine(SpawnLoop());
        }

        /// <summary>Hentikan loop spawn.</summary>
        public void StopLoop()
        {
            if (_loop != null)
            {
                StopCoroutine(_loop);
                _loop = null;
            }
        }

        private void AutoFindSpawnPoints()
        {
            List<Transform> found = new List<Transform>();
            GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (GameObject root in roots)
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == spawnPointName) found.Add(t);
                }
            }

            if (found.Count == 0) found.Add(transform);
            spawnPoints = found.ToArray();

            if (debugLogs) Debug.Log("[COMBAT] Spawner menemukan " + spawnPoints.Length + " titik spawn.");
        }

        private IEnumerator SpawnLoop()
        {
            if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

            while (true)
            {
                PruneDead();

                // Sudah mencapai kuota total? Berhenti (kalau maxTotal > 0).
                if (maxTotal > 0 && _spawnedTotal >= maxTotal)
                {
                    if (debugLogs) Debug.Log("[COMBAT] Spawner selesai: total " + _spawnedTotal + " musuh.");
                    break;
                }

                // Masih ada slot kosong? Spawn satu.
                if (CountAlive() < Mathf.Max(1, maxAlive))
                {
                    SpawnOne();

                    // Kalau masih ada slot lain, beri jeda antar spawn.
                    if (CountAlive() < Mathf.Max(1, maxAlive))
                        yield return new WaitForSeconds(Mathf.Max(0.05f, spawnInterval));
                    else
                        yield return new WaitForSeconds(Mathf.Max(0.05f, delayAfterDeath));
                }
                else
                {
                    // Semua slot terisi -> tunggu sampai ada yang mati.
                    yield return null;
                }
            }

            _loop = null;
        }

        /// <summary>Paksa spawn 1 musuh sekarang (buat testing dari Inspector/script lain).</summary>
        [ContextMenu("Spawn 1 Musuh Sekarang")]
        public GameObject SpawnOne()
        {
            if (enemyPrefab == null)
            {
                Debug.LogWarning("[COMBAT] EnemySpawner: Enemy Prefab belum diisi!");
                return null;
            }

            Transform point = PickSpawnPoint();
            Vector2 rnd = Random.insideUnitCircle * spawnRadius;
            Vector3 pos = point.position + new Vector3(rnd.x, 0f, rnd.y);

            Quaternion rot = point.rotation;
            if (facePlayerOnSpawn) rot = RotationTowardsPlayer(pos, rot);

            GameObject go = Instantiate(enemyPrefab, pos, rot);
            _spawnedTotal++;
            go.name = enemyPrefab.name + "_" + _spawnedTotal.ToString("00");
            _alive.Add(go);

            if (debugLogs) Debug.Log("[COMBAT] Spawn " + go.name + " di " + pos);

            return go;
        }

        private Quaternion RotationTowardsPlayer(Vector3 from, Quaternion fallback)
        {
            GameObject player = null;
            try { player = GameObject.FindGameObjectWithTag("Player"); } catch { player = null; }
            if (player == null) return fallback;

            Vector3 dir = player.transform.position - from;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return fallback;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private Transform PickSpawnPoint()
        {
            if (spawnPoints == null || spawnPoints.Length == 0) return transform;

            Transform p = spawnPoints[Random.Range(0, spawnPoints.Length)];
            return p != null ? p : transform;
        }

        private void PruneDead()
        {
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                GameObject go = _alive[i];
                if (go == null) { _alive.RemoveAt(i); continue; }

                Health hp = go.GetComponent<Health>();
                if (hp != null && hp.IsDead) _alive.RemoveAt(i);
            }
        }

        private int CountAlive()
        {
            int n = 0;
            for (int i = 0; i < _alive.Count; i++)
            {
                GameObject go = _alive[i];
                if (go == null) continue;

                Health hp = go.GetComponent<Health>();
                if (hp == null || !hp.IsDead) n++;
            }
            return n;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.6f);
            Transform[] pts = spawnPoints;
            if (pts == null || pts.Length == 0) pts = new Transform[] { transform };
            foreach (Transform t in pts)
            {
                if (t == null) continue;
                Gizmos.DrawWireSphere(t.position, spawnRadius);
            }
        }
    }
}
