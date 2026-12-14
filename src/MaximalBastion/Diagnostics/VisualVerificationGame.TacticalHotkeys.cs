using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Multiplayer;
using MaximalBastion.Persistence;
using MaximalBastion.Rendering;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Diagnostics;

public sealed partial class VisualVerificationGame
{
    private void VerifyPlatePlacementTooltip(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "standard");
        var hud = new UIManager(font, display);
        ConfigureUi(hud, content);
        RenderPixels(hud, GameState.Playing, session);
        var plate = content.Tactics.EmergencyDefense;
        var sidebar = Pointer(1120, 112, true);
        hud.HandleGameplayInput(sidebar, session);
        session.HandleWorldInput(sidebar);
        var sidebarStatus = UIManager.PlacementStatus(session);
        Require(sidebarStatus == ("Choose a road segment", ColorPalette.Muted),
            "Plate pickup gives neutral road guidance.", assertions);
        scenes.Add(Capture("22e0-plate-sidebar-placement.png", hud, GameState.Playing, session));
        var offRoad = Pointer(500, 200);
        hud.HandleGameplayInput(offRoad, session);
        session.HandleWorldInput(offRoad);
        Require(hud.PlacementTooltipBounds is null && UIManager.PlacementStatus(session) == ("NOT ON ROAD", ColorPalette.Coral),
            "An off-road Plate reports the error on the map and leaves the sidebar clear.", assertions);
        var first = session.Map.Path.GetPosition(440);
        var besideRoad = first - new Vector2(0, 17);
        var storedSlot = VerifyTacticalSnap(hud, session, besideRoad, assertions);
        Require(storedSlot == first && UIManager.PlacementStatus(session).Text == "PLACE STORED PLATE",
            "The stocked Plate snaps to the road centerline and identifies its inventory source.", assertions);
        session.HandleWorldInput(Pointer(besideRoad.X, besideRoad.Y, true));
        Require(session.EmergencyInventory == 0 && session.EmergencyDefenses.Single().Position == storedSlot &&
                session.StartNextWave(true),
            "Clicking beside the road deploys the stored Plate at its preview.", assertions);
        session.BeginEmergencyPlacement();
        var paidSlot = VerifyTacticalSnap(hud, session, besideRoad, assertions);
        Require(Vector2.Distance(first, paidSlot) >= plate.MinimumSpacing &&
                UIManager.PlacementStatus(session).Text == $"BUY 1 PLATE FOR {plate.PurchaseCost}",
            "A paid Plate beside an occupied road slot shows the first purchase price at an available slot.", assertions);
        scenes.Add(Capture("22e1-plate-occupied-road-snap.png", hud, GameState.Playing, session));
        session.HandleWorldInput(Pointer(besideRoad.X, besideRoad.Y, true));
        Require(session.EmergencyDefenses.Count == 2 && session.EmergencyDefenses.Any(p => p.Position == paidSlot),
            "Clicking beside the occupied slot buys the Plate at its displayed location.", assertions);
        session.BeginEmergencyPlacement();
        var last = session.Map.Path.GetPosition(590);
        hud.HandleGameplayInput(Pointer(last.X, last.Y), session);
        session.HandleWorldInput(Pointer(last.X, last.Y));
        var cost = plate.PurchaseCost + plate.DirectPurchaseCostIncrease;
        Require(session.HasPlacementPreview && UIManager.PlacementStatus(session).Text == $"BUY 1 PLATE FOR {cost}",
            "The next paid placement quotes the increased price for this wave.", assertions);
        scenes.Add(Capture("22e-plate-purchase-placement.png", hud, GameState.Playing, session));

        var available = RenderPixels(hud, GameState.Playing, session);
        var credits = session.Economy.Credits;
        session.Economy.TrySpend(credits);
        session.HandleWorldInput(Pointer(last.X, last.Y));
        var unavailable = RenderPixels(hud, GameState.Playing, session);
        var blockedTip = hud.PlacementTooltipBounds;
        VerifyPlacementRim(available, unavailable, last, plate.Visual.Radius, "The held Plate", assertions);
        var offset = Pointer(last.X + 17, last.Y);
        hud.HandleGameplayInput(offset, session);
        session.HandleWorldInput(offset);
        _ = RenderPixels(hud, GameState.Playing, session);
        Require(session.HasPlacementPreview && session.PlacementFailure == PlacementFailure.NoDefenseAvailable &&
                hud.PlacementTooltipBounds is { } noFundsTip && blockedTip is { } atRoad &&
                noFundsTip.Location == atRoad.Location + new Point(17, 0),
            "An unaffordable Plate keeps its tooltip at the pointer even when a road slot is in reach.", assertions);
        scenes.Add(Capture("22e2-plate-unavailable-placement.png", hud, GameState.Playing, session));
        session.HandleWorldInput(offset with { LeftPressed = true });
        Require(session.EmergencyDefenses.Count == 2 && session.Economy.Credits == 0,
            "Clicking the unavailable Plate preview leaves the field and funds intact.", assertions);
        session.Economy.AddCredits(credits);

        session.ConfigureCoOp(2);
        var commands = new List<GameCommand>();
        var beforeCancel = session.Economy.Credits;
        var cancel = Pointer(last.X, last.Y) with { RightPressed = true };
        hud.HandleGameplayInput(cancel, session, commands.Add, 2);
        session.HandleWorldInput(cancel, commands.Add, 2);
        Require(session.TacticalPlacement == TacticalPlacementKind.None && commands.Count == 0 &&
                session.EmergencyDefenses.Count == 2 && session.Economy.Credits == beforeCancel,
            "Right-click releases a paid Plate in co-op without issuing a purchase or changing the field.", assertions);

        var sandbox = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        sandbox.BeginEmergencyPlacement();
        hud.HandleGameplayInput(Pointer(first.X, first.Y), sandbox);
        sandbox.HandleWorldInput(Pointer(first.X, first.Y));
        var sandboxPixels = RenderPixels(hud, GameState.Playing, sandbox);
        Require(UIManager.PlacementStatus(sandbox).Text == "PLACE PLATE" && hud.PlacementTooltipBounds is { } tip &&
                CountColorPixels(sandboxPixels, tip, ColorPalette.Green) > 20,
            "The Sandbox cursor offers a free Plate on a valid road position.", assertions);
    }

    private static void VerifyPlacementRim(Color[] valid, Color[] blocked, Vector2 position, int radius,
        string subject, ICollection<string> assertions)
    {
        const int scale = GameConstants.RenderScale;
        var center = position * scale;
        var outerRadius = (radius + 8) * scale;
        var innerRadius = radius * .8f * scale;
        var quadrantCounts = new int[4];
        for (var y = (int)center.Y - outerRadius; y <= (int)center.Y + outerRadius; y++)
        for (var x = (int)center.X - outerRadius; x <= (int)center.X + outerRadius; x++)
        {
            var delta = new Vector2(x + .5f, y + .5f) - center;
            var distanceSquared = delta.LengthSquared();
            if (distanceSquared < innerRadius * innerRadius || distanceSquared > outerRadius * outerRadius) continue;
            var index = y * GameConstants.RenderWidth + x;
            if (blocked[index].R - valid[index].R < 65 || valid[index].G - blocked[index].G < 42) continue;
            var quadrant = (delta.Y >= 0 ? 2 : 0) + (delta.X >= 0 ? 1 : 0);
            quadrantCounts[quadrant]++;
        }
        Require(quadrantCounts.All(count => count >= radius * scale),
            $"{subject} shows a contrasting red/green rim around all four quarters of its model ({string.Join(", ", quadrantCounts)} pixels).",
            assertions);
    }

    private Vector2 VerifyTacticalSnap(UIManager hud, GameSession session, Vector2 cursor, ICollection<string> assertions)
    {
        var near = Pointer(cursor.X, cursor.Y);
        hud.HandleGameplayInput(near, session);
        session.HandleWorldInput(near);
        var position = session.PlacementPreviewPosition;
        var kind = session.TacticalPlacement;
        Require(session.HasPlacementPreview && session.PlacementFailure == PlacementFailure.None && position != cursor,
            $"{kind} resolves a legal placement away from the pointer.", assertions);
        var direct = Pointer(position.X, position.Y);
        hud.HandleGameplayInput(direct, session);
        session.HandleWorldInput(direct);
        var atSlot = RenderPixels(hud, GameState.Playing, session);
        var tip = hud.PlacementTooltipBounds;
        hud.HandleGameplayInput(near, session);
        session.HandleWorldInput(near);
        var snapped = RenderPixels(hud, GameState.Playing, session);
        var model = new Rectangle((int)position.X - 16, (int)position.Y - 20, 32, 38);
        Require(tip.HasValue && hud.PlacementTooltipBounds == tip && CountChangedPixels(atSlot, snapped, model) == 0,
            $"{kind} hardware and tooltip occupy the same pixels as direct placement at the resolved spot.", assertions);
        return position;
    }

    private void VerifyTacticalHotkeys(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "standard");
        session.Economy.AddCredits(500);
        Require(session.TryPlaceTower("needle_turret", new Vector2(190, 175)) &&
                session.TryToggleAutoProtocol(session.SelectedTower!.Id),
            "The tactical controls have an armed tower.", assertions);
        session.HandleInspectionInput(Pointer(0, 0) with { RightPressed = true });

        var hud = new UIManager(font, display);
        ConfigureUi(hud, content);
        hud.ConfigureSettings(new UserSettings { ShowHotkeyBadges = false });
        var withoutBadges = RenderPixels(hud, GameState.Playing, session);
        hud.ConfigureSettings(new UserSettings { ShowHotkeyBadges = true });
        var withBadges = RenderPixels(hud, GameState.Playing, session);
        scenes.Add(Capture("22d-tactical-hotkeys.png", hud, GameState.Playing, session));

        foreach (var (key, button) in new[]
        {
            ("Q", new Rectangle(972, 98, 296, 28)), ("G", new Rectangle(972, 132, 296, 28)),
            ("E", hud.ProtocolButtonBounds), ("A", hud.AutoProtocolButtonBounds)
        })
        {
            var badgeRows = Enumerable.Range(button.Top, button.Height)
                .Where(y => CountChangedPixels(withoutBadges, withBadges,
                    new Rectangle(button.Right - 16, y, 16, 1)) > 0)
                .ToArray();
            Require(badgeRows.Length > 0 &&
                    Math.Abs((badgeRows[0] - button.Top) - (button.Bottom - 1 - badgeRows[^1])) <= 1,
                $"The {key} keycap has equal clearance above and below in its tactical button.", assertions);
        }
    }
}
