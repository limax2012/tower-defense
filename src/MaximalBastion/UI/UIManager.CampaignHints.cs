using MaximalBastion.Core;
using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    internal static readonly Rectangle CampaignHintButton = new(1112, 59, 156, 28);
    internal static readonly Rectangle CampaignHintDismissButton = new(1176, 486, 78, 30);
    private CampaignHints? _campaignHints;
    private CampaignHint? _campaignHint;
    private bool _readingHint;
    private bool _hintCardVisible;

    private void PrepareCampaignHint(GameState state, GameSession session)
    {
        _hintCardVisible = false;
        if (state != GameState.Playing || Tutorial is not null || session.IsSandbox || !_settings.ShowCampaignHints)
        {
            _campaignHint = null;
            _readingHint = false;
            return;
        }
        if (_campaignHints?.Session != session) _campaignHints = new CampaignHints(session);
        var next = _campaignHints.Current(_settings);
        if (session.PlacementTowerId is not null || session.TacticalPlacement != TacticalPlacementKind.None ||
            _targetPickerOpen) next = null;
        if (!ReferenceEquals(next, _campaignHint)) _readingHint = false;
        _campaignHint = next;
    }

    private UiAction? HandleCampaignHintInput(InputSnapshot input, GameSession session)
    {
        if (_campaignHint is null || _campaignHints?.Session != session || Tutorial is not null) return null;
        if (input.LeftPressed && input.IsMouseOverLogicalCanvas)
        {
            var point = input.MousePosition.ToPoint();
            if (CampaignHintButton.Contains(point))
            {
                _readingHint = !_readingHint;
                return UiAction.None;
            }
            if (_hintCardVisible && CampaignHintDismissButton.Contains(point))
            {
                _settings.DismissedCampaignHints |= _campaignHint.Id;
                _readingHint = false;
                _campaignHint = null;
                return UiAction.DismissCampaignHint;
            }
        }
        if (input.LeftPressed || input.RightPressed || input.EscapePressed || input.TargetPressed)
            _readingHint = false;
        return null;
    }

    private void DrawCampaignHint(SpriteBatch batch, PrimitiveRenderer p, CampaignHint hint)
    {
        _hintCardVisible = true;
        var area = new Rectangle(972, 474, 296, 236);
        var accent = ColorPalette.Gold;
        p.FillRect(batch, area, ColorPalette.PanelAlt);
        p.FillRect(batch, new Rectangle(area.X, area.Y, 4, area.Height), accent);
        DrawFittedText(batch, hint.Wave > 0 ? $"WAVE {hint.Wave:00}   ·   FIELD TIP" : "FIELD TIP",
            new Vector2(989, 493), accent, .64f, 178);
        DrawDisplayValue(batch, hint.Title, new Vector2(989, 529), ColorPalette.Paper, .97f, 264);
        DrawFittedText(batch, hint.Fact, new Vector2(989, 571), ColorPalette.Paper, .75f, 264);
        DrawFittedText(batch, hint.Detail, new Vector2(989, 595), ColorPalette.Paper, .75f, 264);
        DrawFittedText(batch, hint.Action, new Vector2(989, 639), ColorPalette.Cyan, .75f, 264);
        DrawFittedText(batch, hint.FollowUp, new Vector2(989, 663), ColorPalette.Cyan, .75f, 264);
        DrawButton(batch, p, CampaignHintDismissButton, "GOT IT", true, accent);
    }
}
