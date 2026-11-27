using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Хранение и загрузка настроек звука, экрана, камеры и прогресса прохождения дел в PlayerPrefs.
/// </summary>
public static class GameSettings
{
    public struct DisplayPreset
    {
        public int width;
        public int height;
        public string Label { get { return width + " x " + height; } }
    }

    const string MasterVolKey = "DN_MasterVolume";
    const string EffectsVolKey = "DN_EffectsVolume";
    const string UiVolKey = "DN_UiVolume";
    const string ResWidthKey = "DN_ResWidth";
    const string ResHeightKey = "DN_ResHeight";
    const string FullscreenKey = "DN_Fullscreen";
    const string CameraSmoothKey = "DN_CameraSmoothness";
    const string LegacyVolumeKey = "detective.volume";
    const string CaseDonePrefix = "DN_CaseDone_";
    const string EndingPrefix = "DN_Ending_";

    static readonly string[] EndingKeys = { "Secret", "Best", "Neutral", "Bad" };

    static bool loaded;
    static float masterVolume = 1f;
    static float effectsVolume = 1f;
    static float uiVolume = 1f;
    static int resWidth;
    static int resHeight;
    static bool fullscreen = true;
    static float cameraSmoothness = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        loaded = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void OnBeforeSceneLoad()
    {
        EnsureLoaded();
        AudioListener.volume = masterVolume;
#if !UNITY_EDITOR
        if (resWidth >= 800 && resHeight >= 600)
        {
            var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.SetResolution(resWidth, resHeight, mode);
        }
        else if (PlayerPrefs.HasKey(FullscreenKey))
        {
            Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.fullScreen = fullscreen;
        }
#endif
    }

    public static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;

        if (PlayerPrefs.HasKey(MasterVolKey))
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolKey, 1f));
        else if (PlayerPrefs.HasKey(LegacyVolumeKey))
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(LegacyVolumeKey, 1f));
        else
            masterVolume = 1f;

        effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsVolKey, 1f));
        uiVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(UiVolKey, 1f));
        resWidth = PlayerPrefs.GetInt(ResWidthKey, 0);
        resHeight = PlayerPrefs.GetInt(ResHeightKey, 0);
        fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;
        cameraSmoothness = Mathf.Clamp(PlayerPrefs.GetFloat(CameraSmoothKey, 1f), 0.5f, 1.5f);
    }

    public static float MasterVolume
    {
        get { EnsureLoaded(); return masterVolume; }
        set
        {
            EnsureLoaded();
            masterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterVolKey, masterVolume);
            PlayerPrefs.SetFloat(LegacyVolumeKey, masterVolume);
            AudioListener.volume = masterVolume;
        }
    }

    public static float EffectsVolume
    {
        get { EnsureLoaded(); return effectsVolume; }
        set
        {
            EnsureLoaded();
            effectsVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(EffectsVolKey, effectsVolume);
        }
    }

    public static float UiVolume
    {
        get { EnsureLoaded(); return uiVolume; }
        set
        {
            EnsureLoaded();
            uiVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(UiVolKey, uiVolume);
        }
    }

    public static float CameraSmoothness
    {
        get { EnsureLoaded(); return cameraSmoothness; }
        set
        {
            EnsureLoaded();
            cameraSmoothness = Mathf.Clamp(value, 0.5f, 1.5f);
            PlayerPrefs.SetFloat(CameraSmoothKey, cameraSmoothness);
        }
    }

    public static bool IsFullscreen
    {
        get { EnsureLoaded(); return fullscreen; }
    }

    public static int ResolutionWidth
    {
        get
        {
            EnsureLoaded();
            if (resWidth >= 800) return resWidth;
            return Screen.width >= 800 ? Screen.width : 1920;
        }
    }

    public static int ResolutionHeight
    {
        get
        {
            EnsureLoaded();
            if (resHeight >= 600) return resHeight;
            return Screen.height >= 600 ? Screen.height : 1080;
        }
    }

    public static void ApplyDisplay(int width, int height, bool full)
    {
        EnsureLoaded();
        resWidth = width >= 800 ? width : ResolutionWidth;
        resHeight = height >= 600 ? height : ResolutionHeight;
        fullscreen = full;
        PlayerPrefs.SetInt(ResWidthKey, resWidth);
        PlayerPrefs.SetInt(ResHeightKey, resHeight);
        PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);

        if (resWidth >= 800 && resHeight >= 600)
        {
            var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.SetResolution(resWidth, resHeight, mode);
        }
    }

    public static void Save()
    {
        EnsureLoaded();
        PlayerPrefs.SetFloat(MasterVolKey, masterVolume);
        PlayerPrefs.SetFloat(EffectsVolKey, effectsVolume);
        PlayerPrefs.SetFloat(UiVolKey, uiVolume);
        PlayerPrefs.SetInt(ResWidthKey, resWidth);
        PlayerPrefs.SetInt(ResHeightKey, resHeight);
        PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
        PlayerPrefs.SetFloat(CameraSmoothKey, cameraSmoothness);
        PlayerPrefs.Save();
    }

    public static List<DisplayPreset> GetAvailableResolutions()
    {
        var list = new List<DisplayPreset>();
        var seen = new HashSet<long>();
        var native = Screen.resolutions;
        if (native != null)
        {
            for (int i = native.Length - 1; i >= 0; i--)
            {
                int w = native[i].width;
                int h = native[i].height;
                if (w < 1024 || h < 640) continue;
                long key = ((long)w << 20) | (uint)h;
                if (seen.Add(key)) list.Add(new DisplayPreset { width = w, height = h });
            }
        }

        int[,] defaults =
        {
            { 2560, 1440 },
            { 1920, 1200 },
            { 1920, 1080 },
            { 1600, 1000 },
            { 1600, 900 },
            { 1440, 900 },
            { 1366, 768 },
            { 1280, 720 }
        };
        if (list.Count == 0)
        {
            for (int i = 0; i < defaults.GetLength(0); i++)
            {
                int w = defaults[i, 0];
                int h = defaults[i, 1];
                long key = ((long)w << 20) | (uint)h;
                if (seen.Add(key)) list.Add(new DisplayPreset { width = w, height = h });
            }
        }

        int curW = ResolutionWidth;
        int curH = ResolutionHeight;
        long curKey = ((long)curW << 20) | (uint)curH;
        if (curW >= 800 && curH >= 600 && seen.Add(curKey))
            list.Add(new DisplayPreset { width = curW, height = curH });

        list.Sort((a, b) =>
        {
            int cmp = b.width.CompareTo(a.width);
            return cmp != 0 ? cmp : b.height.CompareTo(a.height);
        });
        return list;
    }

    public static void MarkCaseCompleted(int caseIndex, VerdictOutcome outcome)
    {
        if (caseIndex < 0) return;
        int val = (outcome == VerdictOutcome.Win || outcome == VerdictOutcome.AcquittedInnocent) ? 2 : 1;
        string key = CaseDonePrefix + caseIndex;
        int prev = PlayerPrefs.GetInt(key, 0);
        if (val > prev)
        {
            PlayerPrefs.SetInt(key, val);
            PlayerPrefs.Save();
        }
    }

    public static int GetCaseCompletion(int caseIndex)
    {
        return PlayerPrefs.GetInt(CaseDonePrefix + caseIndex, 0);
    }

    public static void MarkEndingUnlocked(string endingKey)
    {
        if (string.IsNullOrEmpty(endingKey)) return;
        PlayerPrefs.SetInt(EndingPrefix + endingKey, 1);
        PlayerPrefs.Save();
    }

    public static bool IsEndingUnlocked(string endingKey)
    {
        return !string.IsNullOrEmpty(endingKey) && PlayerPrefs.GetInt(EndingPrefix + endingKey, 0) != 0;
    }

    public static int GetUnlockedEndingsCount()
    {
        int count = 0;
        for (int i = 0; i < EndingKeys.Length; i++)
            if (IsEndingUnlocked(EndingKeys[i])) count++;
        return count;
    }
}
