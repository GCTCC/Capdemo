using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 일정한 박자 소리 + 실제 노트 이동 공식을 사용하는 독립 프리뷰.
// 임시 배속/싱크는 확인 전까지 PlayerPrefs나 본 게임에 쓰지 않는다.
public class RhythmSyncPreview : HoloPopup
{
    public event Action Closed;
    private TMP_FontAsset font;
    private TMP_FontAsset monoFont;
    private HoloUIStyle sharedStyle;
    private TMP_Text speedText, syncText, feedback, statistics, cue;
    private Button suggestButton;
    private RhythmPreviewHighway highway;
    private readonly RhythmCalibrationSession session = new RhythmCalibrationSession();
    private readonly List<AudioSource> pausedLoops = new List<AudioSource>();
    private AudioSource reference;
    private AudioClip referenceClip;
    private float draftSpeed, baseSpeed = 15;
    private int draftSync;
    private double deviceCalibrationMs = 145.83333;
    private double referenceTime;
    private readonly RhythmPreviewSampleClock sampleClock = new RhythmPreviewSampleClock();
    private bool referenceStarted, completed, suspended, finishing;
    private const int LoopBeats = 16;

    public bool IsPreviewOpen { get { return IsOpen; } }

    public static RhythmSyncPreview Create(Transform owner, TMP_FontAsset fallbackFont, HoloUIStyle style = null)
    {
        var root = HoloUI.CreateOverlayCanvas("Rhythm Sync Preview", 1000);
        root.transform.SetParent(owner, false);
        root.SetActive(false);
        var view = root.AddComponent<RhythmSyncPreview>();
        view.group = root.GetComponent<CanvasGroup>();
        view.group.ignoreParentGroups = true; // 부모 설정 창의 입력 잠금과 독립적으로 조작한다.
        // 스타일이 전달되지 않는 기존 설정창에서도 현재 보이는 폰트/재료만 읽는다.
        style = style ?? ReadVisualStyle(owner, fallbackFont);
        view.sharedStyle = style;
        view.font = style != null && style.titleFont != null ? style.titleFont : fallbackFont;
        view.monoFont = style != null && style.monoFont != null ? style.monoFont : view.font;
        var dim = HoloUI.Image("Dim", root.transform, null, new Color(0, 0.02f, 0.02f, 0.72f), true);
        HoloUI.Stretch(dim.rectTransform);
        var background = new Color(10 / 255f, 22 / 255f, 22 / 255f, 0.95f);
        Graphic bg = style != null && style.panel != null
            ? HoloUI.Image("Panel", root.transform, style.panel, background, true)
            : Surface("Panel", root.transform, background, 12f, HoloPalette.Line);
        view.panel = bg.rectTransform;
        view.panel.anchorMin = view.panel.anchorMax = view.panel.pivot = new Vector2(0.5f, 0.5f);
        view.panel.sizeDelta = new Vector2(1520, 820);
        if (style != null && style.panelLine != null)
        {
            var line = HoloUI.Image("Line", view.panel, style.panelLine, HoloPalette.Teal.WithAlpha(0.6f));
            HoloUI.Stretch(line.rectTransform);
        }
        view.Build();
        view.HideNow();
        return view;
    }

    private void Build()
    {
        var top = HoloUI.Image("Top Bar", panel, null, Mint);
        HoloUI.Place(top.rectTransform, 24, 3, 1472, 3);
        var tag = HoloUI.Text("System Tag", panel, monoFont, "●  SYSTEM  ·  RHYTHM", 13, Mint, spacing: 12f);
        HoloUI.Place(tag.rectTransform, 40, 23, 1000, 22);
        Label("Title", "판정 싱크 조절", 34, 40, 51, 1000, 48, HoloPalette.Ink);
        Label("Subtitle", "키를 눌러 판정 싱크와 노트 속도를 직접 확인하세요  /  80 BPM", 17, 40, 109, 1020, 28, Muted);
        Divider("Header Divider", 40, 147, 1440, 1.5f);
        MakeButton("Close", "닫기", 1330, 32, 150, 48, Close);

        // 두 조절 행은 같은 열을 사용한다. 제목 / 감소 / 값 / 증가.
        Label("Speed Label", "노트 속도", 25, 40, 182, 165, 36, HoloPalette.Ink);
        Caption("Speed English", "NOTE SPEED", 40, 222, 165, 20);
        speedText = Label("Speed", "", 32, 495, 178, 180, 56, Mint);
        speedText.alignment = TextAlignmentOptions.Center;
        float[] speedSteps = { -1, -0.1f, -0.01f, 0.01f, 0.1f, 1 };
        string[] speedLabels = { "-1", "-0.1", "-0.01", "+0.01", "+0.1", "+1" };
        for (int i = 0; i < speedSteps.Length; i++)
        {
            float step = speedSteps[i];
            float x = i < 3 ? 220 + i * 90 : 690 + (i - 3) * 90;
            MakeButton("Speed " + i, speedLabels[i], x, 178, 80, 56, () => {
                draftSpeed = NoteScrollSetting.Normalize(draftSpeed + step); RefreshValues();
            });
        }
        Label("Speed Help", "배속이 높을수록 노트가 빨라집니다. 음악 재생 속도는 유지됩니다.", 17, 220, 251, 820, 30, Muted);
        Label("Sync Label", "판정 싱크", 25, 40, 314, 165, 36, HoloPalette.Ink);
        Caption("Sync English", "SYNC OFFSET", 40, 354, 165, 20);
        syncText = Label("Sync", "", 32, 495, 310, 180, 56, Mint);
        syncText.alignment = TextAlignmentOptions.Center;
        int[] syncSteps = { -10, -2, -1, 1, 2, 10 };
        for (int i = 0; i < syncSteps.Length; i++)
        {
            int step = syncSteps[i];
            float x = i < 3 ? 220 + i * 90 : 690 + (i - 3) * 90;
            MakeButton("Sync " + i, (step > 0 ? "+" : "") + step, x, 310, 80, 56, () => {
                draftSync = JudgementTimingSetting.Normalize(draftSync + step); RefreshValues();
            });
        }
        Label("Sync Help", "+는 노트와 판정을 늦추고, -는 앞당깁니다. 단위: ms\nFAST가 반복되면 -, SLOW가 반복되면 +로 조절하세요.", 17, 220, 385, 820, 54, HoloPalette.Amber);
        feedback = Label("Feedback", "박자 소리에 맞춰 키를 눌러보세요", 25, 40, 466, 1020, 45, Mint);
        feedback.alignment = TextAlignmentOptions.Center;
        statistics = Label("Statistics", "", 17, 40, 519, 1020, 72, Muted);
        statistics.alignment = TextAlignmentOptions.Center;
        MakeButton("Reset Measure", "다시 측정", 225, 612, 260, 50, ResetMeasurements);
        suggestButton = MakeButton("Suggest", "추천 싱크 적용", 535, 612, 460, 50, () => {
            if (!session.CanSuggest) return;
            draftSync = session.SuggestedSyncMs; RefreshValues();
        });
        Label("Save Help", "확인 전까지 임시 설정입니다. 소리가 안 들리면 전체/효과음 볼륨을 확인하세요.", 15, 40, 682, 1020, 30, Muted);
        Divider("Footer Divider", 40, 727, 1020, 1.5f);
        MakeButton("Cancel", "취소", 210, 751, 320, 50, Close);
        MakeButton("Apply", "확인", 580, 751, 420, 50, () => {
            RhythmSettings.SetValues(draftSpeed, draftSync); Close();
        });

        Divider("Preview Divider", 1105, 170, 1.5f, 630);
        Label("Preview Label", "노트 프리뷰", 23, 1140, 168, 340, 36, HoloPalette.Ink);
        var viewport = HoloUI.Node("Preview", panel, 1140, 212, 340, 490);
        viewport.gameObject.AddComponent<RectMask2D>();
        var go = new GameObject("Highway", typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(viewport, false);
        highway = go.AddComponent<RhythmPreviewHighway>();
        highway.raycastTarget = true;
        HoloUI.Stretch((RectTransform)go.transform);
        var trigger = go.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        entry.callback.AddListener(_ => Tap());
        trigger.triggers.Add(entry);
        cue = Label("Cue", "박자 소리 준비 중", 18, 1140, 715, 340, 28, Mint);
        cue.alignment = TextAlignmentOptions.Center;
        Label("Keys", "A / S / D / J / K / L\nSPACE 또는 레인 클릭", 16, 1140, 752, 340, 50, Muted).alignment = TextAlignmentOptions.Center;
    }

    private static HoloUIStyle ReadVisualStyle(Transform owner, TMP_FontAsset fallbackFont)
    {
        var source = owner != null ? owner.Find("Panel") : null;
        var title = source != null ? source.Find("Title") : null;
        var tag = source != null ? source.Find("Tag") : null;
        var close = source != null ? source.Find("Close") : null;
        var line = source != null ? source.Find("Line") : null;
        var buttonLine = close != null ? close.Find("Line") : null;
        var titleText = title != null ? title.GetComponent<TMP_Text>() : null;
        var tagText = tag != null ? tag.GetComponent<TMP_Text>() : null;
        var panelImage = source != null ? source.GetComponent<Image>() : null;
        var lineImage = line != null ? line.GetComponent<Image>() : null;
        var buttonImage = close != null ? close.GetComponent<Image>() : null;
        var buttonLineImage = buttonLine != null ? buttonLine.GetComponent<Image>() : null;
        return new HoloUIStyle {
            titleFont = titleText != null ? titleText.font : fallbackFont,
            monoFont = tagText != null ? tagText.font : fallbackFont,
            panel = panelImage != null ? panelImage.sprite : null,
            panelLine = lineImage != null ? lineImage.sprite : null,
            button = buttonImage != null ? buttonImage.sprite : null,
            buttonLine = buttonLineImage != null ? buttonLineImage.sprite : null
        };
    }

    private static Graphic Surface(string name, Transform parent, Color fill, float cut, Color border)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);
        var surface = go.AddComponent<RhythmSyncPreviewSurface>();
        surface.color = fill;
        surface.cornerCut = cut;
        surface.borderColor = border;
        surface.raycastTarget = true;
        return surface;
    }

    private void Divider(string name, float x, float y, float width, float height)
    {
        var line = HoloUI.Image(name, panel, null, HoloPalette.Line);
        HoloUI.Place(line.rectTransform, x, y, width, height);
    }

    private void Caption(string name, string value, float x, float y, float width, float height)
    {
        var text = HoloUI.Text(name, panel, monoFont, value, 11, HoloPalette.Dim, spacing: 5f);
        HoloUI.Place(text.rectTransform, x, y, width, height);
    }

    private static Color Mint { get { return HoloPalette.Teal; } }
    private static Color Muted { get { return HoloPalette.Mute; } }
    private TMP_Text Label(string name, string value, float size, float x, float y, float width, float height, Color color)
    {
        var textFont = name == "Speed" || name == "Sync" || name == "Cue" ? monoFont : font;
        var text = HoloUI.Text(name, panel, textFont, value, size, color, TextAlignmentOptions.TopLeft);
        HoloUI.Place(text.rectTransform, x, y, width, height);
        return text;
    }
    private Button MakeButton(string name, string value, float x, float y, float width, float height, UnityEngine.Events.UnityAction action)
    {
        bool primary = name == "Apply";
        var fill = primary ? HoloPalette.Teal : HoloPalette.Panel2;
        Graphic image = sharedStyle != null && sharedStyle.button != null
            ? HoloUI.Image(name, panel, sharedStyle.button, fill, true)
            : Surface(name, panel, fill, 8f, HoloPalette.Line);
        HoloUI.Place(image.rectTransform, x, y, width, height);
        if (sharedStyle != null && sharedStyle.buttonLine != null)
        {
            var line = HoloUI.Image("Line", image.transform, sharedStyle.buttonLine, HoloPalette.Line);
            HoloUI.Stretch(line.rectTransform);
        }
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
        var buttonFont = name.StartsWith("Speed ") || name.StartsWith("Sync ") ? monoFont : font;
        var label = HoloUI.Text("Text", image.transform, buttonFont, value, name == "Close" ? 20 : 22,
            primary ? HoloPalette.DarkInk : HoloPalette.Ink, TextAlignmentOptions.Center);
        HoloUI.Stretch(label.rectTransform);
        button.onClick.AddListener(() => {
            if (finishing) return;
            action();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        });
        return button;
    }

    protected override void OnOpened()
    {
        completed = false; suspended = false; finishing = false;
        group.interactable = true;
        draftSpeed = RhythmSettings.NoteSpeed; draftSync = RhythmSettings.SyncMs;
        baseSpeed = 15; deviceCalibrationMs = RhythmClock.DefaultNoteTimingCalibrationMs;
        var controller = FindAnyObjectByType<RhythmGameControllerV2>();
        if (controller != null)
        {
            baseSpeed = controller.BaseNoteSpeed;
            deviceCalibrationMs = controller.Clock.NoteTimingCalibrationMilliseconds;
            var field = controller.GetComponent<RhythmPlayFieldV2>();
            highway.Configure(field.NearZ, field.NoteSpawnZ, field.JudgeZ, field.NearHalfWidth, field.NoteSpawnHalfWidth);
        }
        ResetMeasurements();
        PauseBackgroundLoops();
        StartReference();
        RefreshValues();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void StartReference()
    {
        if (reference == null)
        {
            reference = gameObject.AddComponent<AudioSource>();
            reference.playOnAwake = false; reference.loop = true; reference.spatialBlend = 0;
            reference.ignoreListenerPause = true;
        }
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
        int count = (int)Math.Round(LoopBeats * RhythmCalibrationSession.BeatInterval * rate);
        var samples = new float[count];
        for (int beat = 0; beat < LoopBeats; beat++)
        {
            int start = (int)Math.Round(beat * RhythmCalibrationSession.BeatInterval * rate);
            for (int i = 0; i < rate * 0.035 && start + i < count; i++)
            {
                double t = i / (double)rate;
                samples[start + i] = (float)(0.55 * Math.Sin(2 * Math.PI * (beat % 4 == 0 ? 1300 : 950) * t)
                    * Math.Exp(-t * 115) * Math.Min(1, t / 0.001));
            }
        }
        referenceClip = AudioClip.Create("Rhythm calibration 80 BPM", count, 1, rate, false);
        referenceClip.SetData(samples, 0);
        reference.clip = referenceClip; reference.pitch = 1; reference.volume = GameSettings.SfxVolume;
        referenceTime = 0; sampleClock.Reset(); referenceStarted = false;
        if (AudioListener.pause) reference.Play();
        else reference.PlayScheduled(AudioSettings.dspTime + 0.25);
    }

    private void StopReference()
    {
        if (reference != null) { reference.Stop(); reference.clip = null; }
        if (referenceClip != null) { Destroy(referenceClip); referenceClip = null; }
        referenceStarted = false;
    }
    private void PauseBackgroundLoops()
    {
        pausedLoops.Clear();
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (source != reference && source.loop && source.isPlaying)
            { pausedLoops.Add(source); source.Pause(); }
    }
    private void RestoreBackgroundLoops()
    {
        foreach (var source in pausedLoops) if (source != null && source.isActiveAndEnabled) source.UnPause();
        pausedLoops.Clear();
    }

    protected override void Update()
    {
        ReadReferenceTime();
        base.Update();
        if (!IsOpen || highway == null) return;
        group.blocksRaycasts = true; // 닫히는 애니메이션 중에도 뒤 창으로 클릭이 새지 않게 한다.
        highway.SetFrame(referenceTime, NoteScrollSetting.ToWorldSpeed(baseSpeed, draftSpeed), deviceCalibrationMs, draftSync);
        double phaseBeat = referenceTime % RhythmCalibrationSession.BeatInterval;
        cue.text = referenceStarted ? (phaseBeat < 0.12 ? "BEAT" : "박자 소리에 맞춰 입력") : "박자 소리 준비 중";
    }

    private void ReadReferenceTime()
    {
        if (IsOpen && !suspended && reference != null && reference.clip != null)
        {
            double phase = reference.timeSamples / (double)reference.clip.frequency;
            if (reference.isPlaying && phase > 0) referenceStarted = true;
            if (referenceStarted)
            {
                referenceTime = sampleClock.Read(reference.timeSamples, reference.clip.frequency, reference.clip.length);
                reference.volume = GameSettings.SfxVolume;
            }
        }
    }

    protected override void HandleKeys()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (keyboard.aKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame
            || keyboard.jKey.wasPressedThisFrame || keyboard.kKey.wasPressedThisFrame || keyboard.lKey.wasPressedThisFrame
            || keyboard.spaceKey.wasPressedThisFrame) Tap();
    }
    private void Tap()
    {
        ReadReferenceTime();
        if (!IsOpen || finishing || suspended || !referenceStarted) return;
        double error, target;
        if (!session.TryTap(referenceTime, deviceCalibrationMs, draftSync, out error, out target)) return;
        double chartTime = JudgementTimingSetting.ChartTime(referenceTime, deviceCalibrationMs, draftSync);
        highway.ShowInput(target, chartTime);
        feedback.text = (Math.Abs(error) <= 20 ? "거의 일치" : error < 0 ? "FAST · 빠름" : "SLOW · 늦음")
            + "   " + (error >= 0 ? "+" : "") + error.ToString("0") + " ms";
        feedback.color = Math.Abs(error) <= 20 ? Mint : new Color(1, 0.5f, 0.65f);
        RefreshValues();
    }
    private void ResetMeasurements()
    {
        session.Reset();
        feedback.text = "박자 소리에 맞춰 키를 눌러보세요";
        feedback.color = Mint;
        highway.ResetFeedback();
        RefreshValues();
    }

    private void RefreshValues()
    {
        if (speedText == null) return;
        speedText.text = draftSpeed.ToString("0.00");
        syncText.text = (draftSync >= 0 ? "+" : "") + draftSync + " ms";
        suggestButton.interactable = session.CanSuggest;
        if (session.Count == 0) statistics.text = "같은 박자에 한 번씩 입력하세요. 8회 이상 안정적으로 입력하면 추천값이 나옵니다.";
        else statistics.text = "측정 " + session.Count + "회 / 현재 중앙 오차 "
            + (session.MedianDesiredMs - draftSync).ToString("+0;-0;0") + " ms / 흔들림 " + session.VariationMs.ToString("0") + " ms\n"
            + (session.CanSuggest ? "추천 싱크: " + session.SuggestedSyncMs + " ms · 버튼으로 임시 적용 후 다시 확인하세요."
                : session.Count < 8 ? "추천값까지 " + (8 - session.Count) + "회 더 입력하세요." : "박자 소리에 맞춰 일정하게 입력해 보세요.");
    }

    protected override void OnClosing()
    {
        finishing = true;
        group.interactable = false;
        StopReference(); RestoreBackgroundLoops();
    }
    protected override void OnClosed() { Complete(); }
    private void OnDisable()
    {
        StopReference(); RestoreBackgroundLoops();
        if (IsOpen) HideNow();
        Complete();
    }
    private void Complete()
    {
        if (completed) return;
        completed = true;
        Closed?.Invoke();
    }
    private void OnApplicationFocus(bool focused)
    {
        if (!IsOpen) return;
        if (!focused) { suspended = true; StopReference(); }
        else if (suspended)
        {
            suspended = false; StartReference(); ResetMeasurements();
        }
    }
}
