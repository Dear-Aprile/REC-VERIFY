using System;
using UnityEngine;
using RecVerify.VFX;

namespace RecVerify.Audio
{
    public class HorrorAudioManager : MonoBehaviour
    {
        public static HorrorAudioManager Instance { get; private set; }

        private const int SampleRate = 22050;

        [Header("연동 컴포넌트 (Player 오브젝트 연결)")]
        [SerializeField] private BodycamGlitchController glitchController;

        [Header("볼륨 설정 (추후 Settings 메뉴와 연동)")]
        [Range(0f, 1f)][SerializeField] private float masterVolume = 0.85f;
        [Range(0f, 1f)][SerializeField] private float ambientVolume = 0.35f;
        [Range(0f, 1f)][SerializeField] private float sfxVolume = 0.85f;
        [Range(0f, 1f)][SerializeField] private float maxGlitchAudioVolume = 0.55f;

        [Header("외부 효과음 교체 슬롯 (선택 — 비워두면 내장 합성 사운드 자동 재생)")]
        [SerializeField] private AudioClip ambientLoopClip;
        [SerializeField] private AudioClip glitchStaticClip;
        [SerializeField] private AudioClip footstepClip;
        [SerializeField] private AudioClip flashlightClickClip;
        [SerializeField] private AudioClip flashBurstClip;
        [SerializeField] private AudioClip doorToggleClip;
        [SerializeField] private AudioClip doorLockedClip;
        [SerializeField] private AudioClip camcorderAimClip;
        [SerializeField] private AudioClip shutterCaptureClip;
        [SerializeField] private AudioClip terminalBeepClip;
        [SerializeField] private AudioClip terminalOkClip;
        [SerializeField] private AudioClip terminalFailClip;

        // 용도별 독립 오디오 채널 (서로 끊기지 않고 동시에 재생)
        private AudioSource _ambientSource;
        private AudioSource _glitchSource;
        private AudioSource _sfxSource;
        private AudioSource _uiSource;

        // 절차적으로 생성한 기본 오디오 클립 (종료 시 Destroy로 메모리 해제)
        private AudioClip[] _generatedClips;
        private AudioSource _spatialSource;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            SetupAudioSources();
            GenerateFallbackClips();
            StartLoops();
        }

        private void OnEnable()
        {
            // 플래시 이벤트는 기존 BodycamFlashController 수정 없이 바로 구독
            BodycamFlashController.OnFlashFired += HandleFlashFired;
        }

        private void OnDisable()
        {
            BodycamFlashController.OnFlashFired -= HandleFlashFired;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            if (_generatedClips != null)
            {
                for (int i = 0; i < _generatedClips.Length; i++)
                {
                    if (_generatedClips[i] != null)
                    {
                        Destroy(_generatedClips[i]);
                    }
                }
            }
        }

        private void Update()
        {
            // 환경음 볼륨 반영
            if (_ambientSource != null)
            {
                _ambientSource.volume = ambientVolume * masterVolume;
            }

            // 화면 글리치/노이즈 수치에 따라 실시간 치지직 정적 볼륨 제어
            if (_glitchSource != null && glitchController != null)
            {
                float glitch = glitchController.CurrentGlitchLevel;
                float extraNoise = Mathf.Max(0f, glitchController.CurrentNoiseLevel - 0.045f) * 2.2f;
                float intensity = Mathf.Clamp01(glitch * 1.15f + extraNoise);
                float targetVol = intensity * maxGlitchAudioVolume * masterVolume;

                _glitchSource.volume = Mathf.Lerp(_glitchSource.volume, targetVol, Time.deltaTime * 14f);
            }
        }

        private void SetupAudioSources()
        {
            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f; // 2D (전역 환경음)

            _glitchSource = gameObject.AddComponent<AudioSource>();
            _glitchSource.loop = true;
            _glitchSource.spatialBlend = 0f;
            _glitchSource.volume = 0f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.playOnAwake = false;
            _uiSource.spatialBlend = 0f;

            GameObject emitter = new GameObject("SpatialAudioEmitter");
            emitter.transform.SetParent(transform);
            _spatialSource = emitter.AddComponent<AudioSource>();
            _spatialSource.playOnAwake = false;
            _spatialSource.spatialBlend = 1f; // 완전 3D 입체 음향
            _spatialSource.minDistance = 1.0f;
            _spatialSource.maxDistance = 14.0f;
        }

        private void StartLoops()
        {
            _ambientSource.clip = ambientLoopClip;
            _ambientSource.volume = ambientVolume * masterVolume;
            _ambientSource.Play();

            _glitchSource.clip = glitchStaticClip;
            _glitchSource.volume = 0f;
            _glitchSource.Play();
        }

        // ==================== 외부 스크립트 호출 메서드 ====================

        public void PlayFootstep(bool isSprinting, bool isCrouching)
        {
            float vol = isCrouching ? 0.25f : (isSprinting ? 0.65f : 0.42f);
            float pitch = isSprinting
                ? UnityEngine.Random.Range(1.0f, 1.14f)
                : (isCrouching ? UnityEngine.Random.Range(0.76f, 0.88f) : UnityEngine.Random.Range(0.88f, 1.04f));

            PlayOneShot(_sfxSource, footstepClip, vol * sfxVolume, pitch);
        }

        public void PlayFlashlightToggle(bool turnedOn)
        {
            PlayOneShot(_sfxSource, flashlightClickClip, 0.55f * sfxVolume, turnedOn ? 1.08f : 0.88f);
        }

        private void HandleFlashFired(Vector3 origin, Vector3 forward, float range, float spotAngle)
        {
            PlayOneShot(_sfxSource, flashBurstClip, 0.85f * sfxVolume, UnityEngine.Random.Range(0.96f, 1.04f));
        }

        public void PlayDoorToggle(bool opened)
        {
            PlayOneShot(_sfxSource, doorToggleClip, 0.72f * sfxVolume, opened ? 0.94f : 1.08f);
        }

        public void PlayDoorLocked()
        {
            PlayOneShot(_sfxSource, doorLockedClip, 0.75f * sfxVolume, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        public void PlayCamcorderAim(bool isAiming)
        {
            PlayOneShot(_uiSource, camcorderAimClip, 0.42f * sfxVolume, isAiming ? 1.12f : 0.85f);
        }

        public void PlayShutterCapture()
        {
            PlayOneShot(_uiSource, shutterCaptureClip, 0.78f * sfxVolume, 1.0f);
        }

        public void PlayTerminalBeep(float pitch = 1.0f)
        {
            PlayOneShot(_uiSource, terminalBeepClip, 0.4f * sfxVolume, pitch);
        }

        public void PlayTerminalResult(bool success)
        {
            if (success)
            {
                PlayOneShot(_uiSource, terminalOkClip, 0.55f * sfxVolume, 1.0f);
            }
            else
            {
                PlayOneShot(_uiSource, terminalFailClip, 0.75f * sfxVolume, 1.0f);
            }
        }
        public void PlayBehindSound3D(Vector3 worldPos, bool isKnock)
        {
            if (_spatialSource == null) return;
            _spatialSource.transform.position = worldPos;
            AudioClip clip = isKnock ? doorLockedClip : footstepClip;
            PlayOneShot(_spatialSource, clip, (isKnock ? 0.9f : 0.8f) * sfxVolume, isKnock ? 0.85f : 0.92f);
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
        }

        private void PlayOneShot(AudioSource source, AudioClip clip, float volume, float pitch)
        {
            if (source == null || clip == null) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * masterVolume);
        }

        // ==================== 절차적 기본 사운드 합성기 ====================

        private void GenerateFallbackClips()
        {
            var list = new System.Collections.Generic.List<AudioClip>();

            if (ambientLoopClip == null) { ambientLoopClip = CreateAmbientDrone(); list.Add(ambientLoopClip); }
            if (glitchStaticClip == null) { glitchStaticClip = CreateGlitchStatic(); list.Add(glitchStaticClip); }
            if (footstepClip == null) { footstepClip = CreateFootstep(); list.Add(footstepClip); }
            if (flashlightClickClip == null) { flashlightClickClip = CreateClick(); list.Add(flashlightClickClip); }
            if (flashBurstClip == null) { flashBurstClip = CreateFlashBurst(); list.Add(flashBurstClip); }
            if (doorToggleClip == null) { doorToggleClip = CreateDoorToggle(); list.Add(doorToggleClip); }
            if (doorLockedClip == null) { doorLockedClip = CreateDoorLocked(); list.Add(doorLockedClip); }
            if (camcorderAimClip == null) { camcorderAimClip = CreateAimClick(); list.Add(camcorderAimClip); }
            if (shutterCaptureClip == null) { shutterCaptureClip = CreateShutterCapture(); list.Add(shutterCaptureClip); }
            if (terminalBeepClip == null) { terminalBeepClip = CreateBeep(0.07f, 860f, 860f, 0.3f); list.Add(terminalBeepClip); }
            if (terminalOkClip == null) { terminalOkClip = CreateVerifyOk(); list.Add(terminalOkClip); }
            if (terminalFailClip == null) { terminalFailClip = CreateVerifyFail(); list.Add(terminalFailClip); }

            _generatedClips = list.ToArray();
        }

        private AudioClip BuildClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateAmbientDrone()
        {
            // 4.0초 완벽 루프 (정수 주기 배수로 이음새 클릭음 제거)
            int len = SampleRate * 4;
            float[] data = new float[len];
            System.Random rng = new System.Random(101);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float hum = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.28f
                          + Mathf.Sin(2f * Mathf.PI * 55.5f * t) * 0.20f // 0.5Hz 불길한 울렁임
                          + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.08f
                          + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.04f;

                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.03f * (noise - lp); // 낮은 공기 순환(환기구) 소리

                data[i] = Mathf.Clamp(hum + lp * 0.45f, -0.9f, 0.9f);
            }

            // 끝부분 크로스페이드로 노이즈 루프 이음새 부드럽게 처리
            int fade = SampleRate / 10;
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                data[len - fade + i] = data[len - fade + i] * (1f - w) + data[i] * w;
            }
            return BuildClip("Proc_AmbientDrone", data);
        }

        private AudioClip CreateGlitchStatic()
        {
            int len = SampleRate * 2;
            float[] data = new float[len];
            System.Random rng = new System.Random(202);
            float heldSample = 0f;
            int holdCount = 0;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                if (holdCount <= 0)
                {
                    holdCount = rng.Next(2, 11); // 디지털 비트 크러시 느낌
                    heldSample = (float)(rng.NextDouble() * 2.0 - 1.0);
                }
                holdCount--;

                float buzz = Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.14f;
                float gate = (rng.NextDouble() > 0.15) ? 1f : 0.2f;
                data[i] = (heldSample * 0.28f * gate) + buzz;
            }
            return BuildClip("Proc_GlitchStatic", data);
        }

        private AudioClip CreateFootstep()
        {
            int len = (int)(SampleRate * 0.18f);
            float[] data = new float[len];
            System.Random rng = new System.Random(303);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float p = (float)i / len;
                float freq = Mathf.Lerp(115f, 42f, p);
                phase += 2f * Mathf.PI * freq / SampleRate;

                float thud = Mathf.Sin(phase) * Mathf.Exp(-p * 14f) * 0.65f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.18f * (noise - lp);
                float grit = lp * Mathf.Exp(-p * 20f) * 0.55f;

                data[i] = Mathf.Clamp(thud + grit, -0.95f, 0.95f);
            }
            return BuildClip("Proc_Footstep", data);
        }

        private AudioClip CreateClick()
        {
            int len = (int)(SampleRate * 0.045f);
            float[] data = new float[len];
            System.Random rng = new System.Random(404);

            for (int i = 0; i < len; i++)
            {
                float p = (float)i / len;
                float env = Mathf.Exp(-p * 35f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = (noise * 0.5f + Mathf.Sin(p * 180f) * 0.3f) * env;
            }
            return BuildClip("Proc_Click", data);
        }

        private AudioClip CreateFlashBurst()
        {
            // 순간 섬광 파열음 + 뒤따라오는 카메라 플래시 충전음(고주파 미세 스윕)
            int len = (int)(SampleRate * 1.25f);
            float[] data = new float[len];
            System.Random rng = new System.Random(505);
            float lp = 0f;
            float whinePhase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.35f * (noise - lp);

                float pop = lp * Mathf.Exp(-t * 18f) * 0.95f;
                float boom = Mathf.Sin(2f * Mathf.PI * 80f * t) * Mathf.Exp(-t * 10f) * 0.45f;

                float whineFreq = Mathf.Lerp(2100f, 4300f, Mathf.Clamp01(t / 1.25f));
                whinePhase += 2f * Mathf.PI * whineFreq / SampleRate;
                float whineEnv = Mathf.Clamp01((t - 0.06f) * 4f) * Mathf.Exp(-t * 2.1f);
                float whine = Mathf.Sin(whinePhase) * whineEnv * 0.045f; // 귀 아프지 않게 아주 은은하게

                data[i] = Mathf.Clamp(pop + boom + whine, -0.95f, 0.95f);
            }
            return BuildClip("Proc_FlashBurst", data);
        }

        private AudioClip CreateDoorToggle()
        {
            int len = (int)(SampleRate * 0.45f);
            float[] data = new float[len];
            System.Random rng = new System.Random(606);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float p = (float)i / len;
                float latch = Mathf.Sin(2f * Mathf.PI * 220f * ((float)i / SampleRate)) * Mathf.Exp(-p * 30f) * 0.55f;

                float scrapeFreq = Mathf.Lerp(290f, 165f, p);
                phase += 2f * Mathf.PI * scrapeFreq / SampleRate;
                float scrape = Mathf.Sin(phase) * Mathf.Sin(p * Mathf.PI) * 0.16f;

                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.10f * (noise - lp);
                float body = lp * Mathf.Sin(p * Mathf.PI) * 0.45f;

                data[i] = Mathf.Clamp(latch + scrape + body, -0.95f, 0.95f);
            }
            return BuildClip("Proc_DoorToggle", data);
        }

        private AudioClip CreateDoorLocked()
        {
            int len = (int)(SampleRate * 0.28f);
            float[] data = new float[len];
            System.Random rng = new System.Random(707);

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float hit1 = Mathf.Exp(-t * 38f);
                float hit2 = t > 0.11f ? Mathf.Exp(-(t - 0.11f) * 38f) : 0f;
                float env = hit1 + hit2 * 0.85f;
                float tone = Mathf.Sin(2f * Mathf.PI * 160f * t) * 0.4f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
                data[i] = Mathf.Clamp(tone * env, -0.95f, 0.95f);
            }
            return BuildClip("Proc_DoorLocked", data);
        }

        private AudioClip CreateAimClick()
        {
            return CreateBeep(0.06f, 640f, 920f, 0.28f);
        }

        private AudioClip CreateShutterCapture()
        {
            int len = (int)(SampleRate * 0.26f);
            float[] data = new float[len];
            System.Random rng = new System.Random(808);

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float snap1 = Mathf.Exp(-t * 90f) * (float)(rng.NextDouble() * 2.0 - 1.0) * 0.7f;
                float snap2 = t > 0.05f ? Mathf.Exp(-(t - 0.05f) * 80f) * (float)(rng.NextDouble() * 2.0 - 1.0) * 0.55f : 0f;
                float chirp = t > 0.09f ? Mathf.Sin(2f * Mathf.PI * 1180f * t) * Mathf.Exp(-(t - 0.09f) * 24f) * 0.25f : 0f;
                data[i] = Mathf.Clamp(snap1 + snap2 + chirp, -0.95f, 0.95f);
            }
            return BuildClip("Proc_ShutterCapture", data);
        }

        private AudioClip CreateBeep(float duration, float startFreq, float endFreq, float volume)
        {
            int len = (int)(SampleRate * duration);
            float[] data = new float[len];
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float p = (float)i / len;
                float freq = Mathf.Lerp(startFreq, endFreq, p);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(p * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * volume;
            }
            return BuildClip("Proc_Beep", data);
        }

        private AudioClip CreateVerifyOk()
        {
            int len = (int)(SampleRate * 0.36f);
            float[] data = new float[len];

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float f = t < 0.14f ? 587.33f : 880f;
                float localT = t < 0.14f ? t : t - 0.14f;
                float env = Mathf.Exp(-localT * 10f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.32f;
            }
            return BuildClip("Proc_VerifyOk", data);
        }

        private AudioClip CreateVerifyFail()
        {
            int len = (int)(SampleRate * 0.62f);
            float[] data = new float[len];

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                // 불협화 저음 버저 (130Hz + 139Hz)
                float s1 = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 130f * t));
                float s2 = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 139f * t));
                float pulse = (Mathf.Sin(2f * Mathf.PI * 6f * t) > -0.2f) ? 1f : 0.25f;
                float env = Mathf.Clamp01(1f - t / 0.62f) * pulse;
                data[i] = (s1 + s2) * 0.16f * env;
            }
            return BuildClip("Proc_VerifyFail", data);
        }
    }
}