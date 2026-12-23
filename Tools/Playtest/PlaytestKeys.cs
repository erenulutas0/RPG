// Not part of the project: Tools/Build-Playtest.ps1 copies it into a checkout's UI folder for one build and takes it out again.
using UnityEngine;

namespace Cryptforge.UI
{
    // The keyboard for a playtest on a computer: the arrows or WASD walk, 1 (or the space bar), 2 and 3 use the skills. The mouse stays the
    // finger: it drags the stick and presses the buttons.
    public sealed class PlaytestKeys : MonoBehaviour
    {
        private HeroMovementInput _movement;
        private Combat.AbilityController _abilities;
        private bool _held;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin() => DontDestroyOnLoad(new GameObject("Playtest Keys").AddComponent<PlaytestKeys>().gameObject);

        private void Update()
        {
            if (_movement == null)
                _movement = FindFirstObjectByType<HeroMovementInput>();
            if (_abilities == null)
                _abilities = FindFirstObjectByType<Combat.AbilityController>();
            Vector2 steer = Vector2.zero;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) steer.y += 1f;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) steer.y -= 1f;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) steer.x += 1f;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) steer.x -= 1f;
            steer = Vector2.ClampMagnitude(steer, 1f);
            if (_movement != null && (steer != Vector2.zero || _held))
                _movement.Hold(steer);
            _held = steer != Vector2.zero;
            if (_abilities == null || Time.timeScale <= 0f)
                return;
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Space)) _abilities.TryUse();
            if (Input.GetKeyDown(KeyCode.Alpha2)) _abilities.TryUse(2, steer);
            if (Input.GetKeyDown(KeyCode.Alpha3)) _abilities.TryUse(3, steer);
        }
    }
}
