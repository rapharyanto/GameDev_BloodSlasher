using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Spawner musuh.
    /// Taruh script ini di GameObject titik spawn (misal object "spawn" yang sudah kamu buat),
    /// isi Enemy Prefab, lalu atur interval + jumlah maksimal musuh hidup.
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

        [Header("Wave")]
        public bool spawnOnStart = true;
        [Tooltip("Jeda sebelum musuh pertama muncul (detik).")]
        public float startDelay = 1.5f;
        [Tooltip("Jeda antar spawn (detik).")]
        public float spawnInterval = 6f;
        [Tooltip("Jumlah maksimal musuh yang hidup bersamaan.")]
        public int maxAlive = 3;
        [Tooltip("Total musuh yang akan di-spawn. 0 = tanpa batas.")]
        public int maxTotal = 0;

        [Header("Debug")]
        public bool debugLogs = true;

        private readonly List<GameObject> _alive = new List<GameObject>();
        private int _spawnedTotal;
        private Coroutine _loop;

        public int AliveCount { get { return CountAlive(); } }
        public int SpawnedTotal { get { return _spawnedTotal; } }

        private void Start()
        {
            if (autoFindByName && (spawnPoints == null || spawnPoints.Length == 0))
                AutoFindSpawnPoints();

            if (spawnOnStart)
                _loop = StartCoroutine(SpawnLoop());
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

                bool totalHabis = maxTotal > 0 && _spawnedTotal >= maxTotal;
                if (!totalHabis && CountAlive() < maxAlive)
                    SpawnOne();

                if (totalHabis && CountAlive() == 0) break;

                yield return new WaitForSeconds(Mathf.Max(0.1f, spawnInterval));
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

            GameObject go = Instantiate(enemyPrefab, pos, point.rotation);
            _spawnedTotal++;
            go.name = enemyPrefab.name + "_" + _spawnedTotal.ToString("00");
            _alive.Add(go);

            if (debugLogs) Debug.Log("[COMBAT] Spawn " + go.name + " di " + pos);

            return go;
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
