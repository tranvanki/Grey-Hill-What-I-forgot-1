using System;
using UnityEngine;

/// <summary>
/// Procedural horror audio synthesizer & ambient controller for Chapter 4: Floor 3.
/// Generates lightweight cached AudioClips at runtime so every sound cue in the spec
/// (drips, bulb hum, whispers, door creaks, safe clicks, heartbeat, blackout snap) works out-of-the-box.
/// </summary>
public class Floor3AudioSynth : MonoBehaviour
{
    private const int SampleRate = 22050;

    private static AudioClip clipHumLoop;
    private static AudioClip clipWaterDrip;
    private static AudioClip clipWhisper;
    private static AudioClip clipDoorCreak;
    private static AudioClip clipSafeClick;
    private static AudioClip clipSafeUnlock;
    private static AudioClip clipGateUnlock;
    private static AudioClip clipHeartbeat;
    private static AudioClip clipBlackoutSnap;
    private static AudioClip clipGhostFlash;

    private AudioSource humSource;
    private AudioSource heartbeatSource;
    private AudioSource oneShotSource;

    private float nextDripTime;
    private float nextWhisperTime;
    private bool blackoutActive;

    private void Awake()
    {
        EnsureClips();

        humSource = gameObject.AddComponent<AudioSource>();
        humSource.clip = clipHumLoop;
        humSource.loop = true;
        humSource.volume = 0.14f;
        humSource.Play();

        heartbeatSource = gameObject.AddComponent<AudioSource>();
        heartbeatSource.clip = clipHeartbeat;
        heartbeatSource.loop = true;
        heartbeatSource.volume = 0f;
        heartbeatSource.Play();

        oneShotSource = gameObject.AddComponent<AudioSource>();
        oneShotSource.playOnAwake = false;

        nextDripTime = Time.time + UnityEngine.Random.Range(2.5f, 5.5f);
        nextWhisperTime = Time.time + UnityEngine.Random.Range(14f, 24f);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;

        if (Time.time >= nextDripTime)
        {
            oneShotSource.pitch = UnityEngine.Random.Range(0.86f, 1.18f);
            oneShotSource.PlayOneShot(clipWaterDrip, UnityEngine.Random.Range(0.18f, 0.34f));
            nextDripTime = Time.time + UnityEngine.Random.Range(3.2f, 7.5f);
        }

        if (Time.time >= nextWhisperTime)
        {
            PlayWhisper(0.24f);
            nextWhisperTime = Time.time + UnityEngine.Random.Range(22f, 38f);
        }
    }

    public void SetBlackout(bool active)
    {
        blackoutActive = active;
        if (humSource != null)
        {
            humSource.volume = active ? 0.03f : 0.14f;
        }
        if (active)
        {
            PlayBlackoutSnap();
        }
    }

    public void UpdateHeartbeat(float intensity01)
    {
        if (heartbeatSource == null) return;
        float clamped = Mathf.Clamp01(intensity01);
        float targetVol = clamped > 0.02f ? Mathf.Lerp(0.15f, 0.72f, clamped) : 0f;
        heartbeatSource.volume = Mathf.MoveTowards(heartbeatSource.volume, targetVol, Time.deltaTime * 2.5f);
        heartbeatSource.pitch = Mathf.Lerp(0.85f, 1.48f, clamped);
    }

    public void PlayWhisper(float volume = 0.42f)
    {
        oneShotSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
        oneShotSource.PlayOneShot(clipWhisper, volume);
    }

    public void PlayDoorCreak(float volume = 0.55f)
    {
        oneShotSource.pitch = UnityEngine.Random.Range(0.92f, 1.05f);
        oneShotSource.PlayOneShot(clipDoorCreak, volume);
    }

    public void PlaySafeClick()
    {
        oneShotSource.pitch = UnityEngine.Random.Range(0.95f, 1.08f);
        oneShotSource.PlayOneShot(clipSafeClick, 0.55f);
    }

    public void PlaySafeUnlock()
    {
        oneShotSource.pitch = 1f;
        oneShotSource.PlayOneShot(clipSafeUnlock, 0.7f);
    }

    public void PlayGateUnlock()
    {
        oneShotSource.pitch = 1f;
        oneShotSource.PlayOneShot(clipGateUnlock, 0.75f);
    }

    public void PlayBlackoutSnap()
    {
        oneShotSource.pitch = 1f;
        oneShotSource.PlayOneShot(clipBlackoutSnap, 0.78f);
    }

    public void PlayGhostFlash()
    {
        oneShotSource.pitch = 1f;
        oneShotSource.PlayOneShot(clipGhostFlash, 0.65f);
    }

    private static void EnsureClips()
    {
        if (clipHumLoop != null) return;

        clipHumLoop = BuildHumLoop();
        clipWaterDrip = BuildWaterDrip();
        clipWhisper = BuildWhisper();
        clipDoorCreak = BuildDoorCreak();
        clipSafeClick = BuildSafeClick();
        clipSafeUnlock = BuildSafeUnlock();
        clipGateUnlock = BuildGateUnlock();
        clipHeartbeat = BuildHeartbeatLoop();
        clipBlackoutSnap = BuildBlackoutSnap();
        clipGhostFlash = BuildGhostFlash();
    }

    private static AudioClip MakeClip(string name, float duration, Func<float, float, float> generator)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;
            float norm = i / (float)count;
            data[i] = Mathf.Clamp(generator(t, norm), -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildHumLoop()
    {
        return MakeClip("F3_ElectricalHum", 2.0f, (t, n) =>
        {
            float hum = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.45f
                      + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.28f
                      + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.12f;
            float buzz = Mathf.Sin(2f * Mathf.PI * 2.5f * t) * 0.15f + 0.85f;
            return hum * buzz * 0.35f;
        });
    }

    private static AudioClip BuildWaterDrip()
    {
        return MakeClip("F3_WaterDrip", 0.22f, (t, n) =>
        {
            float freq = Mathf.Lerp(780f, 1680f, n * n);
            float env = Mathf.Exp(-n * 11f) * Mathf.Sin(Mathf.Clamp01(n * 18f) * Mathf.PI * 0.5f);
            return Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.8f;
        });
    }

    private static AudioClip BuildWhisper()
    {
        System.Random rng = new System.Random(1402);
        float prev = 0f;
        return MakeClip("F3_Whisper", 1.35f, (t, n) =>
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            prev = prev * 0.82f + white * 0.18f;
            // Two breathy syllables ("Mi-a...")
            float syl1 = Mathf.Exp(-Mathf.Pow((n - 0.25f) / 0.16f, 2f));
            float syl2 = Mathf.Exp(-Mathf.Pow((n - 0.65f) / 0.22f, 2f));
            float env = (syl1 + syl2 * 0.85f) * Mathf.Sin(n * Mathf.PI);
            float formant = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(540f, 380f, n) * t) * 0.35f + 0.65f;
            return prev * formant * env * 0.9f;
        });
    }

    private static AudioClip BuildDoorCreak()
    {
        return MakeClip("F3_DoorCreak", 0.85f, (t, n) =>
        {
            float freq = 140f + 75f * Mathf.Sin(n * Mathf.PI * 3f) + n * 45f;
            float saw = ((t * freq) % 1f) * 2f - 1f;
            float rasp = Mathf.Sin(2f * Mathf.PI * 26f * t) * 0.35f + 0.65f;
            float env = Mathf.Sin(n * Mathf.PI) * (1f - 0.3f * n);
            return saw * rasp * env * 0.45f;
        });
    }

    private static AudioClip BuildSafeClick()
    {
        return MakeClip("F3_SafeClick", 0.06f, (t, n) =>
        {
            float env = Mathf.Exp(-n * 22f);
            float ping = Mathf.Sin(2f * Mathf.PI * 2100f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 3400f * t);
            return ping * env * 0.55f;
        });
    }

    private static AudioClip BuildSafeUnlock()
    {
        return MakeClip("F3_SafeUnlock", 0.42f, (t, n) =>
        {
            float bolt1 = Mathf.Exp(-Mathf.Abs(n - 0.15f) * 35f) * Mathf.Sin(2f * Mathf.PI * 420f * t);
            float bolt2 = Mathf.Exp(-Mathf.Abs(n - 0.55f) * 25f) * Mathf.Sin(2f * Mathf.PI * 280f * t);
            float chime = Mathf.Exp(-Mathf.Max(0f, n - 0.55f) * 8f) * Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.4f;
            return (bolt1 + bolt2 + chime) * 0.75f;
        });
    }

    private static AudioClip BuildGateUnlock()
    {
        return MakeClip("F3_GateUnlock", 0.55f, (t, n) =>
        {
            float clang = Mathf.Exp(-n * 8f) * (Mathf.Sin(2f * Mathf.PI * 310f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 527f * t));
            return clang * 0.6f;
        });
    }

    private static AudioClip BuildHeartbeatLoop()
    {
        return MakeClip("F3_Heartbeat", 0.92f, (t, n) =>
        {
            float lub = Mathf.Exp(-Mathf.Pow((n - 0.12f) / 0.055f, 2f)) * Mathf.Sin(2f * Mathf.PI * 58f * t);
            float dub = Mathf.Exp(-Mathf.Pow((n - 0.30f) / 0.045f, 2f)) * Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.78f;
            return (lub + dub) * 0.95f;
        });
    }

    private static AudioClip BuildBlackoutSnap()
    {
        System.Random rng = new System.Random(303);
        return MakeClip("F3_BlackoutSnap", 0.55f, (t, n) =>
        {
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float pop = Mathf.Exp(-n * 30f) * noise;
            float drop = Mathf.Exp(-n * 4.5f) * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 38f, n) * t);
            return (pop * 0.7f + drop * 0.65f);
        });
    }

    private static AudioClip BuildGhostFlash()
    {
        System.Random rng = new System.Random(404);
        return MakeClip("F3_GhostFlash", 0.6f, (t, n) =>
        {
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f;
            float drone = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 233f * t) * 0.35f;
            float env = Mathf.Sin(n * Mathf.PI) * Mathf.Exp(-n * 1.5f);
            return (drone + noise) * env * 0.8f;
        });
    }
}
