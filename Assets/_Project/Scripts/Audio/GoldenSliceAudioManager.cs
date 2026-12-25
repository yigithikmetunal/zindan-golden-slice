using System.Collections.Generic;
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
        [SerializeField] private AudioClip forestAmbienceClip;
        [SerializeField] private AudioClip minesAmbienceClip;
        [SerializeField] private AudioClip undercityAmbienceClip;
        [SerializeField] private AudioClip dungeonAmbienceClip;
        [SerializeField] private AudioClip heartbeatClip;
        [SerializeField] private AudioClip diceRollClip;
        [SerializeField] private AudioClip assistChimeClip;
        [SerializeField] private AudioClip clockBellClip;
        [SerializeField] private AudioClip scarImpactClip;
        [SerializeField] private AudioClip bossRoarClip;
        [SerializeField] private AudioClip warriorSlashClip;
        [SerializeField] private AudioClip mageBoltClip;
        [SerializeField] private AudioClip scoutArrowClip;
        [SerializeField] private AudioClip alchemistFlaskClip;
        [SerializeField] private AudioClip enemyCounterClip;

        private readonly List<AudioClip> _proceduralClips = new List<AudioClip>();

        private AudioSource _ambienceSource;
        private AudioSource _heartbeatSource;
        private AudioSource _sfxSource;
        private AudioSource _attackSfxSource;

        private float _targetAmbienceVol = 0.55f;
        private float _targetHeartbeatVol;
        private string _activeRegionId = "tavern";
        private Coroutine _ambienceCrossfadeRoutine;

        private void Awake()
        {
            if (tavernAmbienceClip == null) tavernAmbienceClip = RegisterProcedural(ProceduralSfxFactory.CreateTavernStormAmbienceClip());
            if (forestAmbienceClip == null) forestAmbienceClip = RegisterProcedural(ProceduralSfxFactory.CreateForestWindAmbienceClip());
            if (minesAmbienceClip == null) minesAmbienceClip = RegisterProcedural(ProceduralSfxFactory.CreateMinesForgeAmbienceClip());
            if (undercityAmbienceClip == null) undercityAmbienceClip = RegisterProcedural(ProceduralSfxFactory.CreateUndercityAmbienceClip());
            if (dungeonAmbienceClip == null) dungeonAmbienceClip = RegisterProcedural(ProceduralSfxFactory.CreateDungeonAmbienceClip());
            if (heartbeatClip == null) heartbeatClip = RegisterProcedural(ProceduralSfxFactory.CreateHeartbeatClip());
            if (diceRollClip == null) diceRollClip = RegisterProcedural(ProceduralSfxFactory.CreateDiceRollClip());
            if (assistChimeClip == null) assistChimeClip = RegisterProcedural(ProceduralSfxFactory.CreateAssistChimeClip());
            if (clockBellClip == null) clockBellClip = RegisterProcedural(ProceduralSfxFactory.CreateClockBellClip());
            if (scarImpactClip == null) scarImpactClip = RegisterProcedural(ProceduralSfxFactory.CreateScarImpactClip());
            if (bossRoarClip == null) bossRoarClip = RegisterProcedural(ProceduralSfxFactory.CreateBossRoarClip());
            if (warriorSlashClip == null) warriorSlashClip = RegisterProcedural(ProceduralSfxFactory.CreateWarriorSlashClip());
            if (mageBoltClip == null) mageBoltClip = RegisterProcedural(ProceduralSfxFactory.CreateMageBoltClip());
            if (scoutArrowClip == null) scoutArrowClip = RegisterProcedural(ProceduralSfxFactory.CreateScoutArrowClip());
            if (alchemistFlaskClip == null) alchemistFlaskClip = RegisterProcedural(ProceduralSfxFactory.CreateAlchemistFlaskClip());
            if (enemyCounterClip == null) enemyCounterClip = RegisterProcedural(ProceduralSfxFactory.CreateEnemyCounterClip());

            _ambienceSource = CreateSource("AmbienceSource", ambienceGroup, loop: true);
            _heartbeatSource = CreateSource("HeartbeatSource", heartbeatGroup, loop: true);
            _sfxSource = CreateSource("SfxSource", sfxGroup, loop: false);
            _attackSfxSource = CreateSource("AttackSfxSource", sfxGroup, loop: false);

            _ambienceSource.clip = tavernAmbienceClip;
            _ambienceSource.volume = _targetAmbienceVol;
            _ambienceSource.Play();

            _heartbeatSource.clip = heartbeatClip;
            _heartbeatSource.volume = 0f;
            _heartbeatSource.Play();
        }

        private void OnDestroy()
        {
            if (_ambienceCrossfadeRoutine != null)
            {
                StopCoroutine(_ambienceCrossfadeRoutine);
                _ambienceCrossfadeRoutine = null;
            }

            for (int i = 0; i < _proceduralClips.Count; i++)
            {
                if (_proceduralClips[i] != null)
                {
                    Destroy(_proceduralClips[i]);
                }
            }
            _proceduralClips.Clear();
        }

        private AudioClip RegisterProcedural(AudioClip clip)
        {
            if (clip != null) _proceduralClips.Add(clip);
            return clip;
        }

        private void Update()
        {
            float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            if (_ambienceSource != null)
                _ambienceSource.volume = Mathf.Lerp(_ambienceSource.volume, _targetAmbienceVol, k);
            if (_heartbeatSource != null)
                _heartbeatSource.volume = Mathf.Lerp(_heartbeatSource.volume, _targetHeartbeatVol, k);
        }

        public void SetRegionAmbience(string regionId)
        {
            string normalized = string.IsNullOrEmpty(regionId) ? "tavern" : regionId.ToLowerInvariant();
            if (_ambienceSource == null || _activeRegionId == normalized) return;
            _activeRegionId = normalized;

            AudioClip nextClip = normalized == "dungeon"
                ? dungeonAmbienceClip
                : normalized == "undercity"
                    ? undercityAmbienceClip
                    : normalized == "mines"
                        ? minesAmbienceClip
                        : normalized == "forest"
                            ? forestAmbienceClip
                            : tavernAmbienceClip;
            if (nextClip == null || _ambienceSource.clip == nextClip) return;

            if (_ambienceCrossfadeRoutine != null) StopCoroutine(_ambienceCrossfadeRoutine);
            _ambienceCrossfadeRoutine = StartCoroutine(CrossfadeAmbienceRoutine(nextClip));
        }

        private System.Collections.IEnumerator CrossfadeAmbienceRoutine(AudioClip nextClip)
        {
            float half = 0.45f;
            float t = 0f;
            float startVol = _ambienceSource.volume;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                _ambienceSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(t / half));
                yield return null;
            }

            _ambienceSource.clip = nextClip;
            _ambienceSource.Play();

            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                _ambienceSource.volume = Mathf.Lerp(0f, _targetAmbienceVol, Mathf.Clamp01(t / half));
                yield return null;
            }

            _ambienceSource.volume = _targetAmbienceVol;
            _ambienceCrossfadeRoutine = null;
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
        public void PlayBossRoar() => PlaySfx(bossRoarClip, 1.0f);

        public void PlayRoleAttackSfx(string roleKey, bool isCritical = false)
        {
            string normalized = string.IsNullOrWhiteSpace(roleKey)
                ? "warrior"
                : roleKey.Trim().ToLowerInvariant();

            AudioClip clip;
            switch (normalized)
            {
                case "warrior":
                case "kael":
                    clip = warriorSlashClip;
                    break;
                case "mage":
                case "mira":
                    clip = mageBoltClip;
                    break;
                case "scout":
                case "doran":
                    clip = scoutArrowClip;
                    break;
                case "alchemist":
                case "vex":
                    clip = alchemistFlaskClip;
                    break;
                case "bard":
                    clip = assistChimeClip;
                    break;
                case "rogue":
                    clip = scoutArrowClip;
                    break;
                default:
                    clip = warriorSlashClip;
                    break;
            }

            float vol = isCritical ? 1.0f : 0.86f;
            float pitch = isCritical ? 1.12f : 1.0f;
            PlayAttackSfx(clip, vol, pitch);
        }

        public void PlayEnemyCounterSfx() => PlayAttackSfx(enemyCounterClip, 0.92f, 0.96f);

        private void PlaySfx(AudioClip clip, float vol)
        {
            if (clip != null && _sfxSource != null)
            {
                _sfxSource.PlayOneShot(clip, vol);
            }
        }

        private void PlayAttackSfx(AudioClip clip, float vol, float pitch)
        {
            if (clip == null) return;
            if (_attackSfxSource != null)
            {
                _attackSfxSource.pitch = pitch;
                _attackSfxSource.PlayOneShot(clip, vol);
                return;
            }

            if (_sfxSource != null)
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
