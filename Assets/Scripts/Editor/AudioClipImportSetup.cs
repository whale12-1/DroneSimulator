using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Подготовка скачанных сэмплов к использованию в игре. Три шага, каждый идемпотентен:
///
/// 1. Prepare Loop Clips — лупы из .mp3 перекодируются в .wav с обрезкой тишины
///    по краям и равномощным кроссфейдом хвоста в начало, чтобы на стыке петли
///    не было щелчка (Unity сам loop-точки не сшивает).
/// 2. Apply Clip Import Settings — раскладка AudioImporter по правилам шин:
///    3D-звуки в моно, короткие one-shot распаковываются в память, длинный
///    эмбиент/лупы — CompressedInMemory (стрим на петле даёт дырку).
/// 3. Bind Clips To Cues — клипы раскладываются по массивам clips в AudioCue
///    (несколько файлов на слот — для рандомизации) плюс создаётся и привязывается
///    BunkerDistantExplosion.
///
/// Таблица Plans — единственное место, где меняется соответствие
/// «скачанный файл → папка → AudioCue».
/// </summary>
public static class AudioClipImportSetup
{
    private const string ClipsRoot = "Assets/Audio/Clips";
    private const string CueRoot = "Assets/Audio/Cues";
    private const string BunkerCuePath = CueRoot + "/Ambience/BunkerDistantExplosion.asset";
    private const string LibraryPath = "Assets/Resources/Audio/SoundLibrary.asset";

    // Короче 2.5 с — «пистолетный» one-shot, держим в памяти распакованным.
    private const float ShortClipSeconds = 2.5f;
    // Дольше двух минут — стрим. Лупы так не делаем: на стыке слышна дырка.
    private const float StreamingSeconds = 120f;

    // Порог тишины при обрезке краёв (примерно -48 dBFS).
    private const float SilenceThreshold = 0.004f;

    private sealed class ClipPlan
    {
        /// <summary>Уникальный фрагмент имени файла из Downloads.</summary>
        public string Fragment;

        /// <summary>Подпапка внутри Assets/Audio/Clips.</summary>
        public string Folder;

        /// <summary>Ассет AudioCue, в массив clips которого попадёт файл.</summary>
        public string Cue;

        /// <summary>true — файл зацикливается, нужен бесшовный wav вместо mp3.</summary>
        public bool Loop;

        /// <summary>true — 3D-звук, импортируется в моно.</summary>
        public bool Spatial;
    }

    private static readonly ClipPlan[] Plans =
    {
        new ClipPlan { Fragment = "dji-fpv", Folder = "Drones", Cue = CueRoot + "/Drones/DroneMotorLoop.asset", Loop = true, Spatial = true },
        new ClipPlan { Fragment = "diesel-engine-idle", Folder = "Vehicles", Cue = CueRoot + "/Vehicles/EngineIdle.asset", Loop = true, Spatial = true },
        new ClipPlan { Fragment = "grenade-explosion", Folder = "Vehicles", Cue = CueRoot + "/Vehicles/AmmoDetonation.asset", Spatial = true },
        new ClipPlan { Fragment = "missile-firing", Folder = "Vehicles", Cue = CueRoot + "/Vehicles/HimarsRocketLaunch.asset", Spatial = true },
        new ClipPlan { Fragment = "soft-wind", Folder = "Ambience", Cue = CueRoot + "/Ambience/ForestWind.asset", Loop = true },
        new ClipPlan { Fragment = "bathroom-tone-drone", Folder = "Ambience", Cue = CueRoot + "/Ambience/BunkerHum.asset", Loop = true },
        new ClipPlan { Fragment = "muffled-distant-explosion", Folder = "Ambience", Cue = BunkerCuePath },
        new ClipPlan { Fragment = "distant-explosion-90743", Folder = "Ambience", Cue = BunkerCuePath },
        new ClipPlan { Fragment = "explosion-with-debris", Folder = "Explosions", Cue = CueRoot + "/Explosion_FPV.asset", Spatial = true },
        new ClipPlan { Fragment = "explosion-fx", Folder = "Explosions", Cue = CueRoot + "/Explosion_FPV.asset", Spatial = true },
    };

    // ------------------------------------------------------------ Шаг 1: лупы

    [MenuItem("Tools/DroneSimulator/Audio/1. Prepare Loop Clips (trim + crossfade)", false, 110)]
    public static void PrepareLoopClips()
    {
        StringBuilder report = new StringBuilder("<b>[AudioClips] Подготовка лупов (обрезка тишины + кроссфейд)</b>\n");
        int converted = 0;
        int skipped = 0;

        foreach (ClipPlan plan in Plans)
        {
            if (!plan.Loop) continue;

            string source = FindClipPath(plan, ".mp3");
            if (string.IsNullOrEmpty(source))
            {
                skipped++;
                report.AppendLine("  · " + plan.Fragment + ": mp3 не найден (уже сконвертирован или не скачан)");
                continue;
            }

            string target = Path.ChangeExtension(source, ".wav");
            if (AssetDatabase.LoadAssetAtPath<AudioClip>(target) != null)
            {
                skipped++;
                report.AppendLine("  · " + Path.GetFileName(target) + ": wav уже есть — пропуск");
                continue;
            }

            // Декодируем в PCM без потерь: иначе цепочка «vorbis → pcm → wav»
            // добавит второй слой артефактов поверх и без того сжатого исходника.
            ForcePcm(source);

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(source);
            if (clip == null)
            {
                Debug.LogWarning("[AudioClips] Не удалось прочитать " + source);
                continue;
            }

            if (!WriteSeamlessWav(clip, target))
            {
                Debug.LogWarning("[AudioClips] Не удалось сконвертировать " + source);
                continue;
            }

            // Длину и имя запоминаем до удаления: DeleteAsset уничтожает объект клипа.
            float sourceSeconds = clip.length;
            string sourceName = Path.GetFileName(source);

            AssetDatabase.DeleteAsset(source);
            converted++;

            report.AppendLine("  · " + sourceName + " → " + Path.GetFileName(target) +
                              " (" + sourceSeconds.ToString("0.00") + " с)");
        }

        AssetDatabase.Refresh();

        report.AppendLine("Сконвертировано: " + converted + ", пропущено: " + skipped);
        Debug.Log(report.ToString());
    }

    private static void ForcePcm(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;

        importer.forceToMono = false;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
    }


    /// <summary>
    /// Пишет бесшовный wav: находит границы сигнала, обрезает тишину, затем
    /// складывает хвост с началом по равномощной кривой и укорачивает буфер на
    /// длину кроссфейда. Последний кадр результата в исходнике идёт сразу перед
    /// первым — поэтому переход петли непрерывен.
    /// </summary>
    private static bool WriteSeamlessWav(AudioClip clip, string target)
    {
        int channels = Mathf.Max(1, clip.channels);
        int frequency = Mathf.Max(8000, clip.frequency);
        int frames = clip.samples;

        if (frames <= 0) return false;

        float[] samples = new float[frames * channels];
        if (!clip.GetData(samples, 0)) return false;

        // 1. Границы сигнала: тишина по краям — самый частый источник щелчка.
        int first = 0;
        int last = frames - 1;

        while (first < frames && FramePeak(samples, channels, first) < SilenceThreshold) first++;

        if (first >= frames)
        {
            // Файл целиком в тишине — оставляем как есть, но не роняем импорт.
            first = 0;
            last = frames - 1;
        }
        else
        {
            while (last > first && FramePeak(samples, channels, last) < SilenceThreshold) last--;
        }

        // 15 мс воздуха, чтобы атака не была срезана «в ноль».
        int padding = Mathf.RoundToInt(frequency * 0.015f);
        first = Mathf.Max(0, first - padding);
        last = Mathf.Min(frames - 1, last + padding);

        int length = last - first + 1;

        // 2. Кроссфейд: 5–35% длины, но не больше трети буфера.
        float lengthSeconds = length / (float)frequency;
        int fade = Mathf.RoundToInt(frequency * Mathf.Clamp(lengthSeconds * 0.12f, 0.05f, 0.35f));
        fade = Mathf.Clamp(fade, 0, length / 3);

        int outFrames = length - fade;
        float[] output = new float[outFrames * channels];

        for (int frame = 0; frame < outFrames; frame++)
        {
            for (int channel = 0; channel < channels; channel++)
            {
                float value = samples[(first + frame) * channels + channel];

                if (frame < fade)
                {
                    float t = (frame + 0.5f) / fade;
                    float tail = samples[(first + outFrames + frame) * channels + channel];
                    value = value * Mathf.Sin(t * Mathf.PI * 0.5f) + tail * Mathf.Cos(t * Mathf.PI * 0.5f);
                }

                output[frame * channels + channel] = value;
            }
        }

        // 3. Лёгкая нормализация: не даём появиться клиппингу, но и не «вытягиваем»
        //    изначально тихие записи больше, чем вчетверо (иначе лезет шум).
        float peak = 0f;
        for (int i = 0; i < output.Length; i++)
        {
            float abs = output[i] < 0f ? -output[i] : output[i];
            if (abs > peak) peak = abs;
        }

        float gain = 1f;
        if (peak > 0.98f) gain = 0.98f / peak;
        else if (peak > 0.001f && peak < 0.15f) gain = Mathf.Min(4f, 0.5f / peak);

        if (!Mathf.Approximately(gain, 1f))
        {
            for (int i = 0; i < output.Length; i++) output[i] *= gain;
        }

        WriteWav(target, output, channels, frequency);
        AssetDatabase.ImportAsset(target);
        return true;
    }

    private static float FramePeak(float[] samples, int channels, int frame)
    {
        float peak = 0f;
        int offset = frame * channels;

        for (int channel = 0; channel < channels; channel++)
        {
            float value = samples[offset + channel];
            float abs = value < 0f ? -value : value;
            if (abs > peak) peak = abs;
        }

        return peak;
    }

    private static void WriteWav(string path, float[] samples, int channels, int frequency)
    {
        int dataBytes = samples.Length * 2;

        using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + dataBytes);
            writer.Write(new[] { 'W', 'A', 'V', 'E' });

            writer.Write(new[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);                                // PCM
            writer.Write((short)channels);
            writer.Write(frequency);
            writer.Write(frequency * channels * 2);                // byte rate
            writer.Write((short)(channels * 2));                   // block align
            writer.Write((short)16);                               // bits per sample

            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(dataBytes);

            for (int i = 0; i < samples.Length; i++)
            {
                int value = Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f);
                writer.Write((short)value);
            }
        }
    }

    // ------------------------------------------------------------ Поиск файлов

    private static string FindClipPath(ClipPlan plan, string extension)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { FolderPath(plan) }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (!path.EndsWith(extension, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (path.IndexOf(plan.Fragment, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

            return path;
        }

        return null;
    }

    private static string FolderPath(ClipPlan plan)
    {
        string folder = ClipsRoot + "/" + plan.Folder;
        return AssetDatabase.IsValidFolder(folder) ? folder : ClipsRoot;
    }

    // ------------------------------------------------------------ Шаг 2: импорт

    [MenuItem("Tools/DroneSimulator/Audio/2. Apply Clip Import Settings", false, 111)]
    public static void ApplyImportSettings()
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { ClipsRoot });
        if (guids.Length == 0)
        {
            Debug.LogWarning("[AudioClips] В " + ClipsRoot + " нет клипов — сначала разложите файлы.");
            return;
        }

        StringBuilder report = new StringBuilder("<b>[AudioClips] Настройки AudioImporter</b>\n");
        int changed = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;

            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) continue;

            bool spatial = IsSpatial(path);
            AudioClipLoadType loadType = ResolveLoadType(clip.length);

            AudioImporterSampleSettings current = importer.defaultSampleSettings;
            bool compressed = loadType != AudioClipLoadType.DecompressOnLoad;
            bool preload = loadType != AudioClipLoadType.Streaming;

            AudioImporterSampleSettings settings = current;
            settings.loadType = loadType;
            settings.compressionFormat = compressed ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            // В Unity 6 preload переехал в SampleSettings (per-platform).
            settings.preloadAudioData = preload;

            bool dirty = importer.forceToMono != spatial
                         || importer.loadInBackground != compressed
                         || current.loadType != loadType
                         || current.preloadAudioData != preload
                         || current.compressionFormat != settings.compressionFormat;

            importer.forceToMono = spatial;
            importer.loadInBackground = compressed;
            importer.ambisonic = false;
            importer.defaultSampleSettings = settings;

            if (dirty)
            {
                importer.SaveAndReimport();
                changed++;
            }

            report.AppendLine("  · " + Path.GetFileName(path) +
                              " — " + (spatial ? "3D/моно" : "2D/стерео") +
                              ", " + loadType +
                              ", " + clip.length.ToString("0.00") + " с");
        }

        report.AppendLine("Изменено: " + changed + " из " + guids.Length);
        Debug.Log(report.ToString());
    }

    /// <summary>
    /// 3D-звук = моно (иначе панорама «плывёт» и тратится канал памяти).
    /// Исключения важнее папки: шум РЭБ и дальние взрывы — 2D, RingPass — 3D.
    /// </summary>
    private static bool IsSpatial(string path)
    {
        string file = Path.GetFileNameWithoutExtension(path);

        if (file.StartsWith("DroneEWNoise")) return false;
        if (file.StartsWith("RingPass")) return true;
        if (file.StartsWith("BunkerDistantExplosion")) return false;

        if (HasFolder(path, "Drones")) return true;
        if (HasFolder(path, "Vehicles")) return true;
        if (HasFolder(path, "Explosions")) return true;

        return false;   // Ambience, Radio, Mission, UI — 2D
    }

    private static bool HasFolder(string path, string folder)
    {
        string needle = ClipsRoot + "/" + folder + "/";
        return path.Replace('\\', '/').IndexOf(needle, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static AudioClipLoadType ResolveLoadType(float length)
    {
        if (length <= ShortClipSeconds) return AudioClipLoadType.DecompressOnLoad;
        if (length >= StreamingSeconds) return AudioClipLoadType.Streaming;
        return AudioClipLoadType.CompressedInMemory;
    }



    // ------------------------------------------------------------ Шаг 3: привязка

    [MenuItem("Tools/DroneSimulator/Audio/3. Bind Clips To Cues", false, 112)]
    public static void BindClipsToCues()
    {
        StringBuilder report = new StringBuilder("<b>[AudioClips] Привязка клипов к AudioCue</b>\n");

        AudioCue bunkerCue = EnsureBunkerCue();
        report.AppendLine("BunkerDistantExplosion: " + (bunkerCue != null ? "готов (настройки обновлены)" : "НЕ СОЗДАН"));

        foreach (ClipPlan plan in Plans)
        {
            AudioCue cue = AssetDatabase.LoadAssetAtPath<AudioCue>(plan.Cue);
            if (cue == null)
            {
                report.AppendLine("  ! " + plan.Cue + " — ассет не найден, пропуск");
                continue;
            }

            List<AudioClip> found = FindClips(plan);
            if (found.Count == 0)
            {
                report.AppendLine("  · " + Path.GetFileNameWithoutExtension(plan.Cue) + ": клипов под '" +
                                  plan.Fragment + "' нет");
                continue;
            }

            int added = AddClips(cue, found);

            StringBuilder names = new StringBuilder();
            foreach (AudioClip clip in found)
            {
                if (names.Length > 0) names.Append(", ");
                names.Append(clip.name);
            }

            report.AppendLine("  · " + names + " → " + Path.GetFileNameWithoutExtension(plan.Cue) +
                              " (+" + added + ")");
        }

        BindLibrary();

        AssetDatabase.SaveAssets();
        Debug.Log(report.ToString());
    }

    private static List<AudioClip> FindClips(ClipPlan plan)
    {
        List<AudioClip> found = new List<AudioClip>();

        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { FolderPath(plan) }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.IndexOf(plan.Fragment, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) found.Add(clip);
        }

        return found;
    }

    private static int AddClips(AudioCue cue, List<AudioClip> clips)
    {
        SerializedObject serialized = new SerializedObject(cue);
        SerializedProperty array = serialized.FindProperty("clips");
        if (array == null) return 0;

        List<Object> existing = new List<Object>();
        for (int i = 0; i < array.arraySize; i++)
            existing.Add(array.GetArrayElementAtIndex(i).objectReferenceValue);

        int added = 0;

        foreach (AudioClip clip in clips)
        {
            if (clip == null || existing.Contains(clip)) continue;

            int index = array.arraySize;
            array.InsertArrayElementAtIndex(index);
            array.GetArrayElementAtIndex(index).objectReferenceValue = clip;
            existing.Add(clip);
            added++;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        if (added > 0) EditorUtility.SetDirty(cue);

        return added;
    }

    /// <summary>
    /// Cue дальних взрывов: 2D, шина Ambience, без лупа. Громкость умеренная
    /// (0.36–0.50 с учётом разброса), тон «глухой» — 0.88–1.08, чтобы звук
    /// читался как далёкий и не перебивал радио и субтитры.
    /// </summary>
    private static AudioCue EnsureBunkerCue()
    {
        AudioCue cue = AssetDatabase.LoadAssetAtPath<AudioCue>(BunkerCuePath);

        if (cue == null)
        {
            EnsureFolder(Path.GetDirectoryName(BunkerCuePath).Replace('\\', '/'));
            cue = ScriptableObject.CreateInstance<AudioCue>();
            AssetDatabase.CreateAsset(cue, BunkerCuePath);
        }

        SerializedObject serialized = new SerializedObject(cue);
        serialized.FindProperty("avoidImmediateRepeat").boolValue = true;
        serialized.FindProperty("volume").floatValue = 0.45f;
        serialized.FindProperty("volumeRange").vector2Value = new Vector2(0.8f, 1.1f);
        serialized.FindProperty("pitchRange").vector2Value = new Vector2(0.88f, 1.08f);
        serialized.FindProperty("spatial").boolValue = false;
        serialized.FindProperty("minDistance").floatValue = 1f;
        serialized.FindProperty("maxDistance").floatValue = 100f;
        serialized.FindProperty("rolloffMode").intValue = (int)AudioRolloffMode.Linear;
        serialized.FindProperty("dopplerLevel").floatValue = 0f;
        serialized.FindProperty("loop").boolValue = false;
        serialized.FindProperty("cooldown").floatValue = 3f;
        serialized.FindProperty("maxInstances").intValue = 1;
        serialized.FindProperty("ignoreListenerPause").boolValue = false;
        serialized.FindProperty("fadeIn").floatValue = 0f;
        serialized.FindProperty("fadeOut").floatValue = 1.2f;
        serialized.FindProperty("channel").intValue = (int)AudioChannel.Ambience;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(cue);
        return cue;
    }

    private static void BindLibrary()
    {
        SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (library == null)
        {
            Debug.LogWarning("[AudioClips] Не найден " + LibraryPath);
            return;
        }

        SerializedObject serialized = new SerializedObject(library);
        SerializedProperty property = serialized.FindProperty("bunkerDistantExplosion");
        if (property == null)
        {
            Debug.LogWarning("[AudioClips] В SoundLibrary нет поля bunkerDistantExplosion — перекомпилируйте проект.");
            return;
        }

        property.objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioCue>(BunkerCuePath);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(library);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}

