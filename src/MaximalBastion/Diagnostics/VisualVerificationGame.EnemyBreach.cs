using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Effects;
using MaximalBastion.Enemies;
using MaximalBastion.Multiplayer;
using MaximalBastion.Rendering;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Diagnostics;

public sealed partial class VisualVerificationGame
{
    private void AssertEnemyBreachIntel(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        Color[]? standard = null;
        foreach (var rank in new[] { "Standard", "Elite", "Boss" })
        {
            var sample = EnemyRankSample(content, rank == "Boss" ? "t5_regenerator" : "t1_crawler", rank);
            var enemy = sample.Enemy;
            if (rank == "Boss")
            {
                foreach (var type in Enum.GetValues<StatusType>())
                    enemy.ApplyStatus(new StatusApplication { Type = type, Magnitude = .3f, Duration = 20 });
                enemy.ApplyHealthDamage(enemy.MaxHealth * .55f);
                enemy.TickRuntimeTimers(1.1f);
                enemy.SetFormationSpeedMultiplier(1.2f);
                Require(EnemyConditionPresentation.Compose(enemy).ActiveCount == 8,
                    "The boss breach fixture has all eight active conditions.", assertions);
                var exposeDetail = EnemyConditionPresentation.Detail(enemy, EnemyCondition.Exposed);
                Require(exposeDetail.StartsWith("+30% DAMAGE TAKEN", StringComparison.Ordinal) &&
                        font.MeasureString(exposeDetail).X * UIManager.EnemyConditionRow(0, 7).Scale * GameConstants.FontDrawScale <= 134,
                    "Expose names the incoming damage increase and fits its complete timer in the 134px condition column.", assertions);
            }
            var detail = EnemyInfo.Breach(enemy);
            Require(font.MeasureString(detail.Summary).X * .55f * GameConstants.FontDrawScale <= 156 &&
                    574 + font.MeasureString(detail.Summary).Y * .55f * GameConstants.FontDrawScale < 595,
                $"{rank}: the complete breach warning fits its dedicated row above the condition divider.", assertions);
            var last = UIManager.EnemyConditionRow(6, 7);
            Require(last.DetailY + font.LineSpacing * last.Scale * GameConstants.FontDrawScale < 712,
                "The last condition detail stays inside the enemy Intel card.", assertions);
            var ui = new UIManager(font, display);
            ConfigureUi(ui, content);
            var position = PresentationFrame.Create(sample.Session, 0).EnemyPosition(enemy);
            var checksum = SessionChecksum.Compute(sample.Session, 0);
            ui.HandleGameplayInput(Pointer(position.X, position.Y, true), sample.Session);
            ui.HandleGameplayInput(Pointer(1100, 600), sample.Session);
            var pixels = RenderPixels(ui, GameState.Playing, sample.Session);
            AssertEnemyIntelConditionRows(enemy, font, pixels, rank, assertions);
            Require(ui.SelectedEnemyIntelTarget(sample.Session) == enemy &&
                    checksum == SessionChecksum.Compute(sample.Session, 0),
                $"{rank}: breach inspection preserves authoritative gameplay state.", assertions);
            if (standard is null) standard = pixels;
            else Require(CountChangedPixels(standard, pixels, new Rectangle(980, 574, 274, 20)) > 10,
                $"{rank}: its rank-adjusted breach amount is visibly distinct from the standard enemy.", assertions);
            using var rendered = RenderScene(ui, GameState.Playing, sample.Session);
            using var native = DownsampleEnemyLaneScene(rendered);
            scenes.Add(SaveTierScene(native, $"enemy-breach-{rank.ToLowerInvariant()}.png"));
            if (rank == "Standard")
            {
                enemy.SetFormationSpeedMultiplier(1.2f);
                var supported = RenderPixels(ui, GameState.Playing, sample.Session);
                AssertEnemyIntelConditionRows(enemy, font, supported, "Formation-only", assertions);
                using var supportedScene = RenderScene(ui, GameState.Playing, sample.Session);
                using var supportedNative = DownsampleEnemyLaneScene(supportedScene);
                scenes.Add(SaveTierScene(supportedNative, "enemy-intel-formation-accelerated.png"));
            }
        }
    }

    private static void AssertEnemyIntelConditionRows(EnemyInstance enemy, SpriteFont font, Color[] pixels,
        string label, ICollection<string> assertions)
    {
        var bottom = new Rectangle(980, 700, 274, 10);
        Require(CountColorPixels(pixels, bottom, ColorPalette.PanelAlt) ==
                bottom.Width * bottom.Height * GameConstants.RenderScale * GameConstants.RenderScale,
            $"{label}: the enemy Intel card leaves its bottom margin free of notes.", assertions);
        Span<EnemyCondition> active = stackalloc EnemyCondition[8];
        var count = EnemyConditionPresentation.CopyActive(enemy, active, exclude: EnemyCondition.Shield);
        if (count == 0)
        {
            var emptyConditions = new Rectangle(980, 594, 274, 104);
            Require(CountColorPixels(pixels, emptyConditions, ColorPalette.PanelAlt) ==
                    emptyConditions.Width * emptyConditions.Height * GameConstants.RenderScale * GameConstants.RenderScale,
                $"{label}: enemies without conditions leave the condition area empty.", assertions);
        }
        for (var index = 0; index < count; index++)
        {
            var conditionDetail = EnemyConditionPresentation.Detail(enemy, active[index]);
            var (x, y, scale, detailY) = UIManager.EnemyConditionRow(index, count);
            var width = font.MeasureString(conditionDetail).X * GameConstants.FontDrawScale;
            Require(Math.Min(scale, 134 / width) >= .45f && detailY + 10 < 700,
                $"{label}: the complete {EnemyConditionPresentation.Name(active[index])} detail fits its condition column.", assertions);
            if (active[index] != EnemyCondition.Acceleration) continue;
            var heading = new Rectangle(x + 16, y, 118, detailY - y);
            var detail = new Rectangle(x, detailY, 134, 12);
            Require(CountColorPixels(pixels, heading, ColorPalette.AccelerationGem) > 4 &&
                    CountColorPixels(pixels, detail, ColorPalette.Paper) > 4 &&
                    ColorPalette.ContrastRatio(ColorPalette.AccelerationGem, ColorPalette.PanelAlt) >= 4.5f,
                $"{label}: acceleration has a readable grey heading and distinct white speed detail.", assertions);
        }
    }
}
