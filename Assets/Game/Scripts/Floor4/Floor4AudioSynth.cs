using UnityEngine;

/// <summary>
/// Runtime procedural horror audio synthesizer for Chapter 5: Floor 4 & both Ending Cutscenes.
/// Zero external audio assets required; all clips are synthesized cleanly once on Awake and cached.
/// </summary>
public class Floor4AudioSynth : MonoBehaviour
{
    private const int SampleRate = 22050;

    private AudioSource sfxSource;
    private AudioSource ambientSource;
    private AudioSource pianoSource;
    private AudioSource heartbeatSource;
    private AudioSource sirenSource;

    private AudioClip rainDroneClip;
    private AudioClip pianoLoopClip;
    private AudioClip mirrorKnockClip;
    private AudioClip doorCreakClip;
    private AudioClip bossFootstepClip;
    private AudioClip bossRoarClip;
    private AudioClip furnitureSmashClip;
    private AudioClip backstepScuffleClip;
    private AudioClip domainShatterClip;
    private AudioClip heavyBonkClip;
    private AudioClip muffledDroneClip;
    private AudioClip blackoutCrunchClip;
    private AudioClip sirenPulseClip;
    private AudioClip dawnChordClip;
    private AudioClip heartbeatClip;
    private AudioClip pianoThreeNotesClip;

    private float nextHeartbeatTime;

    private void Awake()
    {
        sfxSource = CreateSource("F4_SFX", false, 0.85f);
        ambientSource = CreateSource("F4_Ambient", true, 0.24f);
        pianoSource = CreateSource("F4_Piano", true, 0.0f);
        heartbeatSource = CreateSource("F4_Heartbeat", false, 0.65f);
        sirenSource = CreateSource("F4_Siren", true, 0.0f);

        BuildClips();
    }

    private AudioSource CreateSource(string label, bool loop, float vol)
    {
        GameObject child = new GameObject(label);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.volume = vol;
        src.spatialBlend = 0f;
        return src;
    }

    private void BuildClips()
    {
        rainDroneClip = SynthesizeRainDrone(4.0f);
        pianoLoopClip = SynthesizeMelancholicPianoLoop();
        pianoThreeNotesClip = SynthesizePianoThreeNotes();
        mirrorKnockClip = SynthesizeMirrorKnock();
        doorCreakClip = SynthesizeDoorCreak();
        bossFootstepClip = SynthesizeBossFootstep();
        bossRoarClip = SynthesizeBossRoar();
        furnitureSmashClip = SynthesizeFurnitureSmash();
        backstepScuffleClip = SynthesizeBackstepScuffle();
        domainShatterClip = SynthesizeDomainShatter();
        heavyBonkClip = SynthesizeHeavyBonk();
        muffledDroneClip = SynthesizeMuffledDrone(3.0f);
        blackoutCrunchClip = SynthesizeBlackoutCrunch();
        sirenPulseClip = SynthesizePoliceSiren(2.4f);
        dawnChordClip = SynthesizeDawnChord();
        heartbeatClip = SynthesizeHeartbeat();
    }

    // ── Public Playback API ────────────────────────────────────────────────────────

    public void StartLoungeRainAmbient(float volume = 0.22f)
    {
        if (ambientSource == null) return;
        ambientSource.clip = rainDroneClip;
        ambientSource.volume = volume;
        if (!ambientSource.isPlaying) ambientSource.Play();
    }

    public void StartMuffledUnconsciousDrone(float volume = 0.34f)
    {
        if (ambientSource == null) return;
        ambientSource.clip = muffledDroneClip;
        ambientSource.volume = volume;
        ambientSource.Play();
    }

    public void StopAmbient()
    {
        if (ambientSource != null && ambientSource.isPlaying) ambientSource.Stop();
    }

    public void SetPostBossPianoVolume(float volume)
    {
        if (pianoSource == null) return;
        if (volume > 0.005f)
        {
            if (pianoSource.clip != pianoLoopClip) pianoSource.clip = pianoLoopClip;
            if (!pianoSource.isPlaying) pianoSource.Play();
            pianoSource.volume = Mathf.Clamp01(volume);
        }
        else
        {
            pianoSource.volume = 0f;
            if (pianoSource.isPlaying) pianoSource.Stop();
        }
    }

    public void SetPoliceSiren(bool active, float volume = 0.22f)
    {
        if (sirenSource == null) return;
        if (active)
        {
            sirenSource.clip = sirenPulseClip;
            sirenSource.volume = volume;
            if (!sirenSource.isPlaying) sirenSource.Play();
        }
        else
        {
            sirenSource.Stop();
        }
    }

    public void TickHeartbeat(float intensity01)
    {
        if (intensity01 <= 0.05f || heartbeatSource == null) return;
        float interval = Mathf.Lerp(1.15f, 0.42f, Mathf.Clamp01(intensity01));
        if (Time.time >= nextHeartbeatTime)
        {
            heartbeatSource.volume = Mathf.Lerp(0.25f, 0.85f, intensity01);
            heartbeatSource.PlayOneShot(heartbeatClip);
            nextHeartbeatTime = Time.time + interval;
        }
    }

    public void PlayPianoThreeNotes() => PlayOneShot(pianoThreeNotesClip, 0.72f);
    public void PlayMirrorKnock() => PlayOneShot(mirrorKnockClip, 0.92f);
    public void PlayDoorCreak() => PlayOneShot(doorCreakClip, 0.65f);
    public void PlayBossFootstep() => PlayOneShot(bossFootstepClip, 0.75f);
    public void PlayBossRoar() => PlayOneShot(bossRoarClip, 0.85f);
    public void PlayFurnitureSmash() => PlayOneShot(furnitureSmashClip, 0.95f);
    public void PlayBackstepScuffle() => PlayOneShot(backstepScuffleClip, 0.68f);
    public void PlayDomainShatter() => PlayOneShot(domainShatterClip, 0.90f);
    public void PlayHeavyBonk() => PlayOneShot(heavyBonkClip, 1.0f);
    public void PlayBlackoutCrunch() => PlayOneShot(blackoutCrunchClip, 1.0f);
    public void PlayDawnChord() => PlayOneShot(dawnChordClip, 0.65f);

    private void PlayOneShot(AudioClip clip, float volume)
    {
        if (sfxSource != null && clip != null)
        {
            sfxSource.PlayOneShot(clip, volume);
        }
    }

    // ── Procedural Wave Generators ─────────────────────────────────────────────────

    private static AudioClip CreateClip(string name, float duration, System.Func<int, float, float> gen)
    {
        int samples = Mathf.Max(64, Mathf.CeilToInt(duration * SampleRate));
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            data[i] = Mathf.Clamp(gen(i, t), -1f, 1f);
        }
        AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float SoftClip(float x) => (float)System.Math.Tanh(x);

    private static float HashNoise(int n)
    {
        n = (n << 13) ^ n;
        int m = (n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff;
        return 1.0f - m / 1073741824.0f;
    }

    private AudioClip SynthesizeRainDrone(float duration)
    {
        float lp = 0f;
        return CreateClip("F4_RainDrone", duration, (i, t) =>
        {
            float n = HashNoise(i);
            lp = lp * 0.92f + n * 0.08f;
            float wind = Mathf.Sin(t * 2f * Mathf.PI * 52f) * 0.14f + Mathf.Sin(t * 2f * Mathf.PI * 0.5f) * 0.05f;
            return (lp * 0.55f + wind) * 0.7f;
        });
    }

    private AudioClip SynthesizeMuffledDrone(float duration)
    {
        float lp = 0f;
        return CreateClip("F4_MuffledDrone", duration, (i, t) =>
        {
            float n = HashNoise(i);
            lp = lp * 0.97f + n * 0.03f;
            float sub = Mathf.Sin(t * 2f * Mathf.PI * 46f) * 0.45f;
            float pulse = 0.65f + 0.35f * Mathf.Sin(t * 2f * Mathf.PI * 1.1f);
            return (sub + lp * 0.4f) * pulse;
        });
    }

    private AudioClip SynthesizeMelancholicPianoLoop()
    {
        // Slow minor arpeggio: A3 -> C4 -> E4 -> B3 -> G3 -> B3 -> D4 -> A3
        float[] notes = { 220.0f, 261.63f, 329.63f, 246.94f, 196.0f, 246.94f, 293.66f, 220.0f };
        float step = 0.95f;
        float total = notes.Length * step;
        return CreateClip("F4_PianoLoop", total, (i, t) =>
        {
            float sum = 0f;
            for (int k = 0; k < notes.Length; k++)
            {
                float dt = t - k * step;
                if (dt < 0f || dt > 1.8f) continue;
                float env = Mathf.Exp(-dt * 2.4f) * Mathf.Min(1f, dt * 60f);
                float f = notes[k];
                sum += (Mathf.Sin(2f * Mathf.PI * f * dt) + 0.35f * Mathf.Sin(4f * Mathf.PI * f * dt)) * env * 0.32f;
            }
            return sum;
        });
    }

    private AudioClip SynthesizePianoThreeNotes()
    {
        float[] notes = { 261.63f, 311.13f, 220.0f };
        return CreateClip("F4_PianoThree", 2.4f, (i, t) =>
        {
            float sum = 0f;
            for (int k = 0; k < notes.Length; k++)
            {
                float dt = t - k * 0.55f;
                if (dt < 0f) continue;
                float env = Mathf.Exp(-dt * 2.1f) * Mathf.Min(1f, dt * 80f);
                sum += Mathf.Sin(2f * Mathf.PI * notes[k] * dt) * env * 0.45f;
            }
            return sum;
        });
    }

    private AudioClip SynthesizeMirrorKnock()
    {
        return CreateClip("F4_MirrorKnock", 0.55f, (i, t) =>
        {
            float hit1 = Mathf.Exp(-t * 28f) * Mathf.Sin(2f * Mathf.PI * 1120f * t);
            float dt2 = t - 0.16f;
            float hit2 = dt2 > 0f ? Mathf.Exp(-dt2 * 24f) * Mathf.Sin(2f * Mathf.PI * 980f * dt2) : 0f;
            float glass = (Mathf.Exp(-t * 16f) * HashNoise(i)) * 0.4f;
            return (hit1 + hit2 * 0.85f + glass) * 0.85f;
        });
    }

    private AudioClip SynthesizeDoorCreak()
    {
        return CreateClip("F4_DoorCreak", 0.65f, (i, t) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.65f) * Mathf.PI);
            float freq = 180f + 95f * Mathf.Sin(t * 11f) - t * 65f;
            return Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t)) * env * 0.28f;
        });
    }

    private AudioClip SynthesizeBossFootstep()
    {
        return CreateClip("F4_BossStep", 0.36f, (i, t) =>
        {
            float env = Mathf.Exp(-t * 10.5f);
            float freq = Mathf.Lerp(92f, 34f, t / 0.36f);
            float thud = Mathf.Sin(2f * Mathf.PI * freq * t);
            float grit = HashNoise(i) * 0.25f * Mathf.Exp(-t * 22f);
            return (thud * 0.85f + grit) * env;
        });
    }

    private AudioClip SynthesizeBossRoar()
    {
        return CreateClip("F4_BossRoar", 1.15f, (i, t) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 1.15f) * Mathf.PI);
            float f1 = Mathf.Lerp(78f, 128f, t / 1.15f) + Mathf.Sin(t * 24f) * 14f;
            float growl = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f1 * 1.49f * t) * 0.3f;
            float rasp = HashNoise(i) * 0.32f;
            return SoftClip((growl + rasp) * 1.6f) * env * 0.72f;
        });
    }

    private AudioClip SynthesizeFurnitureSmash()
    {
        return CreateClip("F4_Smash", 0.72f, (i, t) =>
        {
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 32f, t / 0.72f) * t) * Mathf.Exp(-t * 6.5f);
            float crack = HashNoise(i) * Mathf.Exp(-t * 9.5f);
            float woodSnap = Mathf.Sin(2f * Mathf.PI * 540f * t) * Mathf.Exp(-t * 32f) * 0.5f;
            return SoftClip((sub * 0.85f + crack * 0.9f + woodSnap) * 1.4f);
        });
    }

    private AudioClip SynthesizeBackstepScuffle()
    {
        return CreateClip("F4_Backstep", 0.22f, (i, t) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.22f) * Mathf.PI);
            float swoosh = HashNoise(i) * 0.45f;
            float step = Mathf.Sin(2f * Mathf.PI * 190f * t) * Mathf.Exp(-t * 18f) * 0.4f;
            return (swoosh + step) * env;
        });
    }

    private AudioClip SynthesizeDomainShatter()
    {
        return CreateClip("F4_Shatter", 1.25f, (i, t) =>
        {
            float shimmer = (Mathf.Sin(2f * Mathf.PI * 523.25f * t) + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.6f) * Mathf.Exp(-t * 2.2f);
            float burst = HashNoise(i) * Mathf.Exp(-t * 8f) * 0.6f;
            return (shimmer * 0.55f + burst) * 0.85f;
        });
    }

    private AudioClip SynthesizeHeavyBonk()
    {
        return CreateClip("F4_HeavyBonk", 0.52f, (i, t) =>
        {
            // Sharp wooden/blunt skull thump + sub drop + brief ringing ear tone
            float thudFreq = Mathf.Lerp(210f, 44f, Mathf.Min(1f, t * 6.5f));
            float thud = Mathf.Sin(2f * Mathf.PI * thudFreq * t) * Mathf.Exp(-t * 9.5f);
            float crack = HashNoise(i) * Mathf.Exp(-t * 24f) * 0.65f;
            float earRing = Mathf.Sin(2f * Mathf.PI * 2650f * t) * Mathf.Clamp01((t - 0.05f) * 4f) * Mathf.Exp(-t * 3.5f) * 0.14f;
            return SoftClip((thud * 1.2f + crack) * 1.5f) + earRing;
        });
    }

    private AudioClip SynthesizeBlackoutCrunch()
    {
        return CreateClip("F4_BlackoutCrunch", 0.95f, (i, t) =>
        {
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(85f, 24f, t / 0.95f) * t) * Mathf.Exp(-t * 3.8f);
            float staticBurst = HashNoise(i) * Mathf.Exp(-t * 5.2f) * 0.95f;
            return SoftClip((sub + staticBurst) * 1.8f);
        });
    }

    private AudioClip SynthesizePoliceSiren(float duration)
    {
        return CreateClip("F4_PoliceSiren", duration, (i, t) =>
        {
            float sweep = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (t / duration));
            float freq = Mathf.Lerp(540f, 890f, sweep);
            // Soft distant siren
            return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.28f;
        });
    }

    private AudioClip SynthesizeDawnChord()
    {
        float[] freqs = { 261.63f, 329.63f, 392.0f, 493.88f }; // Cmaj7
        return CreateClip("F4_DawnChord", 2.8f, (i, t) =>
        {
            float env = Mathf.Min(1f, t * 1.8f) * Mathf.Exp(-Mathf.Max(0f, t - 0.6f) * 0.95f);
            float sum = 0f;
            foreach (float f in freqs) sum += Mathf.Sin(2f * Mathf.PI * f * t);
            return (sum / freqs.Length) * env * 0.55f;
        });
    }

    private AudioClip SynthesizeHeartbeat()
    {
        return CreateClip("F4_Heartbeat", 0.42f, (i, t) =>
        {
            float lub = Mathf.Sin(2f * Mathf.PI * 58f * t) * Mathf.Exp(-t * 16f);
            float dt2 = t - 0.17f;
            float dub = dt2 > 0f ? Mathf.Sin(2f * Mathf.PI * 48f * dt2) * Mathf.Exp(-dt2 * 18f) * 0.75f : 0f;
            return SoftClip((lub + dub) * 1.5f);
        });
    }
}
