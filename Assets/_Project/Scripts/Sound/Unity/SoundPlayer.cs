// The built-in Audio module is not enabled in this project (Packages/manifest.json is the owner's to change): AudioSource does
// not exist for these scripts until it is, and naming it would fail the build, as AndroidJavaClass did (AndroidBootClock).
// Project.Gameplay.asmdef defines CRYPTFORGE_AUDIO once com.unity.modules.audio is in the manifest, and this file is empty
// until then (docs/85 section 6).
#if CRYPTFORGE_AUDIO
using System.Collections;
using UnityEngine;

namespace Cryptforge.Sound
{
    // The director's voices as AudioSources: a fixed pool, one to a voice, and one for the floor's loop. Nothing is made or
    // allocated by a play. It has no Update: SoundStage hands it each frame's levels while anything sounds, and nothing else.
    [AddComponentMenu("")]
    public sealed class SoundPlayer : MonoBehaviour, ISoundOutput
    {
        // The loop goes out over this long before another comes in over the same.
        private const float AmbientFade = 1.5f;

        private readonly AudioSource[] _sources = new AudioSource[SoundBook.VoiceCount];
        private readonly float[] _volumes = new float[SoundBook.VoiceCount];
        private readonly float[] _levels = { 1f, 1f, 1f, 1f, 1f };
        private AudioClip[][] _clips;
        private AudioSource _ambient;
        private string _wanted;
        // The loop on now, or coming in; null for none.
        private string _playing;
        private float _ambientLevel;
        private float _ambientFade;
        private bool _isChanging;
        private AudioListener _madeListener;

        public static SoundPlayer Create(Transform parent)
        {
            var root = new GameObject("Sound");
            root.transform.SetParent(parent, false);
            SoundPlayer player = root.AddComponent<SoundPlayer>();
            player.Build();
            return player;
        }

        internal AudioSource SourceOf(int voice) => _sources[voice];
        internal AudioSource Ambient => _ambient;

        private void Build()
        {
            // The game was silent, so its scene hears nothing: the ears go here, their place does not matter to 2D sounds. A
            // listener of another scene does not count: while a restart loads, the last scene's may still stand, and it goes
            // with it.
            if (!HasListener(gameObject.scene))
                _madeListener = gameObject.AddComponent<AudioListener>();
            _clips = new AudioClip[SoundBook.CueCount][];
            for (int i = 0; i < _clips.Length; i++)
            {
                SoundSpec spec = SoundBook.Of((SoundCue)i);
                _clips[i] = new AudioClip[spec.Variants];
                for (int v = 0; v < spec.Variants; v++)
                    _clips[i][v] = Resources.Load<AudioClip>(spec.PathOf(v));
            }
            for (int i = 0; i < _sources.Length; i++)
                _sources[i] = Source("Voice " + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            _ambient = Source("Floor");
            _ambient.loop = true;
            // The pause takes the loop down (SoundStage), not off.
            _ambient.ignoreListenerPause = true;
        }

        private static bool HasListener(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (listener.gameObject.scene == scene)
                    return true;
            }
            return false;
        }

        private AudioSource Source(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.reverbZoneMix = 0f;
            return source;
        }

        public float SecondsOf(SoundCue cue, int variant)
        {
            AudioClip clip = _clips[(int)cue][variant];
            return clip != null ? clip.length : 0f;
        }

        public void Play(SoundPlay play)
        {
            AudioClip clip = _clips[(int)play.Cue][play.Variant];
            if (clip == null)
                return;
            AudioSource source = _sources[play.Voice];
            SoundSpec spec = SoundBook.Of(play.Cue);
            source.Stop();
            source.clip = clip;
            // The run is frozen under a choice and the pause (AudioListener.pause): the tells wait for it, all else rings on.
            source.ignoreListenerPause = !spec.FreezesWithRun;
            source.pitch = play.Pitch;
            _volumes[play.Voice] = play.Volume;
            source.volume = play.Volume * _levels[(int)spec.Category];
            source.Play();
        }

        public void Stop(int voice) => _sources[voice].Stop();

        public void SetLevels(float crowd, float reward, float hero, float danger, float ui, float ambient)
        {
            _levels[(int)SoundCategory.Crowd] = crowd;
            _levels[(int)SoundCategory.Reward] = reward;
            _levels[(int)SoundCategory.Hero] = hero;
            _levels[(int)SoundCategory.Danger] = danger;
            _levels[(int)SoundCategory.Interface] = ui;
            for (int category = 0; category < SoundBook.CategoryCount; category++)
            {
                int first = SoundBook.FirstVoiceOf((SoundCategory)category);
                for (int i = first; i < first + SoundBook.VoicesOf((SoundCategory)category); i++)
                    _sources[i].volume = _volumes[i] * _levels[category];
            }
            _ambientLevel = ambient;
            _ambient.volume = _ambientLevel * _ambientFade;
        }

        public void SetAmbient(string resource)
        {
            if (resource == _wanted)
                return;
            _wanted = resource;
            if (!_isChanging)
                StartCoroutine(ChangeAmbient());
        }

        private IEnumerator ChangeAmbient()
        {
            _isChanging = true;
            while (_playing != _wanted)
            {
                for (; _ambientFade > 0f; _ambientFade -= Time.unscaledDeltaTime / AmbientFade)
                {
                    _ambient.volume = _ambientLevel * _ambientFade;
                    yield return null;
                }
                _ambientFade = 0f;
                _ambient.Stop();
                _ambient.clip = null;
                _playing = _wanted;
                if (_playing == null)
                    break;
                ResourceRequest load = Resources.LoadAsync<AudioClip>(_playing);
                yield return load;
                if (_playing != _wanted || load.asset == null)
                    continue;
                _ambient.clip = (AudioClip)load.asset;
                _ambient.volume = 0f;
                _ambient.Play();
                for (; _ambientFade < 1f && _playing == _wanted; _ambientFade += Time.unscaledDeltaTime / AmbientFade)
                {
                    _ambient.volume = _ambientLevel * _ambientFade;
                    yield return null;
                }
                _ambientFade = Mathf.Min(1f, _ambientFade);
                _ambient.volume = _ambientLevel * _ambientFade;
            }
            _isChanging = false;
        }

        public void SetFrozen(bool frozen) => AudioListener.pause = frozen;

        public void Silence()
        {
            for (int i = 0; i < _sources.Length; i++)
                _sources[i].Stop();
            SetAmbient(null);
        }

        private void OnDestroy()
        {
            // The listener's pause outlives the scene.
            AudioListener.pause = false;
            if (_madeListener != null)
                Destroy(_madeListener);
        }
    }
}
#endif
