using UnityEngine;
using UnityEngine.Audio;

namespace Zindan.Audio
{
    /// <summary>
    /// AudioMixer-backed Golden Slice audio controller that automatically falls back
    /// to ProceduralSfxFactory clips whenever Inspector clips are unassigned.
    /// Supports Clutch ambience ducking and low-frequency heartbeat layering.
    /// </summary>
    public sealed class GoldenSliceAudioManager : MonoBehaviour
    {
        [Header("Optional AudioMixer Routing")]
        [SerializeField] private AudioMixer masterMixer;
        [SerializeField] private AudioMixerGroup ambienceGroup;
        [SerializeField] private AudioMixerGroup heartbeatGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;
        [SerializeField] private string ambienceVolumeParam = "AmbienceVolume";

        [Header("Optional Real AudioClips (Procedural Fallback if Empty)")]
        [SerializeField] private AudioClip tavernAmbienceClip;
        [SerializeField] private AudioClip heartbeatClip;
        [SerializeField] private AudioClip diceRollClip;
        [SerializeField] private AudioClip assistChimeClip;
        [SerializeField] private AudioClip clockBellClip;
        [SerializeField] private AudioClip scarImpactClip;

        private AudioSource _ambienceSource;
        private AudioSource _heartbeatSource;
        private AudioSource _sfxSource;

        private float _targetAmbienceVol = 0.55f;
        private float _targetHeartbeatVol;

        private void Awake()
        {
            if (tavernAmbienceClip == null) tavernAmbienceClip = ProceduralSfxFactory.CreateTavernStormAmbienceClip();
            if (heartbeatClip == null) heartbeatClip = ProceduralSfxFactory.CreateHeartbeatClip();
            if (diceRollClip == null) diceRollClip = ProceduralSfxFactory.CreateDiceRollClip();
            if (assistChimeClip == null) assistChimeClip = ProceduralSfxFactory.CreateAssistChimeClip();
            if (clockBellClip == null) clockBellClip = ProceduralSfxFactory.CreateClockBellClip();
            if (scarImpactClip == null) scarImpactClip = ProceduralSfxFactory.CreateScarImpactClip();

            _ambienceSource = CreateSource("AmbienceSource", ambienceGroup, loop: true);
            _heartbeatSource = CreateSource("HeartbeatSource", heartbeatGroup, loop: true);
            _sfxSource = CreateSource("SfxSource", sfxGroup, loop: false);

            _ambienceSource.clip = tavernAmbienceClip;
            _ambienceSource.volume = _targetAmbienceVol;
            _ambienceSource.Play();

            _heartbeatSource.clip = heartbeatClip;
            _heartbeatSource.volume = 0f;
            _heartbeatSource.Play();
        }

        private void Update()
        {
            float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            if (_ambienceSource != null)
                _ambienceSource.volume = Mathf.Lerp(_ambienceSource.volume, _targetAmbienceVol, k);
            if (_heartbeatSource != null)
                _heartbeatSource.volume = Mathf.Lerp(_heartbeatSource.volume, _targetHeartbeatVol, k);
        }

        public void SetClutchDucking(bool active)
        {
            _targetAmbienceVol = active ? 0.16f : 0.55f;
            _targetHeartbeatVol = active ? 0.72f : 0f;

            if (masterMixer != null && !string.IsNullOrEmpty(ambienceVolumeParam))
            {
                masterMixer.SetFloat(ambienceVolumeParam, active ? -12f : 0f);
            }
        }

        public void PlayDiceRoll() => PlaySfx(diceRollClip, 0.85f);
        public void PlayAssistChime() => PlaySfx(assistChimeClip, 0.95f);
        public void PlayClockBell() => PlaySfx(clockBellClip, 0.9f);
        public void PlayScarImpact() => PlaySfx(scarImpactClip, 1.0f);

        private void PlaySfx(AudioClip clip, float vol)
        {
            if (clip != null && _sfxSource != null)
            {
                _sfxSource.PlayOneShot(clip, vol);
            }
        }

        private AudioSource CreateSource(string name, AudioMixerGroup group, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.outputAudioMixerGroup = group;
            return src;
        }
    }
}
