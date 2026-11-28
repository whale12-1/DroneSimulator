using UnityEngine;

// Процедурные короткие звуки без внешних ассетов. Используются для UI
// (клик по кнопкам) и для взаимодействий в бункере (сесть/встать).
public static class ProceduralClips
{
    private const int SampleRate = 44100;

    private static AudioClip click;
    private static AudioClip thud;
    private static AudioClip droneMotorLoop;
    private static AudioClip ewNoiseLoop;

    public static AudioClip Click()
    {
        if (click != null) return click;

        int count = Mathf.RoundToInt(SampleRate * 0.05f);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float envelope = Mathf.Exp(-t * 90f);
            float value = Mathf.Sin(2f * Mathf.PI * 1450f * t) * 0.6f
                        + Mathf.Sin(2f * Mathf.PI * 2100f * t) * 0.3f;

            data[i] = value * envelope * 0.5f;
        }

        click = AudioClip.Create("UI_Click", count, 1, SampleRate, false);
        click.SetData(data, 0);
        return click;
    }

    public static AudioClip Thud()
    {
        if (thud != null) return thud;

        int count = Mathf.RoundToInt(SampleRate * 0.18f);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float envelope = Mathf.Exp(-t * 26f);
            float value = Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.7f
                        + Mathf.Sin(2f * Mathf.PI * 160f * t) * 0.25f;

            data[i] = value * envelope * 0.6f;
        }

        thud = AudioClip.Create("Interaction_Thud", count, 1, SampleRate, false);
        thud.SetData(data, 0);
        return thud;
    }

    /// <summary>
    /// Процедурный луп моторов (заглушка до появления сэмплов). Все частоты кратны
    /// длительности клипа, поэтому период укладывается в луп, а стык дополнительно
    /// сглажен кроссфейдом — без щелчка на границе.
    /// </summary>
    public static AudioClip DroneMotorLoop()
    {
        if (droneMotorLoop != null) return droneMotorLoop;

        const float fundamental = 96f;
        int count = SampleRate; // ровно 1 секунда

        float[] harmonics = { 1f, 2f, 3f, 5f };
        float[] amplitudes = { 0.5f, 0.3f, 0.15f, 0.07f };
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float value = 0f;

            for (int h = 0; h < harmonics.Length; h++)
                value += Mathf.Sin(2f * Mathf.PI * fundamental * harmonics[h] * t) * amplitudes[h];

            float wobble = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 3f * t);
            data[i] = value * wobble * 0.5f;
        }

        droneMotorLoop = CreateSeamlessLoop("DroneMotorLoop", data, Mathf.RoundToInt(SampleRate * 0.01f));
        return droneMotorLoop;
    }

    /// <summary>Процедурный луп помех РЭБ (заглушка): отфильтрованный белый шум с кроссфейдом.</summary>
    public static AudioClip EWNoiseLoop()
    {
        if (ewNoiseLoop != null) return ewNoiseLoop;

        int count = SampleRate; // 1 секунда
        float[] data = new float[count];

        System.Random random = new System.Random(12345);
        float filtered = 0f;

        for (int i = 0; i < count; i++)
        {
            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            filtered = Mathf.Lerp(filtered, white, 0.35f);
            data[i] = filtered * 0.6f;
        }

        ewNoiseLoop = CreateSeamlessLoop("EWNoiseLoop", data, Mathf.RoundToInt(SampleRate * 0.05f));
        return ewNoiseLoop;
    }

    // Кроссфейд начала с хвостом: сглаживает стык лупа (для шума критично).
    private static AudioClip CreateSeamlessLoop(string name, float[] samples, int fadeSamples)
    {
        int count = samples.Length;
        int fade = Mathf.Clamp(fadeSamples, 1, Mathf.Max(1, count / 4));
        float[] data = (float[])samples.Clone();

        for (int i = 0; i < fade; i++)
        {
            float t = (i + 1f) / (fade + 1f);
            float weight = Mathf.Sin(t * Mathf.PI * 0.5f);
            data[i] = samples[i] * weight + samples[count - fade + i] * (1f - weight);
        }

        AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

