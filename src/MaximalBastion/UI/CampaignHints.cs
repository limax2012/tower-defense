using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Persistence;

namespace MaximalBastion.UI;

internal sealed record CampaignHint(CampaignHintId Id, string Label, string Title,
    string Fact, string Detail, string Action, string FollowUp, int Wave = 0);

/// <summary>Planning tips follow the map's actual spawn groups. A new threat takes precedence over general advice.</summary>
internal sealed class CampaignHints
{
    internal GameSession Session { get; }
    private readonly CampaignHint[] _forecasts;
    private readonly CampaignHint _plates;
    private int? _plateWave;
    private int? _conditionWave;
    private int? _sellingWave;

    internal CampaignHints(GameSession session)
    {
        Session = session;
        var brute = session.Content.Enemies["t3_brute"];
        var aegis = session.Content.Enemies["t4_aegis"];
        var regenerator = session.Content.Enemies["t5_regenerator"];
        var needle = session.Content.Towers["needle_turret"].Levels[0];
        var plate = session.Content.Tactics.EmergencyDefense;
        _plates = new(CampaignHintId.Plates, "TIP · PLATES", "Restock your traps",
            $"In combat, Plates start at {plate.PurchaseCost} credits.",
            $"Each purchase adds {plate.DirectPurchaseCostIncrease} this wave.",
            "A Plate Forge fills your reserves",
            "while a wave is in progress.");
        _forecasts =
        [
            Forecast(CampaignHintId.Armor, "BRUTES", "Pierce their armor",
                $"A Brute's {brute.Armor:0} armor cuts a basic",
                $"Needle hit from {needle.Damage:0} damage to {MathF.Max(1, needle.Damage - brute.Armor):0}.",
                "Try Piercing Rail on a Needle",
                "or add a Breaker Cannon.", group => group.EnemyId == brute.Id),
            Forecast(CampaignHintId.Shields, "AEGIS", "Aegis breach",
                $"Aegis has {aegis.Shield:0} shield over {aegis.Armor:0} armor.",
                "Armor pierce cannot skip the shield.",
                "Overlap fire to drain the shield.",
                "Use Pierce against the armor.", group => group.EnemyId == aegis.Id),
            Forecast(CampaignHintId.Regeneration, "REPAIR", "Regenerator breach",
                "Regenerators repair themselves.",
                "Health damage stops repair for 1s.",
                "Overlap firing ranges or use burn",
                "to keep them under fire.", group => group.EnemyId == regenerator.Id),
            Forecast(CampaignHintId.Boss, "BOSS", "Prepare for a boss",
                "At half health, the boss gains a",
                "fresh shield and moves faster.",
                "Focus fire with Strongest. A boss",
                "breach costs at least 10 lives.", group => group.Rank.Equals("Boss", StringComparison.OrdinalIgnoreCase)),
            Forecast(CampaignHintId.Runners, "RUNNERS", "Cover the exit",
                "Runners can slip past towers",
                "busy firing on slower groups.",
                "Try Fastest on a Frost Spire and",
                "keep a tower guarding the exit.", group => group.EnemyId == "t2_runner"),
            new(CampaignHintId.Apex, "TIP · APEX", "Unlock more power",
                "Select a fully specialized tower",
                "to buy its Apex upgrade.",
                "Each Apex tower triggers its own",
                "Protocol on a separate cooldown.", GameConstants.ApexUnlockWave)
        ];

        CampaignHint Forecast(CampaignHintId id, string label, string title, string fact, string detail,
            string action, string followUp, Predicate<WaveGroupDefinition> match)
        {
            for (var number = 1; number <= session.AuthoredWaveCount; number++)
            {
                var groups = session.Waves.GetAuthoredWave(number)!.Groups;
                if (!groups.Exists(match)) continue;
                if (id is CampaignHintId.Shields or CampaignHintId.Regeneration)
                {
                    var costs = groups.FindAll(match)
                        .Select(g => EnemyInfo.Breach(session.Content.Enemies[g.EnemyId], g.Rank).LivesLost)
                        .Distinct().Order();
                    title += $" · {string.Join("-", costs)} lives";
                }
                return new(id, $"TIP · W{number} {label}", title, fact, detail, action, followUp, number);
            }
            return new(id, label, title, fact, detail, action, followUp);
        }
    }

    private static readonly CampaignHint Conditions = new(CampaignHintId.Conditions, "TIP · DEBUFFS",
        "Read enemy effects", "Colored clouds mark debuffs.",
        "Armor Break helps all your towers.", "Click an enemy to pin its Intel",
        "and see effects and time left.");

    private static readonly CampaignHint Selling = new(CampaignHintId.Selling, "TIP · SELLING",
        "Reclaim a spot", $"Selling returns {GameConstants.SellRatio * 100:0}% of the credits",
        "spent on a tower and its upgrades.", "Select a tower or Forge to check",
        "the refund on its Sell button.");

    private static readonly CampaignHint Signals = new(CampaignHintId.Signals, "TIP · SIGNALS",
        "Target signal carriers", "Carriers can boost enemies",
        "or disrupt your towers.", "Try Support on a damage tower",
        "and keep Frost on Fastest.");

    private static readonly CampaignHint Nodes = new(CampaignHintId.Nodes, "TIP · NODES",
        "Share a Surge Node", "Hover a node to see its bonus.",
        "It can boost several towers.", "Place each tower's center inside",
        "the ring to receive the bonus.");

    internal CampaignHint? Current(UserSettings settings)
    {
        if (!settings.ShowCampaignHints || Session.IsSandbox || Session.IsEndlessMode ||
            Session.IsVictory || Session.IsDefeat) return null;

        var wave = Session.CurrentWave + (Session.Waves.IsActive ? 0 : 1);
        if (Session.TacticalSystemsEnabled && Session.Statistics.EmergencyDeployments > 0) _plateWave ??= wave;
        if (Session.SellingEnabled && (Session.SelectedTower is not null || Session.SelectedGenerator is not null))
            _sellingWave ??= wave;
        if (!_conditionWave.HasValue && Available(CampaignHintId.Conditions) &&
            Session.Enemies.Exists(enemy => enemy.StatusEffects.Active.Count > 0)) _conditionWave = wave;

        foreach (var hint in _forecasts)
        {
            var lead = hint.Id is CampaignHintId.Apex or CampaignHintId.Runners ? 0 : 1;
            if (wave >= hint.Wave - lead && wave <= hint.Wave && Available(hint.Id)) return hint;
        }

        // Keep short-lived events readable through the next planning break without queuing stale tips.
        if (Recent(_plateWave) && Available(_plates.Id)) return _plates;
        if (Recent(_conditionWave) && Available(Conditions.Id)) return Conditions;
        if (wave == 1 && Session.SupportTargetingEnabled && Available(Signals.Id)) return Signals;
        if (wave == 1 && Session.Map.Definition.PowerNodes.Count > 0 && Available(Nodes.Id)) return Nodes;
        if (Recent(_sellingWave) && Available(Selling.Id)) return Selling;
        return null;

        bool Recent(int? at) => wave >= at && wave <= at + 1;
        bool Available(CampaignHintId id) => (settings.DismissedCampaignHints & id) == 0;
    }
}
