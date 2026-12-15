using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Menyalakan sistem misi di scene yang punya main menu, lalu menyambungkannya
    /// ke StoryFlow.
    ///
    /// Kenapa dipisah dari StoryBootstrap: StoryBootstrap membuat StoryFlow satu
    /// frame setelah scene dimuat, jadi director misi harus menunggu objek itu ada
    /// lebih dulu sebelum bisa dipasang.
    /// </summary>
    public class MissionBootstrap : MonoBehaviour
    {
        private MissionDirector _director;
        private StoryFlow _flow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (GameObject.Find("Menu") == null) return;          // bukan scene menu
            if (FindAnyObjectByType<MissionBootstrap>() != null) return;

            GameObject go = new GameObject("~MissionSystem");
            go.AddComponent<MissionBootstrap>();
        }

        private void Awake()
        {
            transform.SetParent(null, false);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Start()
        {
            StartCoroutine(Hook());
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Scene lain (bukan menu) tidak butuh sistem misi.
            if (!HasMenu()) return;

            StartCoroutine(Hook());
        }

        private static bool HasMenu()
        {
            return GameObject.Find("Menu") != null;
        }

        private IEnumerator Hook()
        {
            // tunggu StoryFlow dibuat StoryBootstrap (butuh 1-2 frame)
            for (int i = 0; i < 60; i++)
            {
                _flow = FindFirstObjectByType<StoryFlow>(FindObjectsInactive.Include);
                if (_flow != null) break;
                yield return null;
            }

            if (_flow == null)
            {
                Debug.LogWarning("[Mission] StoryFlow tidak ditemukan; gameplay misi tidak dipasang.");
                yield break;
            }

            // buang sistem lama (kalau scene di-reload) supaya tidak dobel
            MissionBootstrap[] all = FindObjectsByType<MissionBootstrap>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i] != this)
                {
                    Destroy(all[i].gameObject);
                }
            }

            if (_director == null)
            {
                _director = gameObject.GetComponent<MissionDirector>();
                if (_director == null) _director = gameObject.AddComponent<MissionDirector>();
            }

            _director.Build();
            _flow.missionDirector = _director;

            yield return null;

            Debug.Log("[Mission] Sistem misi siap dan tersambung ke StoryFlow.");
        }
    }
}
