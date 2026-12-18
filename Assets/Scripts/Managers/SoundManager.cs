using UnityEngine;
using BlockOut.Core;
using BlockOut.Network;

namespace BlockOut.Managers
{
    public class SoundManager : MonoBehaviour
    {
        private const string BgmVolumeKey = "BlockOut_BGM_Volume";
        private const string SfxVolumeKey = "BlockOut_SFX_Volume";
        private const float MoveSfxCooldown = 0.05f;

        private static SoundManager _instance;

        [Header("Audio Clips")]
        [SerializeField] private AudioClip bgmClip;
        [SerializeField] private AudioClip clickClip;
        [SerializeField] private AudioClip moveBlockClip;
        [SerializeField] private AudioClip exitGateClip;
        [SerializeField] private AudioClip winClip;
        [SerializeField] private AudioClip loseClip;

        [Header("Audio Sources")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        private float _lastMoveSoundTime = -10f;

        public float BgmVolume { get; private set; } = 0.7f;
        public float SfxVolume { get; private set; } = 1f;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            EnsureAudioSources();
            LoadVolumes();
        }

        private void OnEnable()
        {
            GameEvents.OnButtonClicked += PlayClick;
            GameEvents.OnBlockMoved += HandleBlockMoved;
            GameEvents.OnLevelWon += HandleLevelWon;
            GameEvents.OnLevelLost += HandleLevelLost;
            GameEvents.OnRestartRequested += HandleRestartRequested;
            GameEvents.OnRankedMatchFinished += HandleRankedMatchFinished;
        }

        private void OnDisable()
        {
            GameEvents.OnButtonClicked -= PlayClick;
            GameEvents.OnBlockMoved -= HandleBlockMoved;
            GameEvents.OnLevelWon -= HandleLevelWon;
            GameEvents.OnLevelLost -= HandleLevelLost;
            GameEvents.OnRestartRequested -= HandleRestartRequested;
            GameEvents.OnRankedMatchFinished -= HandleRankedMatchFinished;
        }

        private void Start()
        {
            PlayBgm();
        }

        public void PlayBgm()
        {
            if (bgmSource == null || bgmClip == null)
            {
                return;
            }

            if (bgmSource.clip != bgmClip)
            {
                bgmSource.clip = bgmClip;
            }

            bgmSource.loop = true;
            bgmSource.volume = BgmVolume;
            if (!bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }

        public void PlayClick()
        {
            PlaySfx(clickClip);
        }

        public void PlayMoveBlock()
        {
            if (Time.unscaledTime - _lastMoveSoundTime < MoveSfxCooldown)
            {
                return;
            }

            _lastMoveSoundTime = Time.unscaledTime;
            PlaySfx(moveBlockClip);
        }

        public void PlayExitGate()
        {
            PlaySfx(exitGateClip);
        }

        public void PlayWin()
        {
            PlaySfx(winClip);
        }

        public void PlayLose()
        {
            PlaySfx(loseClip);
        }

        public void SetBgmVolume(float volume)
        {
            BgmVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(BgmVolumeKey, BgmVolume);
            if (bgmSource != null)
            {
                bgmSource.volume = BgmVolume;
            }
        }

        public void SetSfxVolume(float volume)
        {
            SfxVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
            if (sfxSource != null)
            {
                sfxSource.volume = SfxVolume;
            }
        }

        public void SaveVolumeSettings()
        {
            PlayerPrefs.Save();
        }

        private void HandleBlockMoved(bool exitedGate)
        {
            if (exitedGate)
            {
                PlayExitGate();
            }
            else
            {
                PlayMoveBlock();
            }
        }

        private void HandleLevelWon()
        {
            PlayWin();
        }

        private void HandleLevelLost()
        {
            PlayLose();
        }

        private void HandleRestartRequested()
        {
            PlayLose();
        }

        private void HandleRankedMatchFinished(WsMatchFinishedMessage msg)
        {
            if (msg == null)
            {
                return;
            }

            if (msg.won)
            {
                PlayWin();
            }
            else
            {
                PlayLose();
            }
        }

        private void PlaySfx(AudioClip clip)
        {
            if (sfxSource == null || clip == null || SfxVolume <= 0.001f)
            {
                return;
            }

            sfxSource.PlayOneShot(clip, SfxVolume);
        }

        private void EnsureAudioSources()
        {
            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
            }
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
            }
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
        }

        private void LoadVolumes()
        {
            BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumeKey, 0.7f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));

            if (bgmSource != null)
            {
                bgmSource.volume = BgmVolume;
            }
            if (sfxSource != null)
            {
                sfxSource.volume = SfxVolume;
            }
        }
    }
}
