using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy.UI;

public sealed partial class DashboardWindow
{
    private string pvpJoinRoomInput = string.Empty;
    private int selectedAchCategory = -1; // -1 = All

    private const ImGuiWindowFlags CardFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;

    // ════════════════════════════════════════════════════════════════════════
    //  TAB: PVP ARENA (MATCHMAKING + PRIVATE ROOM + INSTANT ARENA)
    // ════════════════════════════════════════════════════════════════════════

    private void DrawPvpArenaTab()
    {
        var pet = Plugin.Config.Pet;
        var pvp = Plugin.Pvp;
        var kit = pvp.GetCurrentPlayerJobKit();
        var roleCol = PvpJobCatalog.RoleColor(kit.Role);

        ImGui.BeginChild("##PvpLobbyScroll", new Vector2(0, 0), false);

        if (!pet.IsHatched)
        {
            ImGui.TextColored(Theme.YellowMain, L.T(
                "Hatch your companion egg first to enter the Pet PvP Arena!",
                "Choque o ovo do seu pet primeiro para entrar na Arena PvP!"));
            ImGui.EndChild();
            return;
        }

        // Leave 6px right margin so equal left/right edges never kiss the outer scrollbar
        var fullW = MathF.Max(320f, ImGui.GetContentRegionAvail().X - 6f);
        const float colGap = 12f;

        // Active battle banner if minimized/closed
        if (pvp.ActiveBattle != null)
        {
            ImGui.PushStyleColor(ImGuiCol.ChildBg, new Vector4(0.28f, 0.08f, 0.48f, 0.95f));
            ImGui.BeginChild("##PvpActiveBanner", new Vector2(fullW, 46f), true, CardFlags);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.YellowMain, L.T("⚔ You have an active Pet PvP battle!", "⚔ Você tem uma batalha de Pet PvP em andamento!"));
            var openTxt = L.T("Open Battle Window", "Abrir Batalha");
            var openW = 140f;
            ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - openW);
            if (ImGui.Button(openTxt, new Vector2(openW, 26f)))
                pvp.BattleWindowOpen = true;
            ImGui.EndChild();
            ImGui.PopStyleColor();
            ImGui.Dummy(new Vector2(0f, 8f));
        }

        // ── TOP ROW: Equal 50/50 Split — Left: Fighter & Job Kit | Right: Live Matchmaking & Private Room ──
        var leftW = MathF.Floor((fullW - colGap) * 0.50f);
        var rightW = fullW - colGap - leftW;
        const float topRowH = 318f;

        ImGui.BeginChild("##PvpFighterCard", new Vector2(leftW, topRowH), true, CardFlags);
        ImGui.TextColored(Theme.YellowMain, L.T("YOUR FIGHTER", "SEU LUTADOR"));
        ImGui.SameLine();
        ImGui.TextColored(roleCol, $"•  {kit.Abbrev} ({PvpJobCatalog.RoleLabel(kit.Role)})");
        ImGui.Separator();
        ImGui.Dummy(new Vector2(0f, 4f));

        // Pet portrait + identity
        PetCanvasRenderer.DrawPetCanvas("##PvpMyPetPreview", pet, PetMood.Cheering, Plugin.Sim.AnimTimeSec, 0f, 76f, interactive: false, kit.Weapon, isWeaponDrawn: true);
        ImGui.SameLine(0f, 12f);
        ImGui.BeginGroup();
        ImGui.TextColored(Theme.TextWhite, pet.Name);
        if (!string.IsNullOrWhiteSpace(pet.EquippedTitle))
            ImGui.TextColored(Theme.YellowMain, $"«{PetAchievementService.GetDisplayTitle(pet.EquippedTitle)}»");
        ImGui.TextColored(Theme.GreenAccent, L.T(
            $"Record: {pet.PetPvpWins}W - {pet.PetPvpLosses}L  •  Streak: {pet.PetPvpWinStreak}",
            $"Placar: {pet.PetPvpWins}V - {pet.PetPvpLosses}D  •  Seq.: {pet.PetPvpWinStreak}"));
        ImGui.TextColored(Theme.TextMuted, L.T("Change job in-game to swap kit.", "Troque de Job no jogo para mudar o kit."));
        ImGui.EndGroup();

        ImGui.Dummy(new Vector2(0f, 6f));

        // 4 Clean RPG Stat Tiles (HP / ATK / DEF / SPD)
        var innerLeftW = ImGui.GetContentRegionAvail().X;
        var tileW = (innerLeftW - 18f) * 0.25f;
        DrawMiniStatTile("HP", kit.BaseHp.ToString(), Theme.GreenAccent, tileW);
        ImGui.SameLine(0f, 6f);
        DrawMiniStatTile("ATK", kit.BaseAtk.ToString(), Theme.RedDanger, tileW);
        ImGui.SameLine(0f, 6f);
        DrawMiniStatTile("DEF", kit.BaseDef.ToString(), Theme.CyanAccent, tileW);
        ImGui.SameLine(0f, 6f);
        DrawMiniStatTile("SPD", kit.BaseSpd.ToString(), Theme.YellowMain, tileW);

        ImGui.Dummy(new Vector2(0f, 6f));
        ImGui.TextColored(Theme.TextMuted, L.T("2×2 Skill Deck (hover for info):", "Skills 2×2 (passe o mouse):"));
        ImGui.Dummy(new Vector2(0f, 2f));

        // Clean 2x2 skill preview chips
        var chipW = (innerLeftW - 8f) * 0.5f;
        for (var i = 0; i < kit.Skills.Length; i++)
        {
            if (i == 1 || i == 3) ImGui.SameLine(0f, 8f);
            var sk = kit.Skills[i];
            var tag = sk.Kind switch
            {
                PvpSkillKind.Basic => "Basic",
                PvpSkillKind.Signature => $"CD {sk.Cooldown}t",
                PvpSkillKind.Tactical => $"CD {sk.Cooldown}t",
                PvpSkillKind.Ultimate => "ULT",
                _ => "",
            };
            var bg = sk.Kind switch
            {
                PvpSkillKind.Ultimate => new Vector4(0.45f, 0.30f, 0.04f, 0.92f),
                PvpSkillKind.Tactical => new Vector4(0.10f, 0.28f, 0.42f, 0.92f),
                PvpSkillKind.Signature => new Vector4(0.34f, 0.10f, 0.54f, 0.92f),
                _ => new Vector4(0.19f, 0.10f, 0.34f, 0.92f),
            };
            ImGui.PushStyleColor(ImGuiCol.Button, bg);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, bg + new Vector4(0.08f, 0.08f, 0.08f, 0f));
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, bg);
            ImGui.Button($"{sk.Name} [{tag}]##SkPrev{i}", new Vector2(chipW, 28f));
            ImGui.PopStyleColor(3);
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.PushTextWrapPos(ImGui.GetFontSize() * 19f);
                ImGui.TextColored(Theme.YellowMain, $"{sk.Name}  [{tag}]");
                if (sk.Power > 0)
                    ImGui.TextColored(Theme.CyanAccent, L.T($"Power: {sk.Power}  •  +{sk.GaugeGain} Gauge", $"Poder: {sk.Power}  •  +{sk.GaugeGain} Gauge"));
                else if (sk.GaugeCost > 0)
                    ImGui.TextColored(Theme.OrangeAccent, L.T($"Cost: {sk.GaugeCost} Gauge", $"Custo: {sk.GaugeCost} Gauge"));
                ImGui.TextWrapped(L.T(sk.DescEn, sk.DescPt));
                ImGui.PopTextWrapPos();
                ImGui.EndTooltip();
            }
        }
        ImGui.EndChild();

        ImGui.SameLine(0f, colGap);

        // ── RIGHT COLUMN: Live Matchmaking Queue + Private Room ──
        ImGui.BeginChild("##PvpMatchmakingCard", new Vector2(rightW, topRowH), true, CardFlags);
        ImGui.TextColored(Theme.YellowMain, L.T("LIVE MATCHMAKING", "MATCHMAKING AO VIVO"));
        ImGui.Separator();
        ImGui.Dummy(new Vector2(0f, 4f));

        // 3 Aligned Queue Metric Tiles
        var innerRightW = ImGui.GetContentRegionAvail().X;
        var qTileW = (innerRightW - 12f) / 3f;
        var srvCol = pvp.ServerOnline ? Theme.GreenAccent : Theme.OrangeAccent;
        DrawMiniStatTile(L.T("SERVER", "SERVIDOR"), pvp.ServerOnline ? "Online" : "Local", srvCol, qTileW);
        ImGui.SameLine(0f, 6f);
        DrawMiniStatTile(L.T("SEARCHING", "BUSCANDO"), pvp.SearchingCount.ToString(), Theme.CyanAccent, qTileW);
        ImGui.SameLine(0f, 6f);
        DrawMiniStatTile(L.T("EST. WAIT", "EST. FILA"), pvp.GetFormattedEstimatedWait(), Theme.YellowMain, qTileW);

        ImGui.Dummy(new Vector2(0f, 8f));

        if (pvp.IsInQueue)
        {
            var mins = (int)(pvp.QueueElapsedSec / 60f);
            var secs = (int)(pvp.QueueElapsedSec % 60f);
            ImGui.TextColored(Theme.YellowMain, L.T(
                $"Searching...  {mins:00}:{secs:00}  (Est. {pvp.GetFormattedEstimatedWait()})",
                $"Procurando...  {mins:00}:{secs:00}  (Est. {pvp.GetFormattedEstimatedWait()})"));
            ImGui.Dummy(new Vector2(0f, 4f));

            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.62f, 0.14f, 0.22f, 1f));
            if (ImGui.Button(L.T("Cancel Queue", "Cancelar Fila"), new Vector2(innerRightW, 34f)))
                pvp.LeaveQueue();
            ImGui.PopStyleColor();
        }
        else
        {
            var halfBtnW = (innerRightW - 8f) * 0.5f;
            ImGui.BeginDisabled(pvp.ActiveBattle != null);
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.14f, 0.55f, 0.34f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.18f, 0.65f, 0.41f, 1f));
            if (ImGui.Button(L.T("Find Live Match", "Buscar Partida"), new Vector2(halfBtnW, 34f)))
                pvp.JoinQueue();
            ImGui.PopStyleColor(2);

            ImGui.SameLine(0f, 8f);
            if (ImGui.Button(L.T("Quick Arena Fight", "Luta Rápida"), new Vector2(halfBtnW, 34f)))
                pvp.StartQuickTrainingBattle();
            ImGui.EndDisabled();
        }

        if (!string.IsNullOrEmpty(pvp.StatusBanner))
        {
            ImGui.Dummy(new Vector2(0f, 4f));
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextMuted);
            ImGui.TextWrapped(pvp.StatusBanner);
            ImGui.PopStyleColor();
        }

        ImGui.Dummy(new Vector2(0f, 8f));
        ImGui.Separator();
        ImGui.Dummy(new Vector2(0f, 6f));
        ImGui.TextColored(Theme.YellowMain, L.T("PRIVATE FRIEND DUEL", "DUELO PRIVADO (CÓDIGO)"));
        ImGui.Dummy(new Vector2(0f, 4f));

        if (pvp.IsWaitingInRoom)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.CyanAccent, L.T($"Room: {pvp.ActiveRoomCode}", $"Sala: {pvp.ActiveRoomCode}"));
            ImGui.SameLine();
            if (ImGui.SmallButton(L.T("Copy", "Copiar")))
                ImGui.SetClipboardText(pvp.ActiveRoomCode);
            ImGui.SameLine();
            if (ImGui.SmallButton(L.T("Cancel", "Cancelar")))
                pvp.CancelPrivateRoom();
        }
        else
        {
            ImGui.BeginDisabled(pvp.ActiveBattle != null);
            const float createW = 104f;
            const float joinW = 84f;
            var inputW = MathF.Max(80f, innerRightW - createW - joinW - 12f);

            if (ImGui.Button(L.T("Create Room", "Criar Sala"), new Vector2(createW, 28f)))
                pvp.CreatePrivateRoom();

            ImGui.SameLine(0f, 6f);
            ImGui.SetNextItemWidth(inputW);
            ImGui.InputTextWithHint("##RoomCodeIn", "PET-1234", ref pvpJoinRoomInput, 16);
            ImGui.SameLine(0f, 6f);
            if (ImGui.Button(L.T("Join", "Entrar"), new Vector2(joinW, 28f)))
                pvp.JoinPrivateRoom(pvpJoinRoomInput);
            ImGui.EndDisabled();
        }

        ImGui.EndChild();

        ImGui.Dummy(new Vector2(0f, 12f));

        // ── BOTTOM SECTION: Instant Arena Challengers (Equal-edge 3-column grid) ──
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.YellowMain, L.T("ARENA CHALLENGERS", "DESAFIANTES DA ARENA"));
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, L.T("•  Instant turn-based battles", "•  Batalhas por turnos instantâneas"));
        var refTxt = L.T("Refresh", "Atualizar");
        var refW = 84f;
        ImGui.SameLine(fullW - refW);
        if (ImGui.Button(refTxt, new Vector2(refW, 24f)))
            _ = pvp.RefreshArenaOpponentsAsync();

        ImGui.Dummy(new Vector2(0f, 6f));

        var opponents = pvp.ArenaOpponents;
        var cols = fullW >= 680f ? 3 : 2;
        var cardW = MathF.Floor((fullW - (cols - 1) * colGap) / cols);

        for (var i = 0; i < opponents.Count; i++)
        {
            if (i % cols != 0) ImGui.SameLine(0f, colGap);
            var opp = opponents[i];
            var oppKit = PvpJobCatalog.Resolve(opp.JobAbbrev);
            var oppRoleCol = PvpJobCatalog.RoleColor(oppKit.Role);

            ImGui.BeginChild($"##ArenaOpp{i}", new Vector2(cardW, 100f), true, CardFlags);

            // Row 1: Pet name + right-aligned Role pill
            ImGui.TextColored(Theme.TextWhite, $"{opp.PetName}  [{oppKit.Abbrev}]");
            var roleTxt = PvpJobCatalog.RoleLabel(oppKit.Role);
            var roleW = ImGui.CalcTextSize(roleTxt).X;
            ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - roleW);
            ImGui.TextColored(oppRoleCol, roleTxt);

            // Row 2: Subtitle
            var subLine = opp.IsRealPlayerSnapshot
                ? $"{opp.OwnerName} • Lv.{opp.Level} • {opp.Wins}W"
                : $"Lv.{opp.Level} • {opp.Wins}W • {L.T("Arena Challenger", "Desafiante")}";
            ImGui.TextColored(Theme.TextMuted, subLine);

            ImGui.Dummy(new Vector2(0f, 6f));
            ImGui.BeginDisabled(pvp.ActiveBattle != null);
            if (ImGui.Button(L.T($"Challenge##Btn{i}", $"Desafiar##Btn{i}"), new Vector2(-1f, 28f)))
                pvp.StartArenaBattle(opp);
            ImGui.EndDisabled();

            ImGui.EndChild();
        }

        ImGui.EndChild();
    }

    // ════════════════════════════════════════════════════════════════════════
    //  TAB: ACHIEVEMENTS & EQUIPABLE TITLES (2-COLUMN CLEAN GRID)
    // ════════════════════════════════════════════════════════════════════════

    private void DrawAchievementsTab()
    {
        var pet = Plugin.Config.Pet;
        pet.EnsureCollections();

        var total = AchievementCatalog.All.Count;
        var unlocked = AchievementCatalog.All.Count(a => pet.UnlockedAchievements.Contains(a.Id));
        var totalTitles = AchievementCatalog.All.Count(a => !string.IsNullOrWhiteSpace(a.RewardTitleEn));
        var unlockedTitles = pet.UnlockedTitles.Count;
        var pct = total > 0 ? unlocked / (float)total : 0f;

        ImGui.BeginChild("##AchievementsScroll", new Vector2(0, 0), false);
        var fullW = MathF.Max(320f, ImGui.GetContentRegionAvail().X - 6f);

        // Top summary card with clean alignment
        ImGui.BeginChild("##AchSummary", new Vector2(fullW, 82f), true, CardFlags);
        var sumInnerW = ImGui.GetContentRegionAvail().X;

        ImGui.TextColored(Theme.YellowMain, L.T(
            $"★ {unlocked} / {total} Achievements ({pct * 100f:0}%)",
            $"★ {unlocked} / {total} Conquistas ({pct * 100f:0}%)"));
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, L.T(
            $"   •   Titles Unlocked: {unlockedTitles}/{totalTitles}",
            $"   •   Títulos Desbloqueados: {unlockedTitles}/{totalTitles}"));

        ImGui.Dummy(new Vector2(0f, 6f));

        // Left: sleek progress bar | Right: Equipped Title selector
        var comboW = 210f;
        var titleLbl = L.T("Equipped Title:", "Título Equipado:");
        var titleLblW = ImGui.CalcTextSize(titleLbl).X + 10f;
        var barW = MathF.Max(140f, sumInnerW - comboW - titleLblW - 18f);

        DrawSleekProgressBar(pct, barW, 14f, Theme.YellowMain);

        ImGui.SameLine(0f, 14f);
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, titleLbl);
        ImGui.SameLine(0f, 6f);

        var currentTitleLabel = string.IsNullOrWhiteSpace(pet.EquippedTitle)
            ? L.T("(None)", "(Nenhum)")
            : PetAchievementService.GetDisplayTitle(pet.EquippedTitle);

        ImGui.SetNextItemWidth(comboW);
        if (ImGui.BeginCombo("##TitleCombo", currentTitleLabel))
        {
            if (ImGui.Selectable(L.T("(None)", "(Nenhum)"), string.IsNullOrWhiteSpace(pet.EquippedTitle)))
            {
                pet.EquippedTitle = string.Empty;
                Plugin.Config.Save();
            }

            foreach (var titleKey in pet.UnlockedTitles.OrderBy(t => t))
            {
                var display = PetAchievementService.GetDisplayTitle(titleKey);
                var sel = string.Equals(pet.EquippedTitle, titleKey, StringComparison.OrdinalIgnoreCase);
                if (ImGui.Selectable(display, sel))
                {
                    pet.EquippedTitle = titleKey;
                    Plugin.Config.Save();
                }
            }
            ImGui.EndCombo();
        }
        ImGui.EndChild();

        ImGui.Dummy(new Vector2(0f, 8f));

        // Category filter pills
        void DrawCatBtn(string label, int catVal)
        {
            var active = selectedAchCategory == catVal;
            ImGui.PushStyleColor(ImGuiCol.Button, active ? Theme.PurpleMain : Theme.BgSurface);
            ImGui.PushStyleColor(ImGuiCol.Text, active ? Theme.YellowMain : Theme.TextLight);
            if (ImGui.Button(label, new Vector2(0f, 26f))) selectedAchCategory = catVal;
            ImGui.PopStyleColor(2);
            ImGui.SameLine(0f, 6f);
        }

        DrawCatBtn(L.T("All", "Todas"), -1);
        DrawCatBtn(L.T("Pet & Care", "Pet & Cuidado"), (int)AchievementCategory.PetCare);
        DrawCatBtn(L.T("In-Game FFXIV", "No Jogo FFXIV"), (int)AchievementCategory.InGame);
        DrawCatBtn(L.T("Ultimates (7)", "Ultimates (7)"), (int)AchievementCategory.Ultimate);
        DrawCatBtn(L.T("Mini-Boss", "Mini-Boss"), (int)AchievementCategory.MiniBoss);
        DrawCatBtn(L.T("Pet PvP", "Pet PvP"), (int)AchievementCategory.PvP);
        ImGui.NewLine();
        ImGui.Dummy(new Vector2(0f, 6f));

        // 2-Column Achievement Card Grid (equal left/right edges, zero scrollbars)
        const float gap = 10f;
        var cols = fullW >= 620f ? 2 : 1;
        var cardW = MathF.Floor((fullW - (cols - 1) * gap) / cols);

        var filtered = AchievementCatalog.All
            .Where(a => selectedAchCategory < 0 || (int)a.Category == selectedAchCategory)
            .OrderByDescending(a => pet.UnlockedAchievements.Contains(a.Id))
            .ToList();

        for (var i = 0; i < filtered.Count; i++)
        {
            if (i % cols != 0) ImGui.SameLine(0f, gap);

            var ach = filtered[i];
            var isDone = pet.UnlockedAchievements.Contains(ach.Id);
            var prog = Math.Min(ach.Target, ach.Progress(pet));
            var frac = ach.Target > 0 ? Math.Clamp(prog / (float)ach.Target, 0f, 1f) : 0f;
            var hasTitleReward = !string.IsNullOrWhiteSpace(ach.RewardTitleEn);

            if (isDone)
                ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(1f, 0.90f, 0f, 0.55f));

            ImGui.BeginChild($"##AchCard_{ach.Id}", new Vector2(cardW, 114f), true, CardFlags);

            // Row 1: Title + right-aligned reward coins/xp
            var statusIcon = isDone ? "★" : "○";
            ImGui.TextColored(isDone ? Theme.YellowMain : Theme.TextWhite, $"{statusIcon} {L.T(ach.NameEn, ach.NamePt)}");

            var rewardMini = $"+{ach.RewardCoins}{(L.IsPt ? "m" : "c")}  +{ach.RewardXp} XP";
            var rwW = ImGui.CalcTextSize(rewardMini).X;
            ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - rwW);
            ImGui.TextColored(Theme.GreenAccent, rewardMini);

            // Row 2: Description
            ImGui.TextColored(Theme.TextMuted, L.T(ach.DescEn, ach.DescPt));

            // Row 3: Optional Title + Cosmetic Gear reward line (uniform height)
            var gearLabel = AchievementCatalog.GetCosmeticRewardLabel(ach, L.IsPt);
            var hasGear = !string.IsNullOrEmpty(gearLabel);
            if (hasTitleReward && hasGear)
            {
                ImGui.TextColored(Theme.YellowMain, L.T($"«{ach.RewardTitleEn}»", $"«{ach.RewardTitlePt}»"));
                ImGui.SameLine(0f, 8f);
                ImGui.TextColored(Theme.CyanAccent, $"•  + {gearLabel}");
            }
            else if (hasTitleReward)
            {
                ImGui.TextColored(Theme.YellowMain, L.T($"Title: «{ach.RewardTitleEn}»", $"Título: «{ach.RewardTitlePt}»"));
            }
            else if (hasGear)
            {
                ImGui.TextColored(Theme.CyanAccent, L.T($"Reward Gear: {gearLabel}", $"Recompensa: {gearLabel}"));
            }
            else
            {
                ImGui.Dummy(new Vector2(0f, ImGui.GetTextLineHeight()));
            }

            ImGui.Dummy(new Vector2(0f, 2f));

            // Row 4: Sleek Progress bar + counter + optional Equip button (all vertically centered on 24px row)
            var cInnerW = ImGui.GetContentRegionAvail().X;
            var showEquip = isDone && hasTitleReward;
            var counterTxt = $"{prog}/{ach.Target}";
            var counterW = ImGui.CalcTextSize(counterTxt).X + 8f;
            var equipW = showEquip ? 86f : 0f;
            var pBarW = MathF.Max(80f, cInnerW - counterW - equipW - (showEquip ? 12f : 4f));

            DrawSleekProgressBar(frac, pBarW, 10f, isDone ? Theme.YellowMain : Theme.PurpleBright, rowHeight: 24f);
            ImGui.SameLine(0f, 6f);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(isDone ? Theme.YellowMain : Theme.TextLight, counterTxt);

            if (showEquip)
            {
                var equipped = string.Equals(pet.EquippedTitle, ach.RewardTitleEn, StringComparison.OrdinalIgnoreCase);
                var btnText = equipped ? L.T("Equipped", "Equipado") : L.T("Equip", "Equipar");
                ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - equipW);
                ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8f, 3f));
                ImGui.BeginDisabled(equipped);
                if (ImGui.Button($"{btnText}##Eq_{ach.Id}", new Vector2(equipW, 24f)))
                {
                    pet.EquippedTitle = ach.RewardTitleEn;
                    Plugin.Config.Save();
                }
                ImGui.EndDisabled();
                ImGui.PopStyleVar();
            }

            ImGui.EndChild();
            if (isDone) ImGui.PopStyleColor();
        }

        ImGui.EndChild();
    }

    // ── Shared Sleek Micro-Components (Equal-Edge Rhythm) ──

    private static void DrawMiniStatTile(string label, string value, Vector4 accent, float width)
    {
        var origin = ImGui.GetCursorScreenPos();
        const float h = 42f;
        var end = origin + new Vector2(width, h);
        var dl = ImGui.GetWindowDrawList();

        dl.AddRectFilled(origin, end, Theme.ColU32(Theme.BgSurface), 6f);
        dl.AddRect(origin, end, Theme.Rgba(accent.X, accent.Y, accent.Z, 0.30f), 6f, ImDrawFlags.None, 1f);

        var lblW = ImGui.CalcTextSize(label).X;
        var valW = ImGui.CalcTextSize(value).X;
        dl.AddText(new Vector2(origin.X + (width - lblW) * 0.5f, origin.Y + 4f), Theme.ColU32(Theme.TextMuted), label);
        dl.AddText(new Vector2(origin.X + (width - valW) * 0.5f, origin.Y + 21f), Theme.ColU32(accent), value);

        ImGui.Dummy(new Vector2(width, h));
    }

    private static void DrawSleekProgressBar(float fraction, float width, float height, Vector4 fillColor, float rowHeight = 0f)
    {
        var origin = ImGui.GetCursorScreenPos();
        var totalH = MathF.Max(height + 6f, rowHeight);
        var barY = origin.Y + (totalH - height) * 0.5f;
        var barMin = new Vector2(origin.X, barY);
        var barMax = barMin + new Vector2(width, height);
        var dl = ImGui.GetWindowDrawList();
        var radius = height * 0.5f;

        dl.AddRectFilled(barMin, barMax, Theme.ColU32(Theme.BgSurface), radius);
        var clamped = Math.Clamp(fraction, 0f, 1f);
        if (clamped > 0.001f)
        {
            var fillW = MathF.Max(height, width * clamped);
            dl.AddRectFilled(barMin, new Vector2(barMin.X + fillW, barMax.Y), Theme.ColU32(fillColor), radius);
        }

        ImGui.Dummy(new Vector2(width, totalH));
    }
}
