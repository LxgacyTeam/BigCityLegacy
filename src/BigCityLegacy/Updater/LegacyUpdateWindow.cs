using BigCityLegacy.UI;
using BigCityLegacy.Api;
using UnityEngine;

internal sealed class LegacyUpdateWindow : MonoBehaviour
{
    private static LegacyUpdateWindow instance;

    private LegacyUIWindow window;
    private LegacyUpdateInfo update;
    private LegacyMarkdownLayout releaseNotes;
    private readonly LegacyUIScrollView notesScroll = new LegacyUIScrollView(new Rect()) { ShowHorizontalScrollbar = false };

    internal static void Show(LegacyUpdateInfo update)
    {
        if (update == null)
        {
            return;
        }

        EnsureInstance();
        instance.update = update;
        instance.releaseNotes = string.IsNullOrWhiteSpace(update.ReleaseNotes) ? null : LegacyMarkdown.CreateLayout(update.ReleaseNotes);
        instance.notesScroll.ResetScroll();
        instance.window.Rect = GetStartRect(instance.releaseNotes != null);
        instance.window.Visible = true;
        instance.enabled = true;
    }
    internal static void Hide()
    {
        if (instance) instance.Close();
    }

    private static void EnsureInstance()
    {
        if (instance)
        {
            return;
        }

        GameObject go = new GameObject("BigCityLegacy_UpdateWindow");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LegacyUpdateWindow>();
    }

    private void Awake()
    {
        instance = this;
        window = new LegacyUIWindow(
            LegacyLocalizer.Text("BigCityLegacy update", "Обновление BigCityLegacy"),
            GetStartRect(false),
            new LegacyUIWindowOptions
            {
                BackdropBlur = true,
                BlurTintAlpha = 0.75f,
                Draggable = true,
                ClampToScreen = true,
                ShowCloseButton = true,
                FadeWhileDragging = true,
                DragAlpha = 0.68f,
                HeaderHeight = 38f,
                ScreenPadding = 8f,
                InputBlockMode = LegacyUIInputBlockMode.Window
            });

        window.Visible = false;

        enabled = false;
    }

    private void OnGUI()
    {
        if (window == null || !window.IsRendered || update == null)
        {
            enabled = false;
            return;
        }

        using (LegacyClientUI.Scope(-22000))
        {
            window.Draw(DrawContent);
        }
    }

    private void DrawContent(Rect content)
    {
        float x = content.x;
        float y = content.y;
        float w = content.width;

        GUIStyle updTitle = new GUIStyle(LegacyUI.Styles.Title);
        updTitle.fontStyle = FontStyle.Normal;

        GUI.Label(new Rect(x, y, w, 24f), LegacyLocalizer.Text("New version available", "Доступна новая версия"), updTitle);
        y += 32f;

        string versionLine = LegacyLocalizer.Text("<b>Current version:</b>", "<b>Текущая версия:</b>") + " " + update.CurrentVersion + "\n" +
                             LegacyLocalizer.Text("<b>Latest release:</b>", "<b>Последний релиз:</b>") + " " + update.LatestVersion;
        LegacyUI.HintBox(new Rect(x, y, w, 56f), versionLine);
        if (!string.IsNullOrEmpty(LegacyInstallerUpdater.Status))
            LegacyUI.Status(new Rect(x, y + 52f, w, 38f), LegacyInstallerUpdater.Status +
                (LegacyInstallerUpdater.Busy ? " " + (LegacyInstallerUpdater.Progress * 100f).ToString("0") + "%" : ""));

        if (LegacyInstallerUpdater.Busy)
            LegacyUI.ProgressBar(new Rect(x, content.yMax - 48f, w, 10f), LegacyInstallerUpdater.Progress);

        if (releaseNotes != null)
        {
            float notesTop = y + (string.IsNullOrEmpty(LegacyInstallerUpdater.Status) ? 58f : 94f);
            notesScroll.ViewRect = new Rect(x, notesTop, w, Mathf.Max(1f, content.yMax - 56f - notesTop));
            float width = Mathf.Max(1f, w - notesScroll.ScrollbarSize - notesScroll.ScrollbarSpacing);
            notesScroll.ContentRect = new Rect(0, 0, width, releaseNotes.Measure(Mathf.Max(1f, width - notesScroll.Padding * 2f)) + notesScroll.Padding * 2f);
            notesScroll.Draw(area => releaseNotes.Draw(area));
        }

        float btnY = content.yMax - 30f;
        float gap = 8f;
        float btnW = (w - gap * 2f) / 3f;

        if (LegacyUI.GreenButton(new Rect(x, btnY, btnW, 28f), LegacyLocalizer.Text("Download", "Скачать")))
        {
            LegacyInstallerUpdater.DownloadUpdate(BigCityLegacyPlugin.Instance, update);
        }

        if (LegacyUI.Button(new Rect(x + btnW + gap, btnY, btnW, 28f), LegacyLocalizer.Text("Changelog", "Изменения")))
        {
            var url = LegacyMarkdown.SafeUrl(update.ReleaseUrl);
            if (url != null) Application.OpenURL(url);
        }

        if (LegacyUI.Button(new Rect(x + (btnW + gap) * 2f, btnY, btnW, 28f), LegacyLocalizer.Text("Later", "Позже")))
        {
            Close();
        }
    }

    private void Close()
    {
        if (window != null)
        {
            window.Visible = false;
        }
    }

    private static Rect GetStartRect(bool hasNotes)
    {
        float width = hasNotes ? 660f : 460f;
        float height = hasNotes ? 520f : 245f;
        if (Screen.width <= 0 || Screen.height <= 0)
        {
            return new Rect(180f, 120f, width, height);
        }
        var bounds = LegacyUI.VirtualScreenSize;
        width = Mathf.Min(width, bounds.x - 16f);
        height = Mathf.Min(height, bounds.y - 16f);
        return new Rect((bounds.x - width) * 0.5f, (bounds.y - height) * 0.5f, width, height);
    }
}
