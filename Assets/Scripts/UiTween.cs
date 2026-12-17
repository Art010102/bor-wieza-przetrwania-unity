using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Tiny studio-style UI animation system, no external packages.
/// All tweens run on unscaled time so menus animate while gameplay
/// time is frozen. Ease curves: cubic out for entrances, back out
/// for pop, smooth in-out for sheets.
/// </summary>
public class UiTween : MonoBehaviour
{
    private static UiTween _instance;

    public static UiTween Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("UiTween");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<UiTween>();
            }
            return _instance;
        }
    }

    public static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
    public static float EaseInOut(float t) => t * t * (3f - 2f * t);
    public static float EaseOutBack(float t)
    {
        const float c = 1.70158f;
        float u = t - 1f;
        return 1f + (c + 1f) * u * u * u + c * u * u;
    }

    public static Coroutine Run(IEnumerator routine) => Instance.StartCoroutine(routine);

    /// <summary>Fade a CanvasGroup, optionally toggling active at ends.</summary>
    public static Coroutine Fade(CanvasGroup group, float from, float to,
        float duration, float delay = 0f, Action onDone = null)
    {
        return Run(FadeRoutine(group, from, to, duration, delay, onDone));
    }

    public static IEnumerator FadeRoutinePublic(CanvasGroup group, float from, float to, float duration)
    {
        yield return FadeRoutine(group, from, to, duration, 0f, null);
    }

    private static IEnumerator FadeRoutine(CanvasGroup group, float from, float to,
        float duration, float delay, Action onDone)
    {
        if (group == null) { onDone?.Invoke(); yield break; }
        if (delay > 0f) yield return WaitUnscaled(delay);
        float t = 0f;
        group.alpha = from;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, EaseOutCubic(Mathf.Clamp01(t / duration)));
            yield return null;
        }
        group.alpha = to;
        onDone?.Invoke();
    }

    /// <summary>Entrance: fade in while rising from an offset, Genshin menu style.</summary>
    public static Coroutine RiseIn(RectTransform rt, float delay = 0f,
        float duration = 0.55f, float rise = 46f)
    {
        return Run(RiseRoutine(rt, delay, duration, rise));
    }

    private static IEnumerator RiseRoutine(RectTransform rt, float delay,
        float duration, float rise)
    {
        if (rt == null) yield break;
        CanvasGroup group = EnsureGroup(rt.gameObject);
        Vector2 home = rt.anchoredPosition;
        group.alpha = 0f;
        rt.anchoredPosition = home + new Vector2(0f, -rise);
        if (delay > 0f) yield return WaitUnscaled(delay);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float e = EaseOutCubic(Mathf.Clamp01(t / duration));
            group.alpha = e;
            rt.anchoredPosition = Vector2.Lerp(home + new Vector2(0f, -rise), home, e);
            yield return null;
        }
        group.alpha = 1f;
        rt.anchoredPosition = home;
    }

    /// <summary>Sheet open/close: slide from an edge offset with fade.</summary>
    public static Coroutine Sheet(GameObject panel, bool show, Vector2 fromOffset,
        float duration = 0.38f)
    {
        return Run(SheetRoutine(panel, show, fromOffset, duration));
    }

    private static IEnumerator SheetRoutine(GameObject panel, bool show,
        Vector2 fromOffset, float duration)
    {
        if (panel == null) yield break;
        RectTransform rt = panel.GetComponent<RectTransform>();
        CanvasGroup group = EnsureGroup(panel);
        if (rt == null) { panel.SetActive(show); yield break; }
        Vector2 home = rt.anchoredPosition;
        if (show)
        {
            panel.SetActive(true);
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float e = EaseOutCubic(Mathf.Clamp01(t / duration));
                group.alpha = e;
                rt.anchoredPosition = Vector2.Lerp(home + fromOffset, home, e);
                yield return null;
            }
            group.alpha = 1f;
            rt.anchoredPosition = home;
        }
        else
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float e = EaseInOut(Mathf.Clamp01(t / duration));
                group.alpha = 1f - e;
                rt.anchoredPosition = Vector2.Lerp(home, home + fromOffset, e);
                yield return null;
            }
            panel.SetActive(false);
            group.alpha = 1f;
            rt.anchoredPosition = home;
        }
    }

    /// <summary>Pop scale with back ease, for badges and prompts.</summary>
    public static Coroutine Pop(Transform target, float delay = 0f, float duration = 0.45f)
    {
        return Run(PopRoutine(target, delay, duration));
    }

    private static IEnumerator PopRoutine(Transform target, float delay, float duration)
    {
        if (target == null) yield break;
        target.localScale = Vector3.one * 0.6f;
        if (delay > 0f) yield return WaitUnscaled(delay);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float e = EaseOutBack(Mathf.Clamp01(t / duration));
            target.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, e);
            yield return null;
        }
        target.localScale = Vector3.one;
    }

    public static CanvasGroup EnsureGroup(GameObject go)
    {
        CanvasGroup group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();
        return group;
    }

    public static IEnumerator WaitUnscaled(float seconds)
    {
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end) yield return null;
    }
}
