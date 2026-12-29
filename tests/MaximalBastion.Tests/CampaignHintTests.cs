using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Effects;
using MaximalBastion.Persistence;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Tests;

internal static class CampaignHintTests
{
    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        foreach (var (map, armorWave) in new[] { ("foundry_loop", 6), ("crosswind_basin", 4),
                     ("prism_circuit", 4), ("relay_divide", 6) })
        {
            var session = new GameSession(content, map, "bastion", "standard");
            var hints = new CampaignHints(session);
            var settings = new UserSettings();
            foreach (var (wave, id) in new[] { (map == "foundry_loop" ? 3 : 2, CampaignHintId.Runners),
                         (armorWave, CampaignHintId.Armor), (10, CampaignHintId.Shields),
                         (14, CampaignHintId.Regeneration), (20, CampaignHintId.Boss), (21, CampaignHintId.Apex) })
            {
                session.Waves.RestoreSaveData(new WaveSaveData { CurrentWaveNumber = wave - 1 });
                var tip = hints.Current(settings);
                Check.True(tip?.Id == id && tip.Wave == wave, $"{map} offers {id} before wave {wave}");
                if (id == CampaignHintId.Regeneration)
                {
                    var lives = map switch { "foundry_loop" => "6", "crosswind_basin" => "5", _ => "5-6" };
                    Check.True(tip!.Title.EndsWith($"· {lives} lives", StringComparison.Ordinal),
                        $"{map} accounts for Elite and mixed-rank Regenerators");
                }
                session.StartNextWave();
                Check.True(hints.Current(settings)?.Id == id, $"{map} retains {id} for auto-start");
                settings.DismissedCampaignHints |= id;
                Check.True(hints.Current(settings)?.Id != id, $"acknowledged {id} stays dismissed");
            }
            session.Waves.RestoreSaveData(new WaveSaveData
                { CurrentWaveNumber = 30, IsFinalWaveCleared = true, EndlessModeEnabled = true });
            Check.True(hints.Current(new()) is null, "no campaign hints in Endless");
        }

        var campaign = new GameSession(content, "foundry_loop", "easy", "standard");
        var tips = new CampaignHints(campaign);
        var preferences = new UserSettings();
        Check.True(tips.Current(preferences) is null, "no tip without a relevant event");
        Check.True(campaign.TryPlaceTower("needle_turret", new Vector2(195, 175)) &&
                   tips.Current(preferences)?.Id == CampaignHintId.Selling, "selected tower explains refunds");
        Check.True(campaign.TryDeployEmergencyDefense(new Vector2(65, 104)) &&
                   tips.Current(preferences)?.Id == CampaignHintId.Plates, "spent Plate explains the Forge");
        preferences.DismissedCampaignHints = CampaignHintId.Plates;
        campaign.SpawnEnemy("t1_crawler", 1, 1);
        campaign.Enemies[0].ApplyStatus(new StatusApplication { Type = StatusType.Slow, Magnitude = .25f, Duration = 1 });
        Check.True(tips.Current(preferences)?.Id == CampaignHintId.Conditions, "debuff explains pinned Intel");
        campaign.Waves.RestoreSaveData(new WaveSaveData { CurrentWaveNumber = 4 });
        Check.True(tips.Current(preferences)?.Id == CampaignHintId.Armor, "forecast takes priority a wave early");
        preferences.ShowCampaignHints = false;
        Check.True(tips.Current(preferences) is null, "Gameplay toggle hides tips");

        var fixedTowers = new GameSession(content, "foundry_loop", "easy", "no_reserves");
        Check.True(fixedTowers.TryPlaceTower("needle_turret", new Vector2(195, 175)) &&
            new CampaignHints(fixedTowers).Current(new()) is null, "Entrenched omits refund tips");
        Check.True(new CampaignHints(new(content, "foundry_loop", "easy", "sandbox_lab")).Current(new()) is null,
            "Sandbox omits campaign hints");
        Check.True(new CampaignHints(new(content, "foundry_loop", "easy", "close_quarters")).Current(new())?.Id
            == CampaignHintId.Signals, "Signal Gauntlet explains Support targeting");
        Check.True(new CampaignHints(new(content, "relay_divide", "easy", "standard")).Current(new())?.Id
            == CampaignHintId.Nodes, "Helix explains shared nodes");
        VerifyPreferences(preferences);
    }

    private static void VerifyPreferences(UserSettings preferences)
    {
        var directory = Directory.CreateTempSubdirectory("MaximalBastionHints-");
        try
        {
            var store = new UserSettingsRepository(directory.FullName);
            preferences.DismissedCampaignHints |= CampaignHintId.Armor | (CampaignHintId)(1 << 28);
            store.Save(preferences);
            var restored = store.Load();
            Check.True(!restored.ShowCampaignHints && restored.DismissedCampaignHints ==
                (CampaignHintId.Armor | CampaignHintId.Plates), "only known dismissals survive settings round trip");
            var ui = new UIManager(null!);
            ui.ConfigureSettings(restored);
            UiAction Click(Rectangle bounds) => ui.HandleSettingsInput(new InputSnapshot
                { IsMouseOverLogicalCanvas = true, MousePosition = bounds.Center.ToVector2(), LeftPressed = true });
            Click(UIManager.SettingsCategoryBounds(2));
            Check.True(Click(UIManager.ResetCampaignHintsButton) == UiAction.ApplySettings &&
                restored.ShowCampaignHints && restored.DismissedCampaignHints == CampaignHintId.None,
                "reset restores hints and clears dismissals");
            Check.True(Click(UIManager.CampaignHintsSetting) == UiAction.ApplySettings &&
                !restored.ShowCampaignHints, "hints switch can disable reminders");
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
