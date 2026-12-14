using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy.UI;

/// <summary>
/// Pokémon-style turn-based Pet PvP Battle Window.
/// Renders both pets with their equipped Job weapons, HP/Shield/Ultimate bars,
/// active buffs/debuffs, floating combat text, battle log, and 2x2 skill deck.
/// </summary>
public sealed class PvpBattleWindow : Window
{
    public PvpBattleWindow() : base("PetFrenzy — PvP Battle###PetFrenzyPvpBattle", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoCollapse)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(640, 560),
            MaximumSize = new Vector2(960, 780),
        };
        Size = new Vector2(720, 620);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void PreDraw()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, SidebarTab.WindowBg);
        ImGui.PushStyleColor(ImGuiCol.TitleBg, new Vector4(0.24f, 0.04f, 0.48f, 1.00f));
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, Theme.PurpleMain);
        ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, new Vector4(0.24f, 0.04f, 0.48f, 0.92f));
    }

    public override void PostDraw()
    {
        ImGui.PopStyleColor(4);
    }

    public override void Draw()
    {
        var battle = Plugin.Pvp.ActiveBattle;
        if (battle == null)
        {
            IsOpen = false;
            return;
        }

        var pushedColors = Theme.PushTheme();
        var pushedVars = Theme.PushStyleVars();

        try
        {
            DrawTopBar(battle);
            ImGui.Spacing();
            DrawArenaStage(battle);
            ImGui.Spacing();
            DrawBattleLog(battle);
            ImGui.Spacing();
            DrawSkillDeckOrOutcome(battle);
        }
        finally
        {
            ImGui.PopStyleVar(pushedVars);
            ImGui.PopStyleColor(pushedColors);
        }
    }

    private static void DrawTopBar(PvpBattleSession b)
    {
        var modeTag = b.Mode switch
        {
            PvpMatchMode.LiveMatchmaking => L.T("LIVE MATCHMAKING", "MATCHMAKING AO VIVO"),
            PvpMatchMode.PrivateRoom => L.T("PRIVATE DUEL", "DUELO PRIVADO"),
            _ => L.T("ARENA BATTLE", "BATALHA NA ARENA"),
        };

        ImGui.TextColored(Theme.YellowMain, $"⚔ {modeTag}");
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, $"  •  {L.T("Turn", "Turno")} {b.TurnNumber}");

        if (b.Mode is PvpMatchMode.LiveMatchmaking or PvpMatchMode.PrivateRoom
            && b.Phase is PvpMatchPhase.Choosing or PvpMatchPhase.WaitingOpponent)
        {
            ImGui.SameLine();
            var timerCol = b.TurnTimerSec <= 7f ? Theme.RedDanger : Theme.CyanAccent;
            ImGui.TextColored(timerCol, $"  •  ⏱ {MathF.Ceiling(b.TurnTimerSec):0}s");
        }

        // Right-aligned Forfeit / Close button
        var btnLabel = b.Phase is PvpMatchPhase.Victory or PvpMatchPhase.Defeat or PvpMatchPhase.Draw
            ? L.T("Close", "Fechar")
            : L.T("Forfeit", "Desistir");
        var btnW = ImGui.CalcTextSize(btnLabel).X + 20f;
        ImGui.SameLine(ImGui.GetContentRegionAvail().X + ImGui.GetCursorPosX() - btnW);

        if (b.Phase is PvpMatchPhase.Victory or PvpMatchPhase.Defeat or PvpMatchPhase.Draw)
        {
            if (ImGui.SmallButton(btnLabel))
                Plugin.Pvp.CloseBattle();
        }
        else
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.55f, 0.14f, 0.22f, 1f));
            if (ImGui.SmallButton(btnLabel))
                Plugin.Pvp.ForfeitMatch();
            ImGui.PopStyleColor();
        }
    }

    private static void DrawArenaStage(PvpBattleSession b)
    {
        var availW = ImGui.GetContentRegionAvail().X;
        const float stageH = 268f;

        ImGui.BeginChild("##PvpStage", new Vector2(availW, stageH), true, ImGuiWindowFlags.NoScrollbar);
        var dl = ImGui.GetWindowDrawList();
        var winMin = ImGui.GetWindowPos();
        var winSz = ImGui.GetWindowSize();
        var timeSec = Plugin.Sim.AnimTimeSec;

        // Arena backdrop gradient + subtle battle floor ellipses
        dl.AddRectFilledMultiColor(
            winMin, winMin + winSz,
            Theme.Rgba(0.11f, 0.03f, 0.24f, 1f),
            Theme.Rgba(0.18f, 0.05f, 0.34f, 1f),
            Theme.Rgba(0.08f, 0.02f, 0.16f, 1f),
            Theme.Rgba(0.13f, 0.04f, 0.26f, 1f));

        // Subtle diagonal battle divider line
        dl.AddLine(
            new Vector2(winMin.X + 20f, winMin.Y + stageH * 0.56f),
            new Vector2(winMin.X + availW - 20f, winMin.Y + stageH * 0.44f),
            Theme.Rgba(1f, 0.90f, 0f, 0.10f), 1.5f);

        // ── ENEMY SIDE (Top-Left HUD Card, Top-Right Pet Sprite — classic Pokémon layout!) ──
        var enemyCardPos = new Vector2(winMin.X + 14f, winMin.Y + 12f);
        DrawFighterHudCard(dl, enemyCardPos, 295f, b.Enemy, isPlayer: false);

        var enemyShakeX = b.EnemyShakeSec > 0 ? MathF.Sin(timeSec * 58f) * 7f : 0f;
        var enemyLungeX = b.EnemyAttackLungeSec > 0 ? -MathF.Sin((b.EnemyAttackLungeSec / 0.25f) * MathF.PI) * 26f : 0f;
        var enemyPetMin = new Vector2(winMin.X + availW - 166f + enemyShakeX + enemyLungeX, winMin.Y + 12f);
        var enemyMood = !b.Enemy.IsAlive ? PetMood.Crying : (b.EnemyShakeSec > 0 ? PetMood.Panic : PetMood.Cheering);

        PetCanvasRenderer.DrawPetInDrawList(
            dl, enemyPetMin, b.Enemy.VisualPet, enemyMood, timeSec,
            b.EnemyShakeSec > 0 ? 0.5f : 0f, 118f,
            b.Enemy.Kit.Weapon, isWeaponDrawn: true, hovered: false, unclipFullScreen: false);

        // ── PLAYER SIDE (Bottom-Left Pet Sprite, Bottom-Right HUD Card) ──
        var playerShakeX = b.PlayerShakeSec > 0 ? MathF.Sin(timeSec * 58f) * 7f : 0f;
        var playerLungeX = b.PlayerAttackLungeSec > 0 ? MathF.Sin((b.PlayerAttackLungeSec / 0.25f) * MathF.PI) * 26f : 0f;
        var playerPetMin = new Vector2(winMin.X + 44f + playerShakeX + playerLungeX, winMin.Y + stageH - 134f);
        var playerMood = !b.Player.IsAlive ? PetMood.Crying
            : b.Phase == PvpMatchPhase.Victory ? PetMood.Celebrating
            : (b.PlayerShakeSec > 0 ? PetMood.Panic : PetMood.Cheering);

        PetCanvasRenderer.DrawPetInDrawList(
            dl, playerPetMin, b.Player.VisualPet, playerMood, timeSec,
            b.PlayerShakeSec > 0 ? 0.5f : 0f, 122f,
            b.Player.Kit.Weapon, isWeaponDrawn: true, hovered: false, unclipFullScreen: false);

        var playerCardPos = new Vector2(winMin.X + availW - 310f, winMin.Y + stageH - 118f);
        DrawFighterHudCard(dl, playerCardPos, 295f, b.Player, isPlayer: true);

        // ── ANIMATED SKILL VFX (Slash, Explosion, Beam, Heal, Shield, BuffAura, Debuff) ──
        var playerCenter = playerPetMin + new Vector2(61f, 61f);
        var enemyCenter = enemyPetMin + new Vector2(59f, 59f);
        foreach (var vfx in b.ActiveVfx)
        {
            DrawSkillVfx(dl, vfx, playerCenter, enemyCenter);
        }

        // ── FLOATING COMBAT TEXTS ──
        foreach (var ft in b.FloatingTexts)
        {
            var t = Math.Clamp(ft.AgeSec / ft.DurationSec, 0f, 1f);
            var alpha = t > 0.7f ? (1f - t) / 0.3f : 1f;
            var anchor = ft.OnEnemySide
                ? new Vector2(enemyPetMin.X + 58f + ft.OffsetX, enemyPetMin.Y + 26f - t * 34f)
                : new Vector2(playerPetMin.X + 60f + ft.OffsetX, playerPetMin.Y + 22f - t * 34f);

            var col = Theme.Rgba(ft.Color.X, ft.Color.Y, ft.Color.Z, alpha);
            dl.AddText(anchor + new Vector2(1f, 1f), Theme.Rgba(0f, 0f, 0f, 0.85f * alpha), ft.Text);
            dl.AddText(anchor, col, ft.Text);
        }

        ImGui.EndChild();
    }

    private static void DrawFighterHudCard(ImDrawListPtr dl, Vector2 pos, float width, PvpFighterState f, bool isPlayer)
    {
        const float h = 104f;
        var max = pos + new Vector2(width, h);
        var roleCol = PvpJobCatalog.RoleColor(f.Kit.Role);

        dl.AddRectFilled(pos, max, Theme.Rgba(0.06f, 0.01f, 0.14f, 0.90f), 8f);
        dl.AddRect(pos, max, Theme.ColU32(new Vector4(roleCol.X, roleCol.Y, roleCol.Z, 0.65f)), 8f, ImDrawFlags.None, 1.4f);

        // Name + Job badge
        var header = $"{f.PetName}  [{f.Kit.Abbrev}]";
        dl.AddText(new Vector2(pos.X + 10f, pos.Y + 7f), Theme.ColU32(Theme.TextWhite), header);

        var roleText = PvpJobCatalog.RoleLabel(f.Kit.Role);
        var roleW = ImGui.CalcTextSize(roleText).X;
        dl.AddText(new Vector2(max.X - roleW - 10f, pos.Y + 7f), Theme.ColU32(roleCol), roleText);

        // Title / Owner subtitle
        var sub = !string.IsNullOrWhiteSpace(f.Title)
            ? $"«{PetAchievementService.GetDisplayTitle(f.Title)}» • {f.OwnerName}"
            : f.OwnerName;
        dl.AddText(new Vector2(pos.X + 10f, pos.Y + 24f), Theme.ColU32(Theme.TextMuted), sub);

        // HP Bar + Shield overlay
        var barMin = new Vector2(pos.X + 10f, pos.Y + 44f);
        var barW = width - 20f;
        const float barH = 14f;
        var hpFrac = Math.Clamp(f.Hp / (float)Math.Max(1, f.MaxHp), 0f, 1f);
        var hpCol = hpFrac > 0.5f ? Theme.GreenAccent : (hpFrac > 0.25f ? Theme.OrangeAccent : Theme.RedDanger);

        dl.AddRectFilled(barMin, barMin + new Vector2(barW, barH), Theme.Rgba(0.18f, 0.08f, 0.28f, 1f), 4f);
        if (hpFrac > 0f)
            dl.AddRectFilled(barMin, barMin + new Vector2(barW * hpFrac, barH), Theme.ColU32(hpCol), 4f);

        if (f.Shield > 0)
        {
            var shdFrac = Math.Clamp(f.Shield / (float)Math.Max(1, f.MaxHp), 0f, 1f);
            dl.AddRectFilled(barMin, barMin + new Vector2(barW * shdFrac, 4f), Theme.ColU32(Theme.CyanAccent), 2f);
        }

        var hpText = f.Shield > 0 ? $"HP {f.Hp}/{f.MaxHp} (+{f.Shield})" : $"HP {f.Hp}/{f.MaxHp}";
        dl.AddText(new Vector2(barMin.X + 6f, barMin.Y - 1f), Theme.Rgba(0.05f, 0.02f, 0.09f, 1f), hpText);

        // Ultimate Gauge bar
        var gMin = new Vector2(pos.X + 10f, pos.Y + 63f);
        const float gH = 9f;
        var gFrac = Math.Clamp(f.Gauge / 100f, 0f, 1f);
        var gCol = f.Gauge >= 100 ? Theme.YellowMain : Theme.PurpleBright;

        dl.AddRectFilled(gMin, gMin + new Vector2(barW, gH), Theme.Rgba(0.16f, 0.07f, 0.26f, 1f), 3f);
        if (gFrac > 0f)
            dl.AddRectFilled(gMin, gMin + new Vector2(barW * gFrac, gH), Theme.ColU32(gCol), 3f);

        // Status chips row
        var chipX = pos.X + 10f;
        var chipY = pos.Y + 78f;
        void DrawChip(string txt, Vector4 col)
        {
            var tw = ImGui.CalcTextSize(txt).X + 8f;
            if (chipX + tw > max.X - 6f) return;
            dl.AddRectFilled(new Vector2(chipX, chipY), new Vector2(chipX + tw, chipY + 17f), Theme.Rgba(col.X, col.Y, col.Z, 0.25f), 4f);
            dl.AddText(new Vector2(chipX + 4f, chipY + 1f), Theme.ColU32(col), txt);
            chipX += tw + 5f;
        }

        if (f.Gauge >= 100) DrawChip("ULT READY", Theme.YellowMain);
        if (f.InvulnTurns > 0) DrawChip($"INVULN {f.InvulnTurns}t", Theme.YellowMain);
        if (f.DodgeTurns > 0) DrawChip($"EVADE {f.DodgeTurns}t", Theme.CyanAccent);
        if (f.AtkBuffTurns > 0) DrawChip($"+ATK {f.AtkBuffTurns}t", Theme.OrangeAccent);
        if (f.DefDownTurns > 0) DrawChip($"-DEF {f.DefDownTurns}t", Theme.PinkAccent);
        if (f.BleedTurns > 0) DrawChip($"BLEED {f.BleedTurns}t", Theme.RedDanger);
        if (f.StunTurns > 0) DrawChip("STUN", Theme.YellowMain);

        if (chipX == pos.X + 10f)
        {
            var stats = $"ATK {f.Kit.BaseAtk} • DEF {f.Kit.BaseDef} • SPD {f.Kit.BaseSpd}";
            dl.AddText(new Vector2(chipX, chipY + 1f), Theme.ColU32(Theme.TextMuted), stats);
        }
    }

    private static void DrawBattleLog(PvpBattleSession b)
    {
        ImGui.BeginChild("##PvpLog", new Vector2(ImGui.GetContentRegionAvail().X, 78f), true);
        var start = Math.Max(0, b.Log.Count - 5);
        for (var i = start; i < b.Log.Count; i++)
        {
            var isLatest = i == b.Log.Count - 1;
            ImGui.TextColored(isLatest ? Theme.YellowMain : Theme.TextLight, b.Log[i]);
        }
        if (ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 10f)
            ImGui.SetScrollHereY(1.0f);
        ImGui.EndChild();
    }

    private static void DrawSkillDeckOrOutcome(PvpBattleSession b)
    {
        if (b.Phase is PvpMatchPhase.Victory or PvpMatchPhase.Defeat or PvpMatchPhase.Draw)
        {
            ImGui.BeginChild("##PvpOutcome", new Vector2(ImGui.GetContentRegionAvail().X, 0f), true);
            var headline = b.Phase switch
            {
                PvpMatchPhase.Victory => L.T("★ VICTORY!!", "★ VITÓRIA!!"),
                PvpMatchPhase.Draw => L.T("DOUBLE KO — DRAW!", "NOCAUTE DUPLO — EMPATE!"),
                _ => L.T("DEFEAT...", "DERROTA..."),
            };
            var headCol = b.Phase == PvpMatchPhase.Victory ? Theme.YellowMain
                : b.Phase == PvpMatchPhase.Draw ? Theme.CyanAccent : Theme.PinkAccent;

            ImGui.TextColored(headCol, headline);
            ImGui.TextColored(Theme.GreenAccent,
                L.T($"Rewards: +{b.RewardCoins} Pet Coins  •  +{b.RewardXp} XP",
                    $"Recompensas: +{b.RewardCoins} Moedas Pet  •  +{b.RewardXp} XP"));
            ImGui.Spacing();

            if (ImGui.Button(L.T("Fight Again (Arena)", "Lutar Novamente (Arena)"), new Vector2(200f, 34f)))
                Plugin.Pvp.StartQuickTrainingBattle();

            ImGui.SameLine();
            if (ImGui.Button(L.T("Return to Lobby", "Voltar ao Lobby"), new Vector2(160f, 34f)))
                Plugin.Pvp.CloseBattle();

            ImGui.EndChild();
            return;
        }

        if (b.Phase == PvpMatchPhase.WaitingOpponent)
        {
            var dots = new string('.', 1 + ((int)(Plugin.Sim.AnimTimeSec * 2.5f) % 3));
            ImGui.BeginChild("##PvpWaiting", new Vector2(ImGui.GetContentRegionAvail().X, 0f), true, ImGuiWindowFlags.NoScrollbar);
            ImGui.TextColored(Theme.YellowMain, L.T(
                $"{b.Enemy.PetName} is choosing a move{dots}",
                $"{b.Enemy.PetName} está escolhendo uma jogada{dots}"));
            ImGui.TextColored(Theme.TextMuted, L.T(
                $"Your move locked in: {b.Player.Kit.Skills[Math.Clamp(b.SelectedSkillIndex, 0, 3)].Name}",
                $"Sua jogada travada: {b.Player.Kit.Skills[Math.Clamp(b.SelectedSkillIndex, 0, 3)].Name}"));
            ImGui.EndChild();
            return;
        }

        if (b.Phase == PvpMatchPhase.Resolving)
        {
            ImGui.BeginChild("##PvpResolving", new Vector2(ImGui.GetContentRegionAvail().X, 0f), true, ImGuiWindowFlags.NoScrollbar);
            ImGui.TextColored(Theme.CyanAccent, L.T("⚔ Exchanging blows...", "⚔ Trocando golpes..."));
            ImGui.EndChild();
            return;
        }

        // Classic 2x2 Pokémon Skill Grid!
        var availW = ImGui.GetContentRegionAvail().X;
        var cardW = (availW - 10f) * 0.5f;
        const float cardH = 64f;

        for (var i = 0; i < 4; i++)
        {
            if (i == 1 || i == 3) ImGui.SameLine();

            var sk = b.Player.Kit.Skills[i];
            var canUse = PetPvpService.CanUseSkill(b.Player, i);
            var cd = b.Player.Cooldowns[i];

            var btnCol = sk.Kind switch
            {
                PvpSkillKind.Basic => new Vector4(0.24f, 0.14f, 0.45f, 1f),
                PvpSkillKind.Signature => new Vector4(0.45f, 0.11f, 0.68f, 1f),
                PvpSkillKind.Tactical => new Vector4(0.12f, 0.36f, 0.50f, 1f),
                PvpSkillKind.Ultimate => new Vector4(0.68f, 0.46f, 0.04f, 1f),
                _ => Theme.PurpleMain,
            };

            if (!canUse) btnCol = new Vector4(0.16f, 0.12f, 0.22f, 0.75f);

            ImGui.PushStyleColor(ImGuiCol.Button, btnCol);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, canUse ? btnCol + new Vector4(0.10f, 0.10f, 0.10f, 0f) : btnCol);

            var statusTag = cd > 0
                ? $"[CD {cd}t]"
                : (sk.GaugeCost > 0 && b.Player.Gauge < sk.GaugeCost ? $"[{b.Player.Gauge}/100]" : (sk.Kind == PvpSkillKind.Ultimate ? "[ULT READY!]" : ""));

            var label = $"{sk.Name}  {statusTag}\n{L.T(sk.DescEn, sk.DescPt)}##PvpSkill{i}";

            ImGui.BeginDisabled(!canUse);
            if (ImGui.Button(label, new Vector2(cardW, cardH)))
            {
                Plugin.Pvp.SubmitSkill(i);
            }
            ImGui.EndDisabled();

            ImGui.PopStyleColor(2);
        }
    }

    private static void DrawSkillVfx(ImDrawListPtr dl, PvpVfxEvent vfx, Vector2 playerCenter, Vector2 enemyCenter)
    {
        var t = Math.Clamp(vfx.AgeSec / MathF.Max(0.05f, vfx.DurationSec), 0f, 1f);
        var alpha = t < 0.2f ? (t / 0.2f) : (1f - (t - 0.2f) / 0.8f);
        var c1 = vfx.PrimaryColor;
        var c2 = vfx.SecondaryColor;
        var target = vfx.TargetIsEnemy ? enemyCenter : playerCenter;
        var source = vfx.TargetIsEnemy ? playerCenter : enemyCenter;

        uint Col(Vector4 v, float aMul = 1f) => Theme.Rgba(v.X, v.Y, v.Z, Math.Clamp(alpha * aMul, 0f, 1f));

        switch (vfx.Kind)
        {
            case PvpVfxKind.Slash:
            {
                // Crossing glowing blade arcs + flying impact sparks
                var reach = 42f * MathF.Min(1f, t * 2.4f);
                var p1a = target + new Vector2(-reach, -reach * 0.85f);
                var p1b = target + new Vector2(reach, reach * 0.85f);
                var p2a = target + new Vector2(reach * 0.9f, -reach * 0.9f);
                var p2b = target + new Vector2(-reach * 0.9f, reach * 0.9f);

                dl.AddLine(p1a, p1b, Col(c1, 0.55f), 11f * (1f - t * 0.5f));
                dl.AddLine(p1a, p1b, Theme.Rgba(1f, 1f, 1f, alpha), 3.2f);
                if (t > 0.16f)
                {
                    dl.AddLine(p2a, p2b, Col(c2, 0.55f), 9f * (1f - t * 0.5f));
                    dl.AddLine(p2a, p2b, Theme.Rgba(1f, 1f, 1f, alpha), 2.6f);
                }

                for (var s = 0; s < 8; s++)
                {
                    var ang = (s / 8f) * MathF.PI * 2f + 0.35f;
                    var dist = 12f + t * 52f;
                    var sp = target + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * dist;
                    dl.AddCircleFilled(sp, 3.2f * (1f - t * 0.6f), Col(s % 2 == 0 ? c1 : c2));
                }
                break;
            }

            case PvpVfxKind.Explosion:
            {
                // Expanding shockwave rings + fiery core + radial embers
                var rOuter = 14f + t * 62f;
                var rInner = 8f + t * 38f;
                dl.AddCircleFilled(target, rInner, Col(c1, 0.32f), 28);
                dl.AddCircle(target, rOuter, Col(c1, 0.90f), 32, 4.5f * (1f - t * 0.6f));
                dl.AddCircle(target, rOuter * 0.72f, Col(c2, 0.75f), 28, 2.5f);

                for (var s = 0; s < 12; s++)
                {
                    var ang = (s / 12f) * MathF.PI * 2f + t * 1.4f;
                    var dist = 10f + t * 66f;
                    var pt = target + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * dist;
                    dl.AddCircleFilled(pt, 3.5f * (1f - t * 0.7f), Col(s % 2 == 0 ? c2 : c1));
                }
                break;
            }

            case PvpVfxKind.Beam:
            {
                // Energy beam from attacker to target + impact star burst
                var beamEnd = Vector2.Lerp(source, target, MathF.Min(1f, t * 3.0f));
                dl.AddLine(source, beamEnd, Col(c1, 0.45f), 14f * (1f - t * 0.4f));
                dl.AddLine(source, beamEnd, Col(c2, 0.75f), 6.5f * (1f - t * 0.3f));
                dl.AddLine(source, beamEnd, Theme.Rgba(1f, 1f, 1f, alpha), 2.5f);

                if (t > 0.25f)
                {
                    var burstR = 12f + (t - 0.25f) * 52f;
                    dl.AddCircle(target, burstR, Col(c2, 0.85f), 24, 3f);
                    dl.AddCircleFilled(target, burstR * 0.45f, Col(c1, 0.35f), 20);
                }
                break;
            }

            case PvpVfxKind.Heal:
            {
                // Rising emerald/gold rings + floating '+' crosses
                for (var r = 0; r < 3; r++)
                {
                    var rt = Math.Clamp(t * 1.3f - r * 0.2f, 0f, 1f);
                    var yOff = 24f - rt * 56f;
                    var rad = 26f + rt * 14f;
                    dl.AddCircle(target + new Vector2(0f, yOff), rad * 0.65f, Col(r % 2 == 0 ? c1 : c2, 0.65f), 24, 2.2f);
                }
                for (var p = 0; p < 6; p++)
                {
                    var px = (p - 2.5f) * 16f;
                    var py = 20f - t * 58f - (p % 2) * 12f;
                    var cPos = target + new Vector2(px, py);
                    dl.AddLine(cPos + new Vector2(-4f, 0f), cPos + new Vector2(4f, 0f), Col(c1), 2.2f);
                    dl.AddLine(cPos + new Vector2(0f, -4f), cPos + new Vector2(0f, 4f), Col(c1), 2.2f);
                }
                break;
            }

            case PvpVfxKind.Shield:
            {
                // Translucent protective hexagonal dome pulsing around pet
                var pulse = 44f + MathF.Sin(t * MathF.PI) * 8f;
                dl.AddCircleFilled(target, pulse, Col(c1, 0.22f), 6);
                dl.AddCircle(target, pulse, Col(c1, 0.92f), 6, 3.2f);
                dl.AddCircle(target, pulse * 0.82f, Col(c2, 0.60f), 6, 1.6f);
                break;
            }

            case PvpVfxKind.BuffAura:
            {
                // Ascending vertical energy pillars
                for (var p = 0; p < 6; p++)
                {
                    var xOff = (p - 2.5f) * 14f;
                    var yBot = target.Y + 36f - t * 24f;
                    var yTop = yBot - 36f - (p % 2) * 14f;
                    dl.AddLine(new Vector2(target.X + xOff, yBot), new Vector2(target.X + xOff, yTop), Col(p % 2 == 0 ? c1 : c2, 0.85f), 3.0f);
                }
                break;
            }

            case PvpVfxKind.Debuff:
            {
                // Orbiting status ring above target (Stun / Bleed / DefDown)
                var ringCenter = target + new Vector2(0f, -26f);
                for (var s = 0; s < 5; s++)
                {
                    var ang = (s / 5f) * MathF.PI * 2f + t * 5.2f;
                    var pt = ringCenter + new Vector2(MathF.Cos(ang) * 28f, MathF.Sin(ang) * 10f);
                    dl.AddCircleFilled(pt, 4.2f, Col(s % 2 == 0 ? c1 : c2));
                }
                break;
            }
        }
    }
}
