using UnityEngine;
using Drakkar.GameUtils;

namespace Drakkar.Examples
{
	public class AnimationEvents : MonoBehaviour
	{
		public DrakkarTrail Trail;

		public void StartTrail()
		{
			// Null-safe: clip Fire_Idle / slash* di project ini masih membawa
			// animation event "StartTrail"/"StopTrail" sisa demo DrakkarTrail.
			// Tanpa guard, event itu melempar NullReferenceException tiap idle
			// dan (kalau Console "Error Pause" aktif) menghentikan game.
			if (Trail == null) return;
			Trail.Begin();
		}

		public void StopTrail()
		{
			if (Trail == null) return;
			Trail.End();
		}
	}
}