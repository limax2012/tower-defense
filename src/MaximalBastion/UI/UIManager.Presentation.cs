using MaximalBastion.Analytics;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(text))]
    internal static string? FormatFieldSeparators(string? text) =>
        text?.Replace(" // ", " · ").Replace(" / ", " · ");

    private const int MenuMargin = 24;
    private const float MenuHeadingScale = 1.5f;
    private const float ControlTextScale = .65f;
    private const float SecondarySurfaceTint = .045f;
    private const float HoverSurfaceTint = .13f;
    private const int ButtonShadowDepth = 3;
    private static readonly Rectangle MenuFrameBounds = new(MenuMargin, MenuMargin,
        GameConstants.LogicalWidth - MenuMargin * 2, GameConstants.LogicalHeight - MenuMargin * 2);
    private static Rectangle PageHeadingBand(int? lowerEdge = null) => new(300, MenuFrameBounds.Top + 2,
        680, (lowerEdge ?? CommandSurfaceArt.UpperConduitTop(MenuFrameBounds)) - MenuFrameBounds.Top - 2);
    private int _settingsCategory;
    private int _careerCategory;
    private bool _resultDetails;
    internal static readonly Rectangle ResultDetailsBounds = new(824, 101, 158, 32);
    internal static readonly Rectangle SandboxPlateBounds = new(1124, 205, 144, 19);
    internal static Rectangle SettingsCategoryBounds(int index) => new(350 + index * 196, 164, 188, 38);
    internal static Rectangle CareerCategoryBounds(int index) => new(330 + index * 210, 105, 200, 36);
    internal bool ResultDetailsVisible => _resultDetails;
    internal string RetryActionLabel => _retryContinuesSolo ? "RETRY SOLO" : "RETRY WAVE";

    internal IReadOnlyList<(UiAction Action, string Label)> MainMenuActions()
    {
        var actions = new List<(UiAction, string)> { (UiAction.OpenSoloSetup, "PLAY") };
        if (PlatformCapabilities.OnlineCoOp) actions.Add((UiAction.CoOp, "CO-OP"));
        actions.Add((UiAction.LoadGame, "LOAD"));
        actions.Add((UiAction.RunHistory, "HISTORY"));
        actions.Add((UiAction.Settings, "SETTINGS"));
        if (PlatformCapabilities.ExitCommand) actions.Add((UiAction.Exit, "QUIT"));
        return actions;
    }

    internal Rectangle MainMenuActionBounds(UiAction action)
    {
        var items = MainMenuActions();
        const int gap = 12;
        var height = items.Sum(item => MenuActionHeight(item.Action)) + (items.Count - 1) * gap;
        var y = 470 - (height + ButtonShadowDepth) / 2;
        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0) y += gap;
            var rowHeight = MenuActionHeight(items[i].Action);
            if (items[i].Action == action) return new Rectangle(490, y, 300, rowHeight);
            y += rowHeight;
        }
        return Rectangle.Empty;

        static int MenuActionHeight(UiAction item) => item == UiAction.OpenSoloSetup ? 50 : 42;
    }

    private static Color MainMenuActionAccent(UiAction action) => action switch
    {
        UiAction.OpenSoloSetup => ColorPalette.Gold,
        UiAction.CoOp => ColorPalette.Violet,
        UiAction.LoadGame => ColorPalette.Cobalt,
        UiAction.RunHistory => ColorPalette.Green,
        UiAction.Exit => ColorPalette.Coral,
        _ => ColorPalette.Muted
    };

    private bool SettingVisible(int index) => index == 7 || _settingsCategory switch
    {
        0 => index is 0 or 1 or 2,
        1 => index is 3 or 4,
        _ => index is 5 or 6
    };

    private static string ModeSummary(string id) => id switch
    {
        "standard" => "Full arsenal.",
        "core_six" => "Six core tower types only.",
        "no_reserves" => "No Plates, Forge, manual Protocols, or selling.",
        "close_quarters" => "Enemies boost their allies and disrupt your towers.",
        "sandbox_lab" => "Unlimited resources. Spawn enemies and test defenses.",
        _ => ""
    };

    internal (string? Name, string Description) SetupSummary
    {
        get
        {
            if (_difficulties.Count == 0 || _challenges.Count == 0) return (null, "");
            var point = _hudPointer.ToPoint();
            var difficulty = _difficulties[_selectedDifficultyIndex];
            var mode = _challenges[_selectedChallengeIndex];
            for (var i = 0; i < _difficulties.Count; i++)
                if (SetupCardRectangle(1, i, _difficulties.Count).Contains(point))
                    return (_difficulties[i].DisplayName, FormatFieldSeparators(_difficulties[i].Description));
            var modes = SetupChallenges();
            for (var i = 0; i < modes.Count; i++)
                if (SetupCardRectangle(2, i, modes.Count).Contains(point))
                    return (modes[i].MenuLabel, ModeSummary(modes[i].Id));
            return (null, mode.IsSandbox ? ModeSummary(mode.Id)
                : $"{FormatFieldSeparators(difficulty.Description)}  ·  {ModeSummary(mode.Id)}");
        }
    }

    private void DrawSetupSummary(SpriteBatch batch)
    {
        var (name, description) = SetupSummary;
        var center = new Vector2(640, 560);
        const float maxWidth = 938;
        if (name is null)
        {
            DrawFittedCenteredText(batch, description, center, ColorPalette.Paper, ControlTextScale, maxWidth);
            return;
        }

        var detail = $"  ·  {description}";
        var label = Measure(_displayFont, name, .70f * _displayRasterScale);
        var rule = Measure(_font, detail, ControlTextScale);
        var width = label.Width + rule.Width;
        var fit = MathF.Min(1, maxWidth / width);
        var ascent = MathF.Max(label.Ascent, rule.Ascent);
        var descent = MathF.Max(label.Descent, rule.Descent);
        var midY = (SetupCardRectangle(2, 0, 1).Bottom + SetupActionTop) * .5f;
        var at = new Vector2(center.X - width * fit * .5f, midY + (ascent - descent) * fit * .5f);
        batch.DrawString(_displayFont, name, at, ColorPalette.Cyan, 0, label.Origin, label.Scale * fit, SpriteEffects.None, 0);
        at.X += label.Width * fit;
        batch.DrawString(_font, detail, at, ColorPalette.Paper, 0, rule.Origin, rule.Scale * fit, SpriteEffects.None, 0);

        // Both fonts share a baseline. Only the visible lettering counts toward vertical centering.
        (Vector2 Origin, float Scale, float Width, float Ascent, float Descent) Measure(
            SpriteFont font, string text, float scale)
        {
            scale *= GameConstants.FontDrawScale;
            var baseline = TextInkExtents(font, "H").Y;
            var ink = TextInkExtents(font, text);
            return (new Vector2(0, baseline), scale, font.MeasureString(text).X * scale,
                (baseline - ink.X) * scale, (ink.Y - baseline) * scale);
        }
    }

    private void DrawSettings(SpriteBatch b, PrimitiveRenderer p)
    {
        DrawMenuFrame(b, p);
        DrawHeading(b, "Settings", PageHeadingBand());
        var categories = new[] { "DISPLAY", "AUDIO", "GAMEPLAY" };
        for (var i = 0; i < categories.Length; i++)
            DrawSetupChoice(b, p, SettingsCategoryBounds(i), categories[i], ColorPalette.Cyan, i == _settingsCategory);
        if (_settingsCategory == 0)
        {
            DrawSetting(b, p, _windowModeButton, "Fullscreen", _settings.Fullscreen);
            if (PlatformCapabilities.ConfigurableVSync)
                DrawSetting(b, p, _vsyncButton, "V-Sync", _settings.VSync);
            DrawSetting(b, p, _effectsButton, "Reduced effects", _settings.ReducedEffects);
        }
        else if (_settingsCategory == 1)
        {
            DrawVolumeSlider(b, p, _volumeButton, "Sound", _settings.SfxVolume, ColorPalette.Cyan);
            DrawVolumeSlider(b, p, _musicVolumeButton, "Music", _settings.MusicVolume, ColorPalette.Cyan);
        }
        else
        {
            DrawSetting(b, p, _autoStartButton, "Auto waves", null);
            DrawSetting(b, p, _hotkeyBadgesButton, "Hotkey labels", _settings.ShowHotkeyBadges);
        }
        DrawButton(b, p, _settingsBackButton, "BACK", true, ColorPalette.CardOutline);
        if (!string.IsNullOrWhiteSpace(_settingsStatus)) DrawMenuStatus(b, _settingsStatus, ColorPalette.Muted);
    }

    private Rectangle DelayArrow(int direction) => new(
        _autoStartButton.Right + (direction < 0 ? -158 : -54), _autoStartButton.Center.Y - 18, 36, 36);

    private void DrawSetting(SpriteBatch b, PrimitiveRenderer p, Rectangle bounds, string label, bool? value)
    {
        var hovered = bounds.Contains(_hudPointer.ToPoint());
        p.FillRect(b, bounds, hovered ? ColorPalette.Surface(ColorPalette.Cyan, .10f) : ColorPalette.PanelAlt);
        p.DrawRect(b, bounds, hovered ? ColorPalette.Cyan : ColorPalette.CardOutline);
        var center = bounds.Center.Y;
        DrawText(b, label, new Vector2(bounds.Left + 20, center - 12), ColorPalette.Paper, .78f);
        if (value is bool toggled)
        {
            var color = toggled ? ColorPalette.Cyan : ColorPalette.Muted;
            DrawTextRight(b, toggled ? "ON" : "OFF", new Vector2(bounds.Right - 82, center - 10), color, .64f);
            var rail = new Rectangle(bounds.Right - 64, center - 10, 44, 20);
            p.FillRect(b, rail, toggled ? ColorPalette.Surface(color, .25f) : ColorPalette.Navy);
            p.DrawRect(b, rail, color);
            p.FillRect(b, new Rectangle(rail.Left + (toggled ? 25 : 3), rail.Top + 3, 16, 14), color);
            return;
        }

        var delay = _settings.AutoStartWaves ? $"{_settings.AutoStartDelaySeconds}s" : "OFF";
        DrawText(b, delay, new Vector2(bounds.Right - 88, center), ColorPalette.Paper, .72f, true);
        DrawButton(b, p, DelayArrow(-1), "<", true, ColorPalette.Cyan);
        DrawButton(b, p, DelayArrow(1), ">", true, ColorPalette.Cyan);
    }

    private static void DrawKeyboardFocus(SpriteBatch b, PrimitiveRenderer p, Rectangle bounds)
    {
        bounds.Inflate(4, 4);
        p.DrawRect(b, bounds, ColorPalette.Paper, 2);
    }

    private const float HostTextScale = .70f;
    private const float ConnectionScale = .66f;

    private string? _wrappedConnectionDetail;
    private int _wrappedConnectionWidth;
    private string[] _wrappedConnectionLines = [];

    private string _addressSource = "";
    private string _visibleAddress = "";

    internal string VisibleHostAddress()
    {
        if (_addressSource == _joinHostInput) return _visibleAddress;
        var visible = _joinHostInput;
        for (var start = 1; start < _joinHostInput.Length &&
             _font.MeasureString(visible).X * GameConstants.FontDrawScale * HostTextScale > _joinHostField.Width - 32; start++)
            visible = "..." + _joinHostInput[start..];
        _addressSource = _joinHostInput;
        return _visibleAddress = visible;
    }

    internal string[] ConnectionLines(int width)
    {
        if (width == _wrappedConnectionWidth && CoOpLobbyDetail == _wrappedConnectionDetail)
            return _wrappedConnectionLines;

        var lines = new List<string>();
        var text = CoOpLobbyDetail.Trim();
        while (text.Length > 0)
        {
            if (lines.Count == 3)
            {
                lines.Add(Ellipsize(text, ConnectionScale, width));
                break;
            }
            var count = 0;
            while (count < text.Length &&
                   _font.MeasureString(text[..(count + 1)]).X * GameConstants.FontDrawScale * ConnectionScale <= width)
                count++;
            if (count < text.Length && text.LastIndexOf(' ', count) is var space && space > 0)
                count = space;
            count = Math.Max(1, count);
            lines.Add(text[..count]);
            text = text[count..].TrimStart();
        }
        _wrappedConnectionDetail = CoOpLobbyDetail;
        _wrappedConnectionWidth = width;
        _wrappedConnectionLines = lines.Count > 0 ? lines.ToArray() : [""];
        return _wrappedConnectionLines;
    }

    private void DrawConnectionDetail(SpriteBatch batch, string[] lines, int top)
    {
        for (var i = 0; i < lines.Length; i++)
            DrawText(batch, lines[i], new Vector2(640, top + 22 * i), ColorPalette.Paper, ConnectionScale, true);
    }

    private void DrawMenuStatus(SpriteBatch b, string status, Color color)
    {
        if (string.IsNullOrWhiteSpace(status) ||
            status == "Completed campaigns and endless progress are recorded locally.") return;
        DrawFittedCenteredText(b, status, new Vector2(640, 666), color, .56f, 1120);
    }

    private void DrawCareerProgress(SpriteBatch b, PrimitiveRenderer p)
    {
        DrawMenuFrame(b, p, ColorPalette.Gold);
        DrawHeading(b, "Achievements", PageHeadingBand(CareerCategoryBounds(0).Top - 1),
            lowerBoundary: "Category tabs");
        var categories = new[] { "ACHIEVEMENTS", "MEDALS", "RECORDS" };
        for (var i = 0; i < 3; i++)
            DrawSetupChoice(b, p, CareerCategoryBounds(i), categories[i], ColorPalette.Cyan, i == _careerCategory);
        var career = CareerProgression.Analyze(_runHistory);
        if (_careerCategory == 2 && career.DeepestRun is null)
        {
            DrawText(b, "NO RECORDS YET", new Vector2(640, 350), ColorPalette.Muted, .62f, true);
        }
        else if (_careerCategory == 2)
        {
            var labels = new[] { "CAMPAIGNS WON", "FARTHEST WAVE", "FASTEST WIN", "FEWEST TOWERS" };
            var values = new[] { career.CampaignsSecured.ToString(),
                CareerRunLabel(career.DeepestRun, r => r.CurrentWave.ToString()),
                CareerRunLabel(career.FastestClear, r => FormatRunDuration(r.DefenseSeconds)),
                CareerRunLabel(career.LeanestClear, r => (r.FinalLayout?.Towers.Count ?? 0).ToString()) };
            for (var i = 0; i < 4; i++)
            {
                var y = 195 + i * 80;
                var card = new Rectangle((GameConstants.LogicalWidth - 650) / 2, y, 650, 67);
                p.FillRect(b, card, ColorPalette.PanelAlt * .62f);
                p.Line(b, new Vector2(card.Left, y + 66), new Vector2(card.Right, y + 66), ColorPalette.Divider);
                DrawText(b, labels[i], new Vector2(card.Left + 30, y + 12), ColorPalette.Muted, .48f);
                DrawFittedText(b, values[i], new Vector2(card.Left + 30, y + 34), ColorPalette.Paper, .70f, 590);
            }
        }
        else
        {
            var achievements = _careerCategory == 0;
            var page = achievements ? _careerAchievementPage : _careerMedalPage;
            var size = achievements ? 8 : 7;
            var count = achievements ? career.Achievements.Count : career.Medals.Count;
            var pages = Math.Max(1, (count + size - 1) / size);
            for (var i = 0; i < Math.Min(size, count - page * size); i++)
            {
                var index = page * size + i;
                var y = 164 + i * 51;
                var name = achievements ? career.Achievements[index].DisplayName : career.Medals[index].Definition.DisplayName;
                var description = achievements ? career.Achievements[index].Description : career.Medals[index].Definition.Description;
                var complete = achievements ? career.Achievements[index].IsUnlocked : career.Medals[index].IsUnlocked;
                var progress = complete ? "COMPLETE" : achievements ? career.Achievements[index].Progress : "LOCKED";
                var accent = achievements ? ColorPalette.Cyan : ColorPalette.Gold;
                p.FillRect(b, new Rectangle(84, y - 3, 1112, 47), complete
                    ? ColorPalette.Surface(accent, .045f) : ColorPalette.Panel * .88f);
                if (achievements)
                    DrawCompletionInsignia(b, p, new Vector2(110, y + 20), 15, complete, accent);
                else
                    DrawMedal(b, p, new Vector2(108, y + 20), career.Medals[index].Definition.Id, complete);
                p.Line(b, new Vector2(134, y + 47), new Vector2(1196, y + 47), ColorPalette.Divider);
                DrawText(b, name, new Vector2(140, y), ColorPalette.Paper, .72f);
                DrawFittedText(b, description, new Vector2(140, y + 23), ColorPalette.Muted, .56f, 800);
                DrawTextRight(b, progress, new Vector2(1186, y + 2), complete ? ColorPalette.GreenText : ColorPalette.Muted, .56f);
                DrawAchievementProgress(b, p, new Rectangle(1048, y + 30, 138, 3),
                    complete ? 1 : achievements ? AchievementProgressFraction(career.Achievements[index].Progress) : 0, accent);
            }
            if (pages > 1)
            {
                DrawButton(b, p, _careerAchievementPreviousButton, "<", page > 0, ColorPalette.CardOutline);
                DrawText(b, $"{page + 1}/{pages}", new Vector2(1120, 606), ColorPalette.Muted, .46f, true);
                DrawButton(b, p, _careerAchievementNextButton, ">", page + 1 < pages, ColorPalette.CardOutline);
            }
        }
        DrawButton(b, p, _runHistoryCareerBackButton, "BACK", true, ColorPalette.CardOutline);
    }
}
