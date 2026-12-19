using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy.UI;

public sealed partial class DashboardWindow : Window
{
    private enum NavTab
    {
        MyPet,
        Wardrobe,
        Shop,
        Nursery,
        PvpArena,
        SocialBoss,
        Achievements,
        RewardsLog,
        Settings,
        About,
        CreatorDev,
    }

    private NavTab activeTab = NavTab.MyPet;

    // Adopt tab form
    private int selectedAdoptSpecies;
    private string adoptNameInput = "Carby";
    private bool adoptKeepLevel = true;

    // Wardrobe & Shop live preview state
    private bool wardrobeCombatPose;
    private bool shopCombatPose;
    private PetAccessory? shopPreviewHat;
    private PetOutfit? shopPreviewOutfit;
    private WeaponSkin? shopPreviewWeaponSkin;

    public DashboardWindow() : base("PetFrenzy — Eorzea Tamagotchi###PetFrenzyDashboard", ImGuiWindowFlags.NoScrollbar)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(780, 520),
            MaximumSize = new Vector2(1600, 1100),
        };
        Size = new Vector2(1060, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void PreDraw()
    {
        Flags = Plugin.Tutorial.IsActive
            ? (ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoBringToFrontOnFocus)
            : ImGuiWindowFlags.NoScrollbar;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, SidebarTab.WindowBg);
        ImGui.PushStyleColor(ImGuiCol.TitleBg, new Vector4(0.24f, 0.04f, 0.48f, 1.00f));
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, Theme.PurpleMain);
        ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, new Vector4(0.24f, 0.04f, 0.48f, 0.92f));
    }

    public override void PostDraw()
    {
        ImGui.PopStyleColor(4);
        ImGui.PopStyleVar(1);
    }

    public override void Draw()
    {
        var pushedColors = Theme.PushTheme();
        var pushedVars = Theme.PushStyleVars();

        try
        {
            Plugin.Config.Pet.EnsureCollections();

            // Auto-launch Milly's interactive spotlight tutorial on first-ever open!
            if (!Plugin.Config.TutorialCompleted && !Plugin.Tutorial.IsActive)
            {
                Plugin.Tutorial.Start();
            }

            // Honor tutorial forced-tab requests cleanly
            CheckTutorialTabRedirect("tab_mypet", NavTab.MyPet);
            CheckTutorialTabRedirect("tab_wardrobe", NavTab.Wardrobe);
            CheckTutorialTabRedirect("tab_shop", NavTab.Shop);
            CheckTutorialTabRedirect("tab_rewards", NavTab.RewardsLog);
            CheckTutorialTabRedirect("tab_nursery", NavTab.Nursery);
            CheckTutorialTabRedirect("tab_pvp", NavTab.PvpArena);
            CheckTutorialTabRedirect("tab_social", NavTab.SocialBoss);
            CheckTutorialTabRedirect("tab_achievements", NavTab.Achievements);
            CheckTutorialTabRedirect("tab_settings", NavTab.Settings);
            CheckTutorialTabRedirect("tab_about", NavTab.About);

            var scale = ImGuiHelpers.GlobalScale;
            var avail = ImGui.GetContentRegionAvail();
            var topBarH = 46f * scale;

            // 1. TOP BRAND BAR
            DrawTopBar(avail.X, topBarH);

            var bodyH = MathF.Max(180f, avail.Y - topBarH);
            var sidebarW = 196f * scale;
            var contentW = MathF.Max(320f * scale, avail.X - sidebarW);

            // 2. LEFT SIDEBAR (FateFrenzy-style dot-grid + grouped vertical nav)
            using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(10f, 12f) * scale))
            using (ImRaii.Child("##pf_sidebar", new Vector2(sidebarW, bodyH), border: false,
                flags: ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar))
            {
                var dl = ImGui.GetWindowDrawList();
                var pMin = ImGui.GetWindowPos();
                var pMax = pMin + ImGui.GetWindowSize();
                dl.AddRectFilled(pMin, pMax, Theme.ColU32(SidebarTab.SidebarBg));
                SidebarTab.DrawAmbientDotGrid(dl, pMin, pMax);
                dl.AddLine(new Vector2(pMax.X - 1f, pMin.Y), new Vector2(pMax.X - 1f, pMax.Y), Theme.ColU32(SidebarTab.Hairline), 1f);

                DrawSidebarNav();
            }

            ImGui.SameLine(0, 0);

            // 3. RIGHT CONTENT AREA
            // Push generous outer padding ONLY for ##pf_content, then immediately restore compact card padding inside
            // so child cards across Shop, Nursery, PvP Arena & Achievements never inherit oversized 20x16 padding!
            using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(20f, 14f) * scale))
            using (ImRaii.Child("##pf_content", new Vector2(contentW, bodyH), border: false,
                flags: ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar))
            {
                using var innerCardPadding = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(12f, 9f) * scale);

                DrawPageHeader(activeTab);

                switch (activeTab)
                {
                    case NavTab.MyPet:        DrawMyPetTab(); break;
                    case NavTab.Wardrobe:     DrawWardrobeTab(); break;
                    case NavTab.Shop:         DrawShopTab(); break;
                    case NavTab.Nursery:      DrawNurseryTab(); break;
                    case NavTab.PvpArena:     DrawPvpArenaTab(); break;
                    case NavTab.SocialBoss:   DrawSocialAndBossTab(); break;
                    case NavTab.Achievements: DrawAchievementsTab(); break;
                    case NavTab.RewardsLog:   DrawRewardsAndStatsTab(); break;
                    case NavTab.Settings:     DrawSettingsTab(); break;
                    case NavTab.About:        DrawAboutTab(); break;
                    case NavTab.CreatorDev:
                        if (Plugin.Sim.IsCreatorCharacter()) DrawCreatorDevTab();
                        else { activeTab = NavTab.MyPet; DrawMyPetTab(); }
                        break;
                }
            }

            // Gentle drifting Christmas snowflakes + fairy lights across the Dashboard!
            if (ChristmasDecor.IsChristmasEventActive)
            {
                var dl = ImGui.GetWindowDrawList();
                var wPos = ImGui.GetWindowPos();
                var wSz = ImGui.GetWindowSize();
                ChristmasDecor.DrawFairyLightsGarland(dl, new Vector2(wPos.X + 8f, wPos.Y + 24f), wSz.X - 16f, Plugin.Sim.AnimTimeSec);
                ChristmasDecor.DrawSnowfall(dl, wPos, wSz, Plugin.Sim.AnimTimeSec, count: 40);
            }
        }
        finally
        {
            ImGui.PopStyleVar(pushedVars);
            ImGui.PopStyleColor(pushedColors);
        }
    }

    private void CheckTutorialTabRedirect(string tutorialKey, NavTab tab)
    {
        if ((Plugin.Tutorial.ConsumeTabFlag(tutorialKey) & ImGuiTabItemFlags.SetSelected) != 0)
            activeTab = tab;
    }

    private static void DrawPageHeader(NavTab tab)
    {
        var (title, subtitle) = tab switch
        {
            NavTab.MyPet => (L.T("My Pet", "Meu Pet"), L.T("Care for your companion, feed snacks, and track mood & daily XP.", "Cuide do seu pet, alimente e acompanhe humor e XP diário.")),
            NavTab.Wardrobe => (L.T("Wardrobe", "Guarda-Roupa"), L.T("Equip hats, outfits, weapon skins, and custom dye palettes.", "Equipe chapéus, roupas, skins de arma e cores personalizadas.")),
            NavTab.Shop => (L.T("Shop", "Loja"), L.T("Spend Pet Coins on snacks, potions, and exclusive cosmetics.", "Gaste Moedas Pet em lanches, poções e cosméticos exclusivos.")),
            NavTab.Nursery => (L.T("Egg Nursery", "Chocadeira"), L.T("Adopt a new species egg while optionally keeping your level.", "Adote um novo ovo de espécie mantendo ou reiniciando seu nível.")),
            NavTab.PvpArena => (L.T("PvP Arena", "Arena PvP"), L.T("Turn-based pet battles powered by your currently equipped FFXIV Job.", "Batalhas por turnos usando o kit e atributos da sua Job equipada no FFXIV.")),
            NavTab.SocialBoss => (L.T("Social & Mini-Boss", "Social & Mini-Boss"), L.T("See nearby players' pets and team up against party Mini-Bosses.", "Veja pets de outros jogadores e enfrente Mini-Bosses em grupo.")),
            NavTab.Achievements => (L.T("Achievements", "Conquistas"), L.T("Complete milestones across Eorzea, Mini-Bosses, and PvP to earn coins & titles.", "Complete metas em Eorzea, Mini-Bosses e PvP para ganhar moedas e títulos.")),
            NavTab.RewardsLog => (L.T("Rewards & Activity Log", "Recompensas & Histórico"), L.T("Lifetime statistics and recent companion events.", "Estatísticas acumuladas e histórico recente do seu pet.")),
            NavTab.Settings => (L.T("HUD & Settings", "HUD & Configurações"), L.T("Customize floating HUD, Cloud Save, and multiplayer overlays.", "Personalize o HUD flutuante, Cloud Save e overlays multiplayer.")),
            NavTab.About => (L.T("About PetFrenzy", "Sobre o PetFrenzy"), L.T("Version details, changelog, tutorial, and community links.", "Versão, changelog, tutorial e links da comunidade.")),
            _ => ("Dev Tools", "Creator utilities and diagnostics."),
        };

        ImGui.SetWindowFontScale(1.18f);
        ImGui.TextColored(Theme.TextWhite, title);
        ImGui.SetWindowFontScale(1.0f);
        ImGui.TextColored(Theme.TextMuted, subtitle);

        var dl = ImGui.GetWindowDrawList();
        var lineY = ImGui.GetCursorScreenPos().Y + 4f;
        var minX = ImGui.GetCursorScreenPos().X;
        var maxX = minX + ImGui.GetContentRegionAvail().X;
        dl.AddLine(new Vector2(minX, lineY), new Vector2(maxX, lineY), Theme.ColU32(SidebarTab.Hairline), 1f);
        ImGui.Dummy(new Vector2(0f, 10f));
    }

    private void DrawSidebarNav()
    {
        void NavItem(NavTab tab, string label, FontAwesomeIcon icon, string? tutorialKey = null, bool alertDot = false)
        {
            if (SidebarTab.Draw(label, icon, activeTab == tab, alertDot))
                activeTab = tab;
            if (!string.IsNullOrEmpty(tutorialKey))
                Plugin.Tutorial.RegisterTarget(tutorialKey);
        }

        SidebarTab.DrawSectionHeader(L.T("COMPANION", "COMPANHEIRO"));
        NavItem(NavTab.MyPet,    L.T("My Pet", "Meu Pet"),            FontAwesomeIcon.Paw,         "tab_mypet");
        NavItem(NavTab.Wardrobe, L.T("Wardrobe", "Guarda-Roupa"),     FontAwesomeIcon.Tshirt,      "tab_wardrobe");
        NavItem(NavTab.Shop,     L.T("Shop", "Loja"),                 FontAwesomeIcon.ShoppingBag, "tab_shop");
        NavItem(NavTab.Nursery,  L.T("Egg Nursery", "Chocadeira"),    FontAwesomeIcon.Egg,         "tab_nursery");

        SidebarTab.DrawSectionHeader(L.T("BATTLE & SOCIAL", "BATALHA & SOCIAL"));
        var pvpAlert = Plugin.Pvp.IsInQueue || Plugin.Pvp.ActiveBattle != null;
        var bossAlert = Plugin.Multiplayer.ActiveBoss is { IsEnded: false };
        NavItem(NavTab.PvpArena,     L.T("PvP Arena", "Arena PvP"),       FontAwesomeIcon.ShieldAlt, "tab_pvp", pvpAlert);
        NavItem(NavTab.SocialBoss,   L.T("Social & Boss", "Social & Boss"), FontAwesomeIcon.Users,   "tab_social", bossAlert);
        NavItem(NavTab.Achievements, L.T("Achievements", "Conquistas"),   FontAwesomeIcon.Trophy,    "tab_achievements");
        NavItem(NavTab.RewardsLog,   L.T("Rewards & Log", "Recompensas"), FontAwesomeIcon.Scroll,    "tab_rewards");

        SidebarTab.DrawSectionHeader(L.T("SYSTEM", "SISTEMA"));
        NavItem(NavTab.Settings, L.T("HUD & Settings", "HUD & Config"), FontAwesomeIcon.Cog,        "tab_settings");
        NavItem(NavTab.About,    L.T("About", "Sobre"),                 FontAwesomeIcon.InfoCircle, "tab_about");

        if (Plugin.Sim.IsCreatorCharacter())
        {
            NavItem(NavTab.CreatorDev, "Dev Tools", FontAwesomeIcon.Star);
        }
    }

    private void DrawTopBar(float totalWidth, float height)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var origin = ImGui.GetCursorScreenPos();
        var end = origin + new Vector2(totalWidth, height);
        var dl = ImGui.GetWindowDrawList();

        dl.AddRectFilled(origin, end, Theme.ColU32(SidebarTab.TopBarBg));
        dl.AddLine(new Vector2(origin.X, end.Y - 1f), new Vector2(end.X, end.Y - 1f), Theme.ColU32(SidebarTab.Hairline), 1f);

        var pet = Plugin.Config.Pet;
        var sim = Plugin.Sim;
        var padX = 16f * scale;
        var midY = origin.Y + height * 0.5f;
        var textH = ImGui.GetTextLineHeight();

        ImGui.SetCursorScreenPos(new Vector2(origin.X + padX, midY - textH * 0.5f));
        ImGui.TextColored(Theme.TextWhite, "PET");
        ImGui.SameLine(0, 0);
        ImGui.TextColored(Theme.YellowMain, "FRENZY");
        ImGui.SameLine(0, 8f * scale);
        ImGui.TextColored(Theme.TextMuted, $"v{Plugin.CurrentVersion}  •  {pet.Name} (Lv.{pet.Level}/{PetStateData.MaxLevel})  •");
        ImGui.SameLine(0, 6f * scale);
        ImGui.TextColored(Theme.YellowMain, $"{pet.Coins:N0} {L.T("Coins", "Moedas")}");

        var nextSec = (int)sim.SecondsUntilNextOnlineCoins;
        ImGui.SameLine(0, 6f * scale);
        ImGui.TextColored(Theme.TextMuted, pet.IsHibernating
            ? L.T("(Hibernating — Paused)", "(Hibernando — Pausado)")
            : $"({L.T($"+{PetSimulationService.OnlineRewardCoins} in", $"+{PetSimulationService.OnlineRewardCoins} em")} {nextSec / 60:00}:{nextSec % 60:00})");

        var supportW = 86f * scale;
        var supportH = MathF.Max(30f * scale, ImGui.GetFrameHeight());
        var langW = 68f * scale;
        var btnH = ImGui.GetFrameHeight();
        var rightStartX = end.X - padX - (supportW + langW + 8f * scale);

        ImGui.SetCursorScreenPos(new Vector2(rightStartX, midY - supportH * 0.5f));
        DrawSupportSplitPill(
            "PfSupport",
            new Vector2(supportW, supportH),
            L.T(
                "PetFrenzy is 100% free, but keeping PvP matchmaking, Cloud Save & multiplayer servers online isn't free. Please consider supporting!",
                "O PetFrenzy é 100% grátis, mas manter o servidor de PvP online, Cloud Save e multiplayer no ar não sai de graça. Considere apoiar!"),
            () => { try { Process.Start(new ProcessStartInfo("https://www.patreon.com/cw/n0way02") { UseShellExecute = true }); } catch { } },
            () => { try { Process.Start(new ProcessStartInfo("https://ko-fi.com/n0way02") { UseShellExecute = true }); } catch { } });

        ImGui.SetCursorScreenPos(new Vector2(rightStartX + supportW + 8f * scale, midY - btnH * 0.5f));
        if (ImGui.Button(L.IsPt ? "PT / EN" : "EN / PT", new Vector2(langW, btnH)))
        {
            Plugin.Config.Language = L.IsPt ? "en" : "pt";
            Plugin.Config.Save();
        }

        // Advance cursor cleanly below TopBar
        ImGui.SetCursorScreenPos(new Vector2(origin.X, end.Y));
    }

    private void DrawMyPetTab()
    {
        var pet = Plugin.Config.Pet;
        var sim = Plugin.Sim;
        var avail = ImGui.GetContentRegionAvail();
        var leftW = Math.Clamp(avail.X * 0.28f, 195f, 240f);
        var canvasSz = MathF.Min(190f, leftW - 24f);

        // Left pane: Live Pet Preview + Quick Care
        ImGui.BeginChild("##PetPreviewPane", new Vector2(leftW, avail.Y), true);
        var weaponStyle = Plugin.Config.ShowJobWeapon ? sim.CurrentJob.Weapon : JobWeaponStyle.None;
        var clicked = PetCanvasRenderer.DrawPetCanvas("##DashPetCanvas", pet, sim.CurrentMood, sim.AnimTimeSec, sim.WobblePulseSec, canvasSz, interactive: true, weaponStyle: weaponStyle, isWeaponDrawn: sim.IsWeaponDrawn);
        if (clicked) sim.PetCompanion();

        if (!string.IsNullOrEmpty(sim.SpeechBubble) && sim.SpeechTimerSec > 0f)
        {
            UiControls.TextWrappedColored(Theme.YellowMain, $"\"{sim.SpeechBubble}\"");
        }
        else
        {
            ImGui.Dummy(new Vector2(0, ImGui.GetTextLineHeight()));
        }

        ImGui.Spacing();
        var nameBuf = pet.Name;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##PetNameEdit", ref nameBuf, 28))
        {
            pet.Name = nameBuf;
            Plugin.Config.Save();
        }

        ImGui.Spacing();
        if (!pet.IsHatched)
        {
            ImGui.TextColored(Theme.YellowMain, L.T($"Hatching: {pet.EggProgress:F0}%", $"Chocando: {pet.EggProgress:F0}%"));
            ImGui.ProgressBar(pet.EggProgress / 100f, new Vector2(-1, 18f));
            if (ImGui.Button(L.T("Warm & Pet Egg (+22%)", "Aquecer Ovo (+22%)"), new Vector2(-1, 30f)))
                sim.WarmEgg(22f);
        }
        else
        {
            if (ImGui.Button(L.T("♥ Give Headpats (Free)", "♥ Fazer Carinho (Grátis)"), new Vector2(-1, 28f))) sim.PetCompanion();
            if (ImGui.Button(sim.ManualNap ? L.T("★ Wake Up", "★ Acordar") : L.T("Zzz  Take a Nap", "Zzz  Tirar Soneca"), new Vector2(-1, 28f)))
                sim.ToggleNap();

            if (sim.ActiveDuty is { } duty)
            {
                ImGui.Spacing();
                ImGui.Separator();
                ImGui.TextColored(Theme.CyanAccent, L.T("Active Duty Detected:", "Instância Detectada:"));
                ImGui.TextWrapped($"{duty.DutyName}");
                UiControls.TextWrappedColored(Theme.YellowMain, $"[{L.T(duty.Rule.LabelEn, duty.Rule.LabelPt)}] +{duty.Rule.ClearCoins} Coins");
            }
            else if (sim.CurrentFieldZone != FieldZoneKind.None)
            {
                ImGui.Spacing();
                ImGui.Separator();
                ImGui.TextColored(Theme.CyanAccent, L.T("Active Zone Bonus:", "Zona Especial Ativa:"));
                UiControls.TextWrappedColored(Theme.YellowMain, PetSimulationService.FieldZoneLabel(sim.CurrentFieldZone));
            }
        }
        ImGui.EndChild();
        Plugin.Tutorial.RegisterTarget("mypet_main");

        ImGui.SameLine(0, 12f);

        // Right pane: Status Bars + Hibernation Banner + Quick Feed & Potions + Daily XP Pace
        ImGui.BeginChild("##PetDetailsPane", new Vector2(avail.X - leftW - 12f, avail.Y), true);

        if (pet.IsHibernating || pet.HasFreeWakeupMeal)
        {
            ImGui.PushStyleColor(ImGuiCol.ChildBg, new Vector4(0.24f, 0.06f, 0.34f, 1.0f));
            ImGui.PushStyleColor(ImGuiCol.Border, Theme.YellowMain);
            ImGui.BeginChild("##HibernationBanner", new Vector2(0, pet.IsHibernating ? 74f : 56f), true, ImGuiWindowFlags.NoScrollbar);
            if (pet.IsHibernating)
            {
                UiControls.TextWrappedColored(Theme.YellowMain, L.T(
                    "Zzz  HIBERNATING — No XP or Coins earned until woken up! Pet or feed your companion to wake them.",
                    "Zzz  HIBERNANDO — Sem ganho de XP ou Moedas até acordar! Faça carinho ou alimente seu pet."));
            }
            if (pet.HasFreeWakeupMeal)
            {
                ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
                if (ImGui.Button(L.T("★ Claim Free Wake-Up Snack (+45% Hunger, +30% Energy)", "★ Pegar Comida Grátis (+45% Fome, +30% Energia)"), new Vector2(-1, 26f)))
                {
                    sim.UseFreeWakeupMeal();
                }
                ImGui.PopStyleColor(2);
            }
            ImGui.EndChild();
            ImGui.PopStyleColor(2);
            ImGui.Spacing();
        }

        var xpText = pet.Level >= PetStateData.MaxLevel ? "MAX" : $"{pet.Xp:N0} / {pet.XpForNextLevel:N0} XP";
        var xpFrac = pet.Level >= PetStateData.MaxLevel ? 1f : (float)pet.Xp / pet.XpForNextLevel;
        MiniBossRenderer.DrawRpgBar(
            ImGui.GetContentRegionAvail().X, 9f, xpFrac, Theme.YellowMain,
            $"{pet.Name}  •  Lv.{pet.Level}/{PetStateData.MaxLevel} ({L.StageName(pet.Stage)})",
            xpText,
            leftLabelCol: Theme.YellowMain,
            rightValueCol: Theme.TextLight);

        ImGui.Spacing();
        var hungerCol = pet.Hunger <= 20f ? Theme.RedDanger : Theme.OrangeAccent;
        DrawStatBar(L.T("Hunger", "Fome"), pet.Hunger, hungerCol);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(L.T("Drains 100% in 16h (hibernates 12h after 0%)", "Esvazia 100% em 16h (hiberna após 12h em 0%)"));
        DrawStatBar(L.T("Happiness", "Felicidade"), pet.Happiness, Theme.PinkAccent);
        DrawStatBar(L.T("Energy", "Energia"), pet.Energy, Theme.CyanAccent);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(L.T("Used by duties & activities. Restores with Potions or Naps.", "Gasta em atividades. Recupera com Poções ou Soneca."));

        // Quick Food Menu
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(Theme.YellowMain, L.T($"Quick Feed  (Balance: {pet.Coins:N0} Coins)", $"Alimentar Rápido  (Saldo: {pet.Coins:N0} Moedas)"));

        var foodAvailW = ImGui.GetContentRegionAvail().X;
        var stackFood = foodAvailW < 380f;
        var shopBtnW = stackFood ? -1f : (foodAvailW - 16f) / 3f;
        for (var i = 0; i < FoodCatalog.Menu.Length; i++)
        {
            var food = FoodCatalog.Menu[i];
            if (!stackFood && i > 0) ImGui.SameLine(0, 8f);

            var canAfford = pet.Coins >= food.CostCoins && pet.IsHatched;
            ImGui.BeginDisabled(!canAfford);
            var foodTitle = L.IsPt ? food.NamePt : food.NameEn;
            if (ImGui.Button($"{foodTitle}\n{food.CostCoins} {L.T("Coins", "Moedas")} (+{food.HungerRestore:F0}%)", new Vector2(shopBtnW, stackFood ? 36f : 44f)))
            {
                sim.BuyAndFeed(food);
            }
            ImGui.EndDisabled();

            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            {
                ImGui.SetTooltip(L.T(
                    $"{food.NameEn}\nCost: {food.CostCoins} Coins\n+{food.HungerRestore:F0}% Hunger, +{food.HappinessRestore:F0}% Happy, +{food.EnergyRestore:F0}% Energy, +{food.XpReward} XP",
                    $"{food.NamePt}\nCusto: {food.CostCoins} Moedas\n+{food.HungerRestore:F0}% Fome, +{food.HappinessRestore:F0}% Feliz, +{food.EnergyRestore:F0}% Energia, +{food.XpReward} XP"));
            }
        }

        // Quick Energy Potions
        ImGui.Spacing();
        ImGui.TextColored(Theme.CyanAccent, L.T("Quick Energy Potions", "Poções Rápidas de Energia"));
        for (var i = 0; i < EnergyPotionCatalog.Menu.Length; i++)
        {
            var pot = EnergyPotionCatalog.Menu[i];
            if (!stackFood && i > 0) ImGui.SameLine(0, 8f);

            var canAfford = pet.Coins >= pot.CostCoins && pet.IsHatched && !pet.IsHibernating;
            ImGui.BeginDisabled(!canAfford);
            var potTitle = L.IsPt ? pot.NamePt : pot.NameEn;
            if (ImGui.Button($"{potTitle}\n{pot.CostCoins} {L.T("Coins", "Moedas")} (+{pot.EnergyRestore:F0}% EN)", new Vector2(shopBtnW, stackFood ? 36f : 42f)))
            {
                sim.BuyAndDrinkPotion(pot);
            }
            ImGui.EndDisabled();

            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            {
                ImGui.SetTooltip(L.T(
                    $"{pot.NameEn}\nCost: {pot.CostCoins} Coins\n+{pot.EnergyRestore:F0}% Energy, +{pot.HappinessRestore:F0}% Happy, +{pot.XpReward} XP",
                    $"{pot.NamePt}\nCusto: {pot.CostCoins} Moedas\n+{pot.EnergyRestore:F0}% Energia, +{pot.HappinessRestore:F0}% Feliz, +{pot.XpReward} XP"));
            }
        }

        // Daily XP Pace (compact RPG bar — hover for reset info!)
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Dummy(new Vector2(0, 2f));
        pet.RefreshDailyXpWindow();
        var mult = pet.CurrentXpMultiplier;
        var (paceLabel, paceCol) = mult >= 0.99f
            ? (L.T("Daily XP (100%)", "XP Diário (100%)"), Theme.GreenAccent)
            : mult >= 0.30f
                ? (L.T("Daily XP (35%)", "XP Diário (35%)"), Theme.OrangeAccent)
                : (L.T("Daily XP (10%)", "XP Diário (10%)"), Theme.RedDanger);

        var dailyFrac = Math.Clamp((float)pet.DailyXpEarned / PetStateData.DailyFullXpCap, 0f, 1f);
        MiniBossRenderer.DrawRpgBar(
            ImGui.GetContentRegionAvail().X, 8f, dailyFrac, paceCol,
            paceLabel,
            $"{pet.DailyXpEarned:N0} / {PetStateData.DailyFullXpCap:N0}",
            leftLabelCol: paceCol,
            rightValueCol: Theme.TextLight);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(L.T(
                "100% XP up to 5,000/day, 35% up to 9,000, then 10%. Resets daily at 08:00 UTC (05:00 BRT).",
                "100% XP até 5.000/dia, 35% até 9.000, depois 10%. Reseta todo dia às 05:00 BRT."));

        ImGui.EndChild();
    }

    private void DrawWardrobeTab()
    {
        var pet = Plugin.Config.Pet;
        var sim = Plugin.Sim;
        var avail = ImGui.GetContentRegionAvail();
        var leftW = Math.Clamp(avail.X * 0.28f, 195f, 248f);
        var canvasSz = MathF.Min(192f, leftW - 24f);

        // Left: Live Dressing Room Preview
        ImGui.BeginChild("##WardrobePreview", new Vector2(leftW, avail.Y), true);
        ImGui.TextColored(Theme.YellowMain, L.T("Dressing Room", "Provador ao Vivo"));
        ImGui.TextColored(Theme.TextMuted, $"{pet.Name} • Lv.{pet.Level}");

        var previewWeapon = sim.CurrentJob.Weapon != JobWeaponStyle.None ? sim.CurrentJob.Weapon : JobWeaponStyle.Greatsword;
        PetCanvasRenderer.DrawPetCanvas("##WardrobeCanvas", pet, wardrobeCombatPose ? PetMood.Cheering : PetMood.Happy,
            sim.AnimTimeSec, 0f, canvasSz, interactive: false, weaponStyle: previewWeapon, isWeaponDrawn: wardrobeCombatPose);

        ImGui.Checkbox(L.T("Combat Pose", "Pose de Combate"), ref wardrobeCombatPose);

        ImGui.Spacing();
        ImGui.Separator();
        UiControls.TextWrappedColored(Theme.TextMuted, L.T(
            "Unlock new Hats, Outfits, Wings, Weapon Auras & Custom Colors in the Shop tab as you level up (up to Lv.100)!",
            "Desbloqueie novos Chapéus, Roupas, Asas, Auras de Armas e Cores Personalizadas na aba Loja conforme sobe até o Lv.100!"));
        ImGui.EndChild();

        ImGui.SameLine(0, 12f);

        // Right: Owned Cosmetics & Custom Body Colors
        ImGui.BeginChild("##WardrobeControls", new Vector2(avail.X - leftW - 12f, avail.Y), true);

        var rightW = ImGui.GetContentRegionAvail().X;
        var cols = rightW >= 460f ? 3 : 2;
        var btnW = (rightW - 8f * (cols - 1)) / cols;

        // 1. Owned Hats
        ImGui.TextColored(Theme.YellowMain, L.T($"Owned Hats ({pet.UnlockedHats.Count}/{CosmeticCatalog.Hats.Length})", $"Chapéus Desbloqueados ({pet.UnlockedHats.Count}/{CosmeticCatalog.Hats.Length})"));
        var ownedHats = CosmeticCatalog.Hats.Where(h => pet.UnlockedHats.Contains(h.Hat)).ToList();
        for (var i = 0; i < ownedHats.Count; i++)
        {
            var h = ownedHats[i];
            if (i % cols != 0) ImGui.SameLine(0, 8f);
            var active = pet.EquippedAccessory == h.Hat;
            if (active) { ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain); ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark); }
            if (ImGui.Button($"{(L.IsPt ? h.NamePt : h.NameEn)}##wh_{h.Hat}", new Vector2(btnW, 26f)))
            {
                pet.EquippedAccessory = h.Hat;
                Plugin.Config.Save();
            }
            if (active) ImGui.PopStyleColor(2);
        }

        // 2. Owned Outfits & Wings
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(Theme.YellowMain, L.T($"Owned Outfits & Wings ({pet.UnlockedOutfits.Count}/{CosmeticCatalog.Outfits.Length})", $"Roupas & Asas ({pet.UnlockedOutfits.Count}/{CosmeticCatalog.Outfits.Length})"));
        var ownedOutfits = CosmeticCatalog.Outfits.Where(o => pet.UnlockedOutfits.Contains(o.Outfit)).ToList();
        for (var i = 0; i < ownedOutfits.Count; i++)
        {
            var o = ownedOutfits[i];
            if (i % cols != 0) ImGui.SameLine(0, 8f);
            var active = pet.EquippedOutfit == o.Outfit;
            if (active) { ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain); ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark); }
            if (ImGui.Button($"{(L.IsPt ? o.NamePt : o.NameEn)}##wo_{o.Outfit}", new Vector2(btnW, 26f)))
            {
                pet.EquippedOutfit = o.Outfit;
                Plugin.Config.Save();
            }
            if (active) ImGui.PopStyleColor(2);
        }

        // 3. Owned Weapon Auras
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(Theme.YellowMain, L.T($"Owned Weapon Auras ({pet.UnlockedWeaponSkins.Count}/{WeaponSkinCatalog.All.Length})", $"Auras de Armas ({pet.UnlockedWeaponSkins.Count}/{WeaponSkinCatalog.All.Length})"));
        var ownedAuras = WeaponSkinCatalog.All.Where(a => pet.UnlockedWeaponSkins.Contains(a.Skin)).ToList();
        for (var i = 0; i < ownedAuras.Count; i++)
        {
            var a = ownedAuras[i];
            if (i % cols != 0) ImGui.SameLine(0, 8f);
            var active = pet.EquippedWeaponSkin == a.Skin;
            if (active) { ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain); ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark); }
            if (ImGui.Button($"{(L.IsPt ? a.NamePt : a.NameEn)}##wa_{a.Skin}", new Vector2(btnW, 26f)))
            {
                pet.EquippedWeaponSkin = a.Skin;
                Plugin.Config.Save();
            }
            if (active) ImGui.PopStyleColor(2);
        }

        // 4. Custom Body Part Colors
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(Theme.YellowMain, L.T("Custom Body Part Colors", "Cores Personalizadas do Pet"));
        if (!pet.UnlockedCustomColors)
        {
            UiControls.TextWrappedColored(Theme.TextMuted, L.T(
                $"Locked — buy the Custom Color Dye Kit in the Shop (Lv.{CosmeticCatalog.DyeKitRequiredLevel} • {CosmeticCatalog.DyeKitCostCoins} Coins).",
                $"Bloqueado — compre o Kit de Cores na aba Loja (Lv.{CosmeticCatalog.DyeKitRequiredLevel} • {CosmeticCatalog.DyeKitCostCoins} Moedas)."));
        }
        else
        {
            var useCustom = pet.UseCustomColors;
            if (ImGui.Checkbox(L.T("Enable Custom Colors", "Ativar Cores Personalizadas"), ref useCustom))
            {
                pet.UseCustomColors = useCustom;
                Plugin.Config.Save();
            }
            ImGui.SameLine();
            if (ImGui.SmallButton(L.T("Reset to Species Default", "Resetar Padrão")))
            {
                var def = PetStateData.DefaultPaletteFor(pet.Species);
                pet.CustomBodyColor = def.Body;
                pet.CustomAccentColor = def.Accent;
                pet.CustomDetailColor = def.Detail;
                Plugin.Config.Save();
            }

            if (pet.UseCustomColors)
            {
                var body = pet.CustomBodyColor;
                if (ImGui.ColorEdit4(L.T("Primary Body", "Cor Principal (Corpo)"), ref body, ImGuiColorEditFlags.NoAlpha))
                { pet.CustomBodyColor = body; Plugin.Config.Save(); }

                var accent = pet.CustomAccentColor;
                if (ImGui.ColorEdit4(L.T("Secondary (Ears / Tail / Wings / Scarf)", "Cor Secundária (Orelhas / Cauda / Asas)"), ref accent, ImGuiColorEditFlags.NoAlpha))
                { pet.CustomAccentColor = accent; Plugin.Config.Save(); }

                var detail = pet.CustomDetailColor;
                if (ImGui.ColorEdit4(L.T("Detail (Blush / Gem / Pom-pom)", "Cor de Detalhe (Bochechas / Gema / Pom-pom)"), ref detail, ImGuiColorEditFlags.NoAlpha))
                { pet.CustomDetailColor = detail; Plugin.Config.Save(); }
            }
        }

        ImGui.EndChild();
    }

    private void DrawShopTab()
    {
        var pet = Plugin.Config.Pet;
        var sim = Plugin.Sim;
        var avail = ImGui.GetContentRegionAvail();
        var leftW = Math.Clamp(avail.X * 0.28f, 195f, 248f);
        var canvasSz = MathF.Min(192f, leftW - 24f);

        // Left: Live Shop Try-On Preview
        ImGui.BeginChild("##ShopPreview", new Vector2(leftW, avail.Y), true);
        ImGui.TextColored(Theme.YellowMain, L.T("Shop Try-On Preview", "Provador da Loja"));
        ImGui.TextColored(Theme.TextMuted, $"{pet.Coins:N0} {L.T("Coins", "Moedas")} • Lv.{pet.Level}");

        var tryPet = new PetStateData
        {
            Species = pet.Species,
            Name = pet.Name,
            IsHatched = true,
            Level = pet.Level,
            EquippedAccessory = shopPreviewHat ?? pet.EquippedAccessory,
            EquippedOutfit = shopPreviewOutfit ?? pet.EquippedOutfit,
            EquippedWeaponSkin = shopPreviewWeaponSkin ?? pet.EquippedWeaponSkin,
            UseCustomColors = pet.UseCustomColors,
            CustomBodyColor = pet.CustomBodyColor,
            CustomAccentColor = pet.CustomAccentColor,
            CustomDetailColor = pet.CustomDetailColor,
        };
        var previewWeapon = sim.CurrentJob.Weapon != JobWeaponStyle.None ? sim.CurrentJob.Weapon : JobWeaponStyle.Greatsword;

        PetCanvasRenderer.DrawPetCanvas("##ShopCanvas", tryPet, shopCombatPose ? PetMood.Cheering : PetMood.Happy,
            sim.AnimTimeSec, 0f, canvasSz, interactive: false, weaponStyle: previewWeapon, isWeaponDrawn: shopCombatPose);

        ImGui.Checkbox(L.T("Combat Pose", "Pose de Combate"), ref shopCombatPose);
        if (ImGui.Button(L.T("Reset Preview", "Resetar Preview"), new Vector2(-1, 24f)))
        {
            shopPreviewHat = null;
            shopPreviewOutfit = null;
            shopPreviewWeaponSkin = null;
        }
        ImGui.EndChild();

        ImGui.SameLine(0, 12f);

        // Right: Categorized Shop Sub-Tabs
        ImGui.BeginChild("##ShopCatalogPane", new Vector2(avail.X - leftW - 12f, avail.Y), true);
        if (ImGui.BeginTabBar("##ShopSubTabs"))
        {
            if (ImGui.BeginTabItem(L.T("Food", "Comida")))
            {
                DrawShopFoodSubTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem(L.T("Energy Potions", "Poções de Energia")))
            {
                DrawShopPotionsSubTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem(L.T("Hats", "Chapéus")))
            {
                DrawShopHatsSubTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem(L.T("Outfits & Wings", "Roupas & Asas")))
            {
                DrawShopOutfitsSubTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem(L.T("Weapon Auras", "Auras de Armas")))
            {
                DrawShopAurasSubTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem(L.T("Color Dye Kit", "Kit de Cores")))
            {
                DrawShopDyeSubTab();
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }
        ImGui.EndChild();
    }

    private void DrawShopFoodSubTab()
    {
        var pet = Plugin.Config.Pet;
        UiControls.TextWrappedColored(Theme.TextMuted, L.T(
            "Feed your pet regularly — Hunger drains 100% in 16 hours. After 12h at 0% Hunger, your pet hibernates (no XP/Coins) and grants 1 Free Wake-Up Snack!",
            "Alimente seu pet com frequência — a Fome esvazia 100% em 16 horas. Após 12h com 0% de Fome, ele hiberna (sem XP/Moedas) e libera 1 Comida Grátis!"));
        ImGui.Spacing();

        foreach (var food in FoodCatalog.Menu)
        {
            ImGui.BeginChild($"##ShopFood_{food.Id}", new Vector2(0, 68f), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.YellowMain, L.IsPt ? food.NamePt : food.NameEn);
            var btnW = 130f;
            ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - btnW);

            ImGui.BeginDisabled(pet.Coins < food.CostCoins || !pet.IsHatched);
            if (ImGui.Button($"{food.CostCoins} {L.T("Coins", "Moedas")}##bf_{food.Id}", new Vector2(btnW, 24f)))
                Plugin.Sim.BuyAndFeed(food);
            ImGui.EndDisabled();

            ImGui.TextColored(Theme.TextMuted,
                $"+{food.HungerRestore:F0}% {L.T("Hunger", "Fome")}  •  +{food.HappinessRestore:F0}% {L.T("Happy", "Feliz")}  •  +{food.EnergyRestore:F0}% {L.T("Energy", "Energia")}  •  +{food.XpReward} XP");
            ImGui.EndChild();
            ImGui.Dummy(new Vector2(0, 4f));
        }
    }

    private void DrawShopPotionsSubTab()
    {
        var pet = Plugin.Config.Pet;
        UiControls.TextWrappedColored(Theme.TextMuted, L.T(
            "In-game activities (Duties, Raids, FATEs, Crafting & Gathering) drain your pet's Energy. Drink Energy Potions for instant recovery or let your pet nap!",
            "Atividades no jogo (Instâncias, Raids, FATEs, Craft e Coleta) consomem a Energia do pet. Use Poções de Energia para recuperar na hora ou deixe ele tirar uma soneca!"));
        ImGui.Spacing();

        foreach (var pot in EnergyPotionCatalog.Menu)
        {
            ImGui.BeginChild($"##ShopPot_{pot.Id}", new Vector2(0, 68f), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.CyanAccent, L.IsPt ? pot.NamePt : pot.NameEn);
            var btnW = 130f;
            ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - btnW);

            ImGui.BeginDisabled(pet.Coins < pot.CostCoins || !pet.IsHatched || pet.IsHibernating);
            if (ImGui.Button($"{pot.CostCoins} {L.T("Coins", "Moedas")}##bp_{pot.Id}", new Vector2(btnW, 24f)))
                Plugin.Sim.BuyAndDrinkPotion(pot);
            ImGui.EndDisabled();

            ImGui.TextColored(Theme.TextMuted,
                $"+{pot.EnergyRestore:F0}% {L.T("Energy", "Energia")}  •  +{pot.HappinessRestore:F0}% {L.T("Happy", "Feliz")}  •  +{pot.XpReward} XP");
            ImGui.EndChild();
        }
    }

    private void DrawShopHatsSubTab()
    {
        var pet = Plugin.Config.Pet;
        foreach (var h in CosmeticCatalog.Hats)
        {
            if (h.Hat == PetAccessory.None) continue;
            var owned = pet.UnlockedHats.Contains(h.Hat);
            var meetsLv = pet.Level >= h.RequiredLevel;
            var canBuy = !owned && meetsLv && pet.Coins >= h.CostCoins;

            ImGui.BeginChild($"##ShopHat_{h.Hat}", new Vector2(0, 44f), true, ImGuiWindowFlags.NoScrollbar);
            ImGui.TextColored(meetsLv ? Theme.TextWhite : Theme.TextMuted, $"[Lv.{h.RequiredLevel}] {(L.IsPt ? h.NamePt : h.NameEn)}");

            var btnW = 122f;
            var prevW = 68f;
            var rx = ImGui.GetContentRegionAvail().X - (btnW + prevW + 10f);
            if (rx > 0) ImGui.SameLine(ImGui.GetCursorPosX() + rx);
            else ImGui.SameLine();

            if (ImGui.SmallButton($"{L.T("Try", "Ver")}##ph_{h.Hat}"))
                shopPreviewHat = h.Hat;
            ImGui.SameLine();

            if (owned)
            {
                ImGui.TextColored(Theme.GreenAccent, L.T("Owned ✓", "Obtido ✓"));
            }
            else if (h.IsAchievementReward)
            {
                ImGui.TextColored(Theme.YellowMain, L.T("★ Achievement", "★ Conquista"));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(L.T(
                        "Exclusive Achievement reward! Check the 'Achievements' tab to see how to unlock it.",
                        "Recompensa exclusiva de Conquista! Veja na aba 'Conquistas' como desbloquear."));
            }
            else if (h.IsEventReward)
            {
                ImGui.TextColored(new Vector4(0.98f, 0.34f, 0.40f, 1f), L.T("★ Xmas Event", "★ Evento Natal"));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(L.T(
                        "Exclusive Christmas Event reward! Rescue Santa from Lv.30 Frost Krampus in the 'Social & Boss' tab!",
                        "Recompensa exclusiva do Evento de Natal! Salve o Papai Noel do Krampus Gélido Lv.30 na aba 'Social & Boss'!"));
            }
            else
            {
                ImGui.BeginDisabled(!canBuy);
                var label = meetsLv ? $"{h.CostCoins} {L.T("Coins", "Moedas")}" : $"Lv.{h.RequiredLevel} • {h.CostCoins}c";
                if (ImGui.Button($"{label}##bh_{h.Hat}", new Vector2(btnW, 24f)))
                {
                    Plugin.Sim.BuyOrEquipHat(h.Hat);
                    shopPreviewHat = h.Hat;
                }
                ImGui.EndDisabled();
            }
            ImGui.EndChild();
        }
    }

    private void DrawShopOutfitsSubTab()
    {
        var pet = Plugin.Config.Pet;
        foreach (var o in CosmeticCatalog.Outfits)
        {
            if (o.Outfit == PetOutfit.None) continue;
            var owned = pet.UnlockedOutfits.Contains(o.Outfit);
            var meetsLv = pet.Level >= o.RequiredLevel;
            var canBuy = !owned && meetsLv && pet.Coins >= o.CostCoins;

            ImGui.BeginChild($"##ShopOut_{o.Outfit}", new Vector2(0, 44f), true, ImGuiWindowFlags.NoScrollbar);
            var titleCol = o.RequiredLevel >= 80 ? Theme.YellowMain : (meetsLv ? Theme.TextWhite : Theme.TextMuted);
            ImGui.TextColored(titleCol, $"[Lv.{o.RequiredLevel}] {(L.IsPt ? o.NamePt : o.NameEn)}");

            var btnW = 122f;
            var prevW = 68f;
            var rx = ImGui.GetContentRegionAvail().X - (btnW + prevW + 10f);
            if (rx > 0) ImGui.SameLine(ImGui.GetCursorPosX() + rx);
            else ImGui.SameLine();

            if (ImGui.SmallButton($"{L.T("Try", "Ver")}##po_{o.Outfit}"))
                shopPreviewOutfit = o.Outfit;
            ImGui.SameLine();

            if (owned)
            {
                ImGui.TextColored(Theme.GreenAccent, L.T("Owned ✓", "Obtido ✓"));
            }
            else if (o.IsAchievementReward)
            {
                ImGui.TextColored(Theme.YellowMain, L.T("★ Achievement", "★ Conquista"));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(L.T(
                        "Exclusive Achievement reward! Check the 'Achievements' tab to see how to unlock it.",
                        "Recompensa exclusiva de Conquista! Veja na aba 'Conquistas' como desbloquear."));
            }
            else
            {
                ImGui.BeginDisabled(!canBuy);
                var label = meetsLv ? $"{o.CostCoins} {L.T("Coins", "Moedas")}" : $"Lv.{o.RequiredLevel} • {o.CostCoins}c";
                if (ImGui.Button($"{label}##bo_{o.Outfit}", new Vector2(btnW, 24f)))
                {
                    Plugin.Sim.BuyOrEquipOutfit(o.Outfit);
                    shopPreviewOutfit = o.Outfit;
                }
                ImGui.EndDisabled();
            }
            ImGui.EndChild();
        }
    }

    private void DrawShopAurasSubTab()
    {
        var pet = Plugin.Config.Pet;
        foreach (var a in WeaponSkinCatalog.All)
        {
            if (a.Skin == WeaponSkin.Default) continue;
            var owned = pet.UnlockedWeaponSkins.Contains(a.Skin);
            var meetsLv = pet.Level >= a.RequiredLevel;
            var canBuy = !owned && meetsLv && pet.Coins >= a.CostCoins;

            ImGui.BeginChild($"##ShopAura_{a.ShortTag}", new Vector2(0, 60f), true, ImGuiWindowFlags.NoScrollbar);
            ImGui.TextColored(a.GlowPrimary, $"[Lv.{a.RequiredLevel} • {a.ShortTag}]");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextWhite, L.IsPt ? a.NamePt : a.NameEn);

            var btnW = 122f;
            var prevW = 68f;
            var rx = ImGui.GetContentRegionAvail().X - (btnW + prevW + 10f);
            if (rx > 0) ImGui.SameLine(ImGui.GetCursorPosX() + rx);
            else ImGui.SameLine();

            if (ImGui.SmallButton($"{L.T("Try", "Ver")}##pa_{a.ShortTag}"))
            {
                shopPreviewWeaponSkin = a.Skin;
                shopCombatPose = true;
            }
            ImGui.SameLine();

            if (owned)
            {
                ImGui.TextColored(Theme.GreenAccent, L.T("Owned ✓", "Obtido ✓"));
            }
            else if (a.CostCoins == 0)
            {
                ImGui.TextColored(Theme.YellowMain, L.T("★ Achievement", "★ Conquista"));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(L.T(
                        "Exclusive Ultimate Achievement reward! Clear Dancing Mad (Ultimate) to unlock.",
                        "Recompensa exclusiva de Conquista Ultimate! Complete Dancing Mad (Ultimate) para desbloquear."));
            }
            else
            {
                ImGui.BeginDisabled(!canBuy);
                var label = meetsLv ? $"{a.CostCoins} {L.T("Coins", "Moedas")}" : $"Lv.{a.RequiredLevel} • {a.CostCoins}c";
                if (ImGui.Button($"{label}##ba_{a.ShortTag}", new Vector2(btnW, 24f)))
                {
                    Plugin.Sim.BuyOrEquipWeaponSkin(a.Skin);
                    shopPreviewWeaponSkin = a.Skin;
                }
                ImGui.EndDisabled();
            }

            ImGui.TextColored(Theme.TextMuted, L.IsPt ? a.ThemePt : a.ThemeEn);
            ImGui.EndChild();
        }
    }

    private void DrawShopDyeSubTab()
    {
        var pet = Plugin.Config.Pet;
        ImGui.TextColored(Theme.YellowMain, L.T("Custom Color Dye Palette", "Kit de Cores Personalizadas"));
        ImGui.TextColored(Theme.TextMuted, L.T(
            "Unlock full RGB recoloring for your pet in the Wardrobe.",
            "Desbloqueie customização RGB livre para o seu pet no Guarda-Roupa."));
        ImGui.Spacing();

        if (pet.UnlockedCustomColors)
        {
            ImGui.TextColored(Theme.GreenAccent, L.T("Owned ✓ — Go to the 'Wardrobe' tab to customize colors!", "Comprado ✓ — Vá na aba 'Guarda-Roupa' para mudar as cores!"));
        }
        else
        {
            var meetsLv = pet.Level >= CosmeticCatalog.DyeKitRequiredLevel;
            var canBuy = meetsLv && pet.Coins >= CosmeticCatalog.DyeKitCostCoins;
            ImGui.BeginDisabled(!canBuy);
            var label = meetsLv
                ? L.T($"Unlock Color Dye Kit ({CosmeticCatalog.DyeKitCostCoins} Coins)", $"Desbloquear Kit de Cores ({CosmeticCatalog.DyeKitCostCoins} Moedas)")
                : L.T($"Requires Lv.{CosmeticCatalog.DyeKitRequiredLevel} ({CosmeticCatalog.DyeKitCostCoins} Coins)", $"Requer Lv.{CosmeticCatalog.DyeKitRequiredLevel} ({CosmeticCatalog.DyeKitCostCoins} Moedas)");
            if (ImGui.Button(label, new Vector2(280f, 34f)))
            {
                Plugin.Sim.BuyCustomColorKit();
            }
            ImGui.EndDisabled();
        }
    }

    private void DrawRewardsAndStatsTab()
    {
        var pet = Plugin.Config.Pet;
        var sim = Plugin.Sim;
        var avail = ImGui.GetContentRegionAvail();
        var leftW = avail.X * 0.56f;

        // Left: All Content Rewards Schedule (Duties + Open World / Lifestyle)
        ImGui.BeginChild("##RewardTablePane", new Vector2(leftW, avail.Y), true);
        ImGui.TextColored(Theme.YellowMain, L.T("All FFXIV Content Rewards", "Recompensas de Todo Conteúdo FFXIV"));
        UiControls.TextWrappedColored(Theme.TextMuted, L.T(
            "Full XP up to 5,000/day -> 35% (9,000) -> 10% (resets 08:00 UTC / 05:00 BRT)  •  Duty consolation >= 2 min.",
            "XP 100% até 5.000/dia -> 35% (9.000) -> 10% (reseta 05:00 BRT)  •  Consolação >= 2 min."));
        ImGui.Spacing();

        var flags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp;

        ImGui.TextColored(Theme.CyanAccent, L.T("Open-World, Roulettes, Field Ops & Lifestyle", "Mundo Aberto, Roletas, Campo & Lifestyle"));
        if (ImGui.BeginTable("##OpenWorldRewardsTable", 3, flags))
        {
            ImGui.TableSetupColumn(L.T("Activity", "Atividade"), ImGuiTableColumnFlags.WidthStretch, 2.0f);
            ImGui.TableSetupColumn(L.T("Coins", "Moedas"), ImGuiTableColumnFlags.WidthStretch, 0.7f);
            ImGui.TableSetupColumn("XP", ImGuiTableColumnFlags.WidthStretch, 0.7f);
            ImGui.TableHeadersRow();

            (string En, string Pt, int Coins, int Xp, bool Highlight)[] openRows =
            [
                ("Daily Duty Roulette Bonus",               "Bônus de Roleta Diária",                 72, 120, true),
                ("CE / Eureka NM / Occult Crescent CE",     "CE (Bozja/OC) / NM (Eureka)",            78,  95, true),
                ("Hunt Marks (Seals / Nuts)",               "Hunts (Seals / Nuts)",                   42,  50, false),
                ("Field Op FATE (Bozja / Eureka / OC)",     "FATE de Campo (Bozja / Eureka / OC)",    36,  45, false),
                ("Cosmic Exploration Mission",              "Missão Exploração Cósmica",              36,  45, false),
                ("Gold Saucer GATE",                        "Gold Saucer GATE",                       36,  45, false),
                ("BLU Spell Learned / BST Beast Tamed",     "Magia BLU / Fera Domada (BST)",          36,  45, false),
                ("Quest / Leve / Tribal Quest",             "Quest / Leve / Tribo",                   30,  40, false),
                ("Normal FATE",                             "FATE Normal",                            26,  35, false),
                ("Island Sanctuary",                        "Ilha Santuário",                         18,  22, false),
                ("Crafting (DoH, 25s cd)",                  "Craft (DoH, 25s cd)",                    12,  15, false),
                ("Gathering / Fishing (DoL, 25s cd)",       "Coleta / Pesca (DoL, 25s cd)",           12,  15, false),
                ("Online Bonus (every 10 min)",             "Bônus Online (a cada 10 min)",           12,  15, false),
                ("Open-World Combat (20s cd)",              "Combate Mundo Aberto (20s cd)",           3,   5, false),
            ];

            foreach (var r in openRows)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn(); ImGui.TextColored(r.Highlight ? Theme.YellowMain : Theme.TextWhite, L.T(r.En, r.Pt));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.GreenAccent, $"+{r.Coins}");
                ImGui.TableNextColumn(); ImGui.TextUnformatted($"+{r.Xp}");
            }
            ImGui.EndTable();
        }

        ImGui.Spacing();
        ImGui.TextColored(Theme.CyanAccent, L.T("Instanced Duties (All Types)", "Instâncias & Duties (Todos os Tipos)"));
        if (ImGui.BeginTable("##CoinRewardsTable", 4, flags))
        {
            ImGui.TableSetupColumn(L.T("Duty Type", "Tipo de Instância"), ImGuiTableColumnFlags.WidthStretch, 1.7f);
            ImGui.TableSetupColumn(L.T("Clear", "Clear"), ImGuiTableColumnFlags.WidthStretch, 0.7f);
            ImGui.TableSetupColumn(L.T("Consol.", "Consol."), ImGuiTableColumnFlags.WidthStretch, 0.7f);
            ImGui.TableSetupColumn("XP", ImGuiTableColumnFlags.WidthStretch, 0.6f);
            ImGui.TableHeadersRow();

            DutyCategory[] order =
            [
                DutyCategory.Guildhest,
                DutyCategory.GoldSaucerDuty,
                DutyCategory.NormalTrial,
                DutyCategory.MaskedCarnivale,
                DutyCategory.BeastmasterCrucible,
                DutyCategory.NormalRaid,
                DutyCategory.PvP,
                DutyCategory.OceanFishing,
                DutyCategory.Dungeon,
                DutyCategory.TreasureDungeon,
                DutyCategory.DeepDungeon,
                DutyCategory.AllianceRaid,
                DutyCategory.ExtremeTrial,
                DutyCategory.FieldRaid,
                DutyCategory.ChaoticOrCriterion,
                DutyCategory.SavageRaid,
                DutyCategory.UltimateRaid,
                DutyCategory.OtherDuty,
            ];

            foreach (var cat in order)
            {
                var rule = DutyContentClassifier.Rules[cat];
                var isHigh = cat is DutyCategory.ExtremeTrial or DutyCategory.ChaoticOrCriterion or DutyCategory.SavageRaid or DutyCategory.UltimateRaid;
                ImGui.TableNextRow();
                ImGui.TableNextColumn(); ImGui.TextColored(isHigh ? Theme.YellowMain : Theme.TextWhite, L.T(rule.LabelEn, rule.LabelPt));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.GreenAccent, $"+{rule.ClearCoins}");
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.TextMuted, $"+{rule.ConsolationCoins}");
                ImGui.TableNextColumn(); ImGui.TextUnformatted($"+{rule.ClearXp}");
            }
            ImGui.EndTable();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(Theme.YellowMain, L.T("Lifetime Stats", "Estatísticas Gerais"));
        ImGui.TextWrapped($"{L.T("Coins Earned / Spent", "Moedas Ganhas / Gastas")}: {pet.TotalCoinsEarned:N0} / {pet.TotalCoinsSpent:N0}");
        ImGui.TextWrapped($"{L.T("Duties (High-End) / Roulettes / PvP", "Instâncias (High-End) / Roletas / PvP")}: {pet.DutiesCelebrated} ({pet.HighEndClears}) / {pet.RoulettesCompleted} / {pet.PvpMatches}");
        ImGui.TextWrapped($"{L.T("FATEs & CEs / Crafts / Gathers", "FATEs & CEs / Crafts / Coletas")}: {pet.FatesCompleted} / {pet.CraftsRewarded} / {pet.GathersRewarded}");
        ImGui.TextWrapped($"{L.T("Combats / Deaths / Meals / Headpats", "Combates / Mortes / Comidas / Carinhos")}: {pet.CombatsCheered} / {pet.DeathsMourned} / {pet.SnacksEaten} / {pet.PetsReceived}");
        ImGui.EndChild();

        ImGui.SameLine(0, 12f);

        // Right: Live Activity Log
        ImGui.BeginChild("##ActivityLogPane", new Vector2(avail.X - leftW - 12f, avail.Y), true);
        ImGui.TextColored(Theme.YellowMain, L.T("Recent Activity & Rewards Log", "Histórico de Atividades e Recompensas"));
        if (sim.ActiveDuty is { } duty)
        {
            ImGui.TextColored(Theme.CyanAccent, $"{L.T("Currently in", "Agora em")}: {duty.DutyName} [{L.T(duty.Rule.LabelEn, duty.Rule.LabelPt)}]");
        }
        else if (sim.CurrentFieldZone != FieldZoneKind.None)
        {
            ImGui.TextColored(Theme.CyanAccent, $"{L.T("Field Zone", "Zona Especial")}: {PetSimulationService.FieldZoneLabel(sim.CurrentFieldZone)}");
        }
        ImGui.Separator();

        ImGui.BeginChild("##PetLogScroll", new Vector2(0, ImGui.GetContentRegionAvail().Y), false);
        foreach (var entry in sim.ActivityLog)
        {
            ImGui.TextColored(Theme.TextMuted, $"[{entry.TimeLocal:HH:mm}]");
            ImGui.SameLine();
            ImGui.TextWrapped(entry.Message);
        }
        ImGui.EndChild();
        ImGui.EndChild();
    }

    private void DrawNurseryTab()
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.BeginChild("##NurseryScroll", ImGui.GetContentRegionAvail(), false);
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 4f));
        ImGui.TextColored(Theme.YellowMain, L.T("Choose a Companion", "Escolha seu Mascote"));
        ImGui.Spacing();

        var canAdoptKitty = Plugin.Sim.CanAdoptFluffyKitty();
        var species = Enum.GetValues<PetSpecies>()
            .Where(sp => sp != PetSpecies.FluffyKitty || canAdoptKitty)
            .ToArray();
        var availW = ImGui.GetContentRegionAvail().X;
        var cols = availW >= 640f ? 4 : (availW >= 460f ? 3 : 2);
        const float gapX = 10f;
        var cardW = MathF.Floor((availW - gapX * (cols - 1)) / cols);
        var spriteSz = MathF.Min(116f, cardW - 24f);

        for (var i = 0; i < species.Length; i++)
        {
            var sp = species[i];
            if (i % cols != 0)
            {
                ImGui.SameLine(0, gapX);
            }
            else if (i > 0)
            {
                ImGui.Dummy(new Vector2(0, 6f));
            }

            var isSel = selectedAdoptSpecies == (int)sp;
            if (isSel)
            {
                ImGui.PushStyleColor(ImGuiCol.Border, Theme.YellowMain);
                ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1.8f);
            }
            ImGui.BeginChild($"##AdoptCard{i}", new Vector2(cardW, 194f), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);

            var innerW = ImGui.GetContentRegionAvail().X;
            var sprPadX = MathF.Max(0f, (innerW - spriteSz) * 0.5f);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + sprPadX);

            var previewPet = new PetStateData { Species = sp, IsHatched = true, Level = 20 };
            if (PetCanvasRenderer.DrawPetCanvas($"##Prev{i}", previewPet, isSel ? PetMood.Happy : PetMood.Idle, Plugin.Sim.AnimTimeSec, 0f, spriteSz))
            {
                selectedAdoptSpecies = (int)sp;
                adoptNameInput = PetStateData.DefaultNameFor(sp);
            }

            // Centered species name
            var spName = L.SpeciesName(sp);
            var nameW = ImGui.CalcTextSize(spName).X;
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (innerW - nameW) * 0.5f));
            ImGui.TextColored(isSel ? Theme.YellowMain : Theme.TextWhite, spName);

            ImGui.Dummy(new Vector2(0, 2f));
            if (isSel)
            {
                ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
            }
            if (ImGui.Button(isSel ? L.T("Selected ✓", "Selecionado ✓") : L.T("Select", "Selecionar"), new Vector2(-1, 26f)))
            {
                selectedAdoptSpecies = (int)sp;
                adoptNameInput = PetStateData.DefaultNameFor(sp);
            }
            if (isSel) ImGui.PopStyleColor(2);

            ImGui.EndChild();
            if (isSel)
            {
                ImGui.PopStyleVar();
                ImGui.PopStyleColor();
            }
        }

        ImGui.Spacing();
        using (UiCard.Begin(L.T("Adoption Options", "Opções de Adoção")))
        {
            ImGui.SetNextItemWidth(MathF.Min(260f, UiCard.InnerWidth));
            ImGui.InputText(L.T("Companion Name", "Nome do Mascote"), ref adoptNameInput, 28);
            ImGui.Spacing();
            UiControls.SettingToggleRow("adopt_keep",
                L.T("Keep current Level & unlocked cosmetics", "Manter Nível atual e cosméticos desbloqueados"),
                ref adoptKeepLevel);

            ImGui.Spacing();
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
            if (ImGui.Button(L.T("Adopt & Start Hatching Egg!", "Adotar e Começar a Chocar Ovo!"), new Vector2(MathF.Min(280f, UiCard.InnerWidth), 34f)))
            {
                Plugin.Sim.AdoptNewEgg((PetSpecies)selectedAdoptSpecies, adoptNameInput, adoptKeepLevel);
            }
            ImGui.PopStyleColor(2);
        }
        ImGui.EndChild();
    }

    private int selectedBossType;
    private bool inviteZoneOnSummon = true;

    private void DrawSocialAndBossTab()
    {
        var cfg = Plugin.Config;
        var mp = Plugin.Multiplayer;
        var sim = Plugin.Sim;
        var avail = ImGui.GetContentRegionAvail();

        if (!cfg.MultiplayerEnabled)
        {
            ImGui.Dummy(new Vector2(0, 8f));
            using (UiCard.Begin(L.T("Multiplayer Disabled", "Multiplayer Desativado")))
            {
                UiControls.InsetNote(L.T(
                    "Enable PetFrenzy Multiplayer in 'HUD & Settings' to pet friends' companions, send gifts, and battle Co-op Mini-Bosses!",
                    "Ative o Multiplayer do PetFrenzy em 'HUD & Config' para fazer carinho nos pets dos amigos, mandar presentes e enfrentar Mini-Bosses em grupo!"),
                    Theme.YellowMain);
            }
            return;
        }

        if (mp.SocialToastTimerSec > 0f && !string.IsNullOrEmpty(mp.SocialToast))
        {
            ImGui.TextColored(Theme.YellowMain, mp.SocialToast);
            ImGui.Spacing();
        }

        // Pending Zone Boss Invite banner (also shown in the Pet's floating speech bubble!)
        var pendingInv = mp.PendingBossInvite;
        if (pendingInv != null && (mp.ActiveBoss == null || mp.ActiveBoss.IsEnded))
        {
            using (UiCard.Begin(L.T("★ Mini-Boss Invite from Nearby Player!", "★ Convite de Mini-Boss de Jogador na Área!")))
            {
                var fromFirst = pendingInv.FromPlayerName.Split(' ')[0];
                ImGui.TextColored(Theme.YellowMain, L.T(
                    $"{fromFirst} ({pendingInv.FromPetName}) invited your pet to battle Lv.{pendingInv.BossLevel} {pendingInv.BossName}!",
                    $"{fromFirst} ({pendingInv.FromPetName}) convidou seu pet para enfrentar Lv.{pendingInv.BossLevel} {pendingInv.BossName}!"));
                ImGui.Spacing();
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.15f, 0.62f, 0.40f, 1f));
                if (ImGui.Button(L.T("✓ Accept & Join Battle!", "✓ Aceitar e Entrar na Luta!"), new Vector2(190f, 28f)))
                    mp.RespondToBossInvite(true);
                ImGui.PopStyleColor();
                ImGui.SameLine(0, 8f);
                ImGui.PushStyleColor(ImGuiCol.Button, Theme.BgSurface);
                if (ImGui.Button(L.T("× Decline", "× Recusar"), new Vector2(100f, 28f)))
                    mp.RespondToBossInvite(false);
                ImGui.PopStyleColor();
            }
            ImGui.Spacing();
        }

        var leftW = MathF.Max(290f, avail.X * 0.48f - 6f);
        var rightW = MathF.Max(290f, avail.X - leftW - 10f);
        var paneH = MathF.Max(260f, ImGui.GetContentRegionAvail().Y);

        // ── LEFT PANE: Party & Nearby Friends (Live Petting & Gifts) ──
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.BeginChild("##SocialPeersPane", new Vector2(leftW, paneH), false);
        ImGui.PopStyleColor();

        var peers = mp.GetAllPeersSnapshot();
        using (UiCard.Begin(L.T($"Party & Nearby Pets ({peers.Count})", $"Pets da Party e da Área ({peers.Count})")))
        {
            if (peers.Count == 0)
            {
                UiControls.InsetNote(L.T(
                    "No other PetFrenzy players in your area or party right now.",
                    "Nenhum outro jogador com PetFrenzy na sua área ou party agora."));
            }
            else
            {
                for (var i = 0; i < peers.Count; i++)
                {
                    var peer = peers[i];
                    ImGui.PushID($"peer_{i}");
                    if (i > 0) ImGui.Separator();

                    var weaponStyle = peer.ShowWeapon ? peer.Job.Weapon : JobWeaponStyle.None;
                    if (PetCanvasRenderer.DrawPetCanvas($"##PeerSpr_{i}", peer.PetData, peer.Mood, sim.AnimTimeSec, 0f, 48f, interactive: true, weaponStyle: weaponStyle, isWeaponDrawn: peer.IsWeaponDrawn))
                    {
                        mp.SendInteraction(peer, "pet");
                    }

                    ImGui.SameLine(0, 8f);
                    ImGui.BeginGroup();
                    if (peer.IsParty)
                    {
                        ImGui.TextColored(Theme.YellowMain, "★ PARTY");
                        ImGui.SameLine(0, 6f);
                    }
                    ImGui.TextColored(Theme.TextWhite, peer.PlayerName);

                    var jobStr = !string.IsNullOrEmpty(peer.Job.Abbrev) ? $" [{peer.Job.Abbrev}]" : string.Empty;
                    ImGui.TextColored(Theme.TextMuted, $"{peer.PetData.Name} Lv.{peer.PetData.Level} • {L.SpeciesName(peer.PetData.Species)}{jobStr}");

                    // 1-click Pet / Gift Snack / Gift Potion buttons
                    var petCd = mp.GetInteractCooldownSec(peer.PlayerKey, "pet");
                    ImGui.BeginDisabled(petCd > 0f);
                    if (ImGui.SmallButton(petCd > 0f ? $"♥ {petCd:F0}s" : L.T("♥ Pet", "♥ Carinho")))
                        mp.SendInteraction(peer, "pet");
                    ImGui.EndDisabled();

                    ImGui.SameLine();
                    var snackCd = mp.GetInteractCooldownSec(peer.PlayerKey, "snack");
                    ImGui.BeginDisabled(snackCd > 0f || cfg.Pet.Coins < PetMultiplayerService.GiftSnackCost);
                    if (ImGui.SmallButton(L.T($"Snack ({PetMultiplayerService.GiftSnackCost}c)", $"Petisco ({PetMultiplayerService.GiftSnackCost}c)")))
                        mp.SendInteraction(peer, "snack");
                    ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        ImGui.SetTooltip(L.T("Gift a Kupo Nut Snack (+35% Hunger, wakes from hibernation, +12 XP)", "Presenteia uma Noz Kupo (+35% Fome, acorda hibernação, +12 XP)"));

                    ImGui.SameLine();
                    var potCd = mp.GetInteractCooldownSec(peer.PlayerKey, "potion");
                    ImGui.BeginDisabled(potCd > 0f || cfg.Pet.Coins < PetMultiplayerService.GiftPotionCost);
                    if (ImGui.SmallButton(L.T($"Potion ({PetMultiplayerService.GiftPotionCost}c)", $"Poção ({PetMultiplayerService.GiftPotionCost}c)")))
                        mp.SendInteraction(peer, "potion");
                    ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        ImGui.SetTooltip(L.T("Gift an Energy Potion (+35% Energy, +10 XP)", "Presenteia uma Poção de Energia (+35% Energia, +10 XP)"));

                    ImGui.EndGroup();
                    ImGui.PopID();
                }
            }
        }
        ImGui.EndChild();

        ImGui.SameLine(0, 10f);

        // ── RIGHT PANE: Party Co-op Mini-Boss Arena! ──
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.BeginChild("##SocialBossPane", new Vector2(rightW, paneH), false);
        ImGui.PopStyleColor();

        var boss = mp.ActiveBoss;
        using (UiCard.Begin(L.T("Party Co-op Mini-Boss Arena", "Arena de Mini-Boss Co-op da Party")))
        {
            if (boss == null)
            {
                if (ChristmasDecor.IsChristmasEventActive)
                {
                    var hasSantaHat = cfg.Pet.UnlockedHats.Contains(PetAccessory.SantaHat);
                    var evCol = hasSantaHat ? Theme.GreenAccent : new Vector4(0.98f, 0.36f, 0.42f, 1f);
                    UiControls.InsetNote(
                        hasSantaHat
                            ? L.T("★ Xmas Event: Santa Rescued! Santa Hat unlocked ✓",
                                  "★ Evento Natal: Papai Noel Salvo! Gorro de Natal obtido ✓")
                            : L.T("★ Xmas Event: Defeat Lv.30 Frost Krampus to unlock the Santa Hat!",
                                  "★ Evento Natal: Derrote o Krampus Gélido Lv.30 para ganhar o Gorro de Natal!"),
                        evCol);
                }

                ImGui.Spacing();
                var innerW = UiCard.InnerWidth;
                var previewSz = 124f;
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (innerW - previewSz) * 0.5f));
                MiniBossRenderer.DrawBossCanvas("##BossPreview", selectedBossType, false, sim.AnimTimeSec, 0f, previewSz, clickable: false);

                // Boss selector pills
                var btnW = (innerW - 12f) * 0.5f;
                for (var b = 0; b < MiniBossRenderer.Catalog.Length; b++)
                {
                    var def = MiniBossRenderer.Catalog[b];
                    if (b % 2 == 1) ImGui.SameLine();
                    var isSel = selectedBossType == def.Type;
                    if (isSel)
                    {
                        ImGui.PushStyleColor(ImGuiCol.Button, Theme.PurpleMain);
                        ImGui.PushStyleColor(ImGuiCol.Text, Theme.YellowMain);
                    }
                    else
                    {
                        ImGui.PushStyleColor(ImGuiCol.Button, Theme.BgSurface);
                        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextLight);
                    }
                    if (ImGui.Button($"Lv.{def.Level} {L.T(def.NameEn, def.NamePt)}##bsel_{b}", new Vector2(btnW, 28f)))
                        selectedBossType = def.Type;
                    ImGui.PopStyleColor(2);
                }

                var chosen = MiniBossRenderer.Catalog[Math.Clamp(selectedBossType, 0, MiniBossRenderer.Catalog.Length - 1)];
                ImGui.Spacing();
                ImGui.TextColored(Theme.TextMuted, L.T(
                    $"Boss Lv.{chosen.Level}  •  +{chosen.Coins} Coins  •  +{chosen.Xp} XP  •  135s",
                    $"Boss Lv.{chosen.Level}  •  +{chosen.Coins} Moedas  •  +{chosen.Xp} XP  •  135s"));

                if (mp.PartyPeerCount < 7)
                {
                    var nearbyFree = Math.Max(0, mp.ZonePeerCount - mp.PartyPeerCount);
                    ImGui.Checkbox(L.T(
                        $"Invite nearby players in zone ({nearbyFree} online)##DashInvChk",
                        $"Convidar jogadores da área ({nearbyFree} online)##DashInvChk"), ref inviteZoneOnSummon);
                }

                ImGui.Spacing();
                ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 0.94f, 0.35f, 1f));
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
                if (ImGui.Button(L.T($"Summon Lv.{chosen.Level} {chosen.NameEn}!", $"Invocar Lv.{chosen.Level} {chosen.NamePt}!"), new Vector2(innerW, 34f)))
                {
                    mp.SummonPartyBoss(chosen.Type, inviteZoneOnSummon && mp.PartyPeerCount < 7);
                }
                ImGui.PopStyleColor(3);
            }
            else
            {
                var innerW = UiCard.InnerWidth;
                var headerCol = boss.Defeated ? Theme.GreenAccent : boss.Wiped ? Theme.RedDanger : Theme.TextWhite;
                MiniBossRenderer.DrawLevelBadge(boss.BossLevel, isBossDanger: boss.BossLevel >= 70);
                ImGui.SameLine(0, 8f);
                ImGui.AlignTextToFramePadding();
                var headerTxt = boss.Defeated
                    ? L.T($"★ VICTORY! {boss.BossName} Defeated!", $"★ VITÓRIA! {boss.BossName} Derrotado!")
                    : boss.Wiped
                        ? L.T($"× WIPE! {boss.BossName}", $"× WIPE! {boss.BossName}")
                        : boss.BossName;
                ImGui.TextColored(headerCol, headerTxt);

                if (!boss.IsEnded)
                {
                    var timerTxt = $"{boss.RemainingSec}s";
                    var tw = ImGui.CalcTextSize(timerTxt).X;
                    ImGui.SameLine(MathF.Max(ImGui.GetCursorPosX() + 8f, innerW - tw + 4f));
                    ImGui.TextColored(boss.RemainingSec <= 25 ? Theme.RedDanger : Theme.YellowMain, timerTxt);
                }

                ImGui.Dummy(new Vector2(0, 4f));

                var hpFrac = Math.Clamp((float)boss.Hp / Math.Max(1, boss.MaxHp), 0f, 1f);
                MiniBossRenderer.DrawRpgBar(
                    innerW, 10f, hpFrac,
                    boss.Defeated ? Theme.GreenAccent : new Vector4(0.92f, 0.22f, 0.34f, 1f),
                    L.T("BOSS HP", "HP DO BOSS"),
                    $"{boss.Hp:N0} / {boss.MaxHp:N0}");

                ImGui.Dummy(new Vector2(0, 3f));

                if (boss.PartyMaxHp > 0)
                {
                    var partyFrac = Math.Clamp((float)boss.PartyHp / boss.PartyMaxHp, 0f, 1f);
                    var partyCol = boss.ShieldActive
                        ? Theme.CyanAccent
                        : partyFrac <= 0.30f ? Theme.RedDanger : partyFrac <= 0.55f ? Theme.OrangeAccent : Theme.GreenAccent;
                    var partyLeft = boss.ShieldActive
                        ? L.T("PET PARTY HP  [SHIELD -70%]", "HP DOS PETS  [ESCUDO -70%]")
                        : L.T("PET PARTY HP", "HP DOS PETS");
                    MiniBossRenderer.DrawRpgBar(
                        innerW, 9f, partyFrac, partyCol,
                        partyLeft,
                        $"{boss.PartyHp:N0} / {boss.PartyMaxHp:N0}",
                        leftLabelCol: boss.ShieldActive ? Theme.CyanAccent : Theme.TextMuted,
                        rightValueCol: partyFrac <= 0.30f ? Theme.RedDanger : Theme.TextWhite,
                        glowBorder: boss.ShieldActive);

                    if (!boss.IsEnded)
                    {
                        ImGui.Dummy(new Vector2(0, 3f));
                        var lbFrac = Math.Clamp(boss.LbGauge / 100f, 0f, 1f);
                        var lbRdy = boss.LbGauge >= 100;
                        var lbCol = lbRdy
                            ? Vector4.Lerp(Theme.YellowMain, Theme.CyanAccent, 0.5f + 0.5f * MathF.Sin(sim.AnimTimeSec * 9f))
                            : new Vector4(0.96f, 0.68f, 0.14f, 1f);
                        MiniBossRenderer.DrawRpgBar(
                            innerW, 7f, lbFrac, lbCol,
                            lbRdy ? L.T("★ PARTY LIMIT BREAK READY!", "★ LIMIT BREAK DA PARTY PRONTO!") : "LIMIT BREAK",
                            $"{boss.LbGauge}%",
                            leftLabelCol: lbRdy ? Theme.YellowMain : Theme.TextMuted,
                            rightValueCol: lbRdy ? Theme.YellowMain : Theme.TextLight,
                            glowBorder: lbRdy);
                    }
                }
                else
                {
                    ImGui.TextColored(Theme.OrangeAccent, L.T(
                        "! Update server (discloud.zip) for Pet HP & Boss Levels!",
                        "! Atualize o servidor (discloud.zip) para HP e Níveis!"));
                }

                var isBossCasting = !boss.IsEnded && !string.IsNullOrEmpty(boss.BossCastName);
                if (!boss.IsEnded)
                {
                    ImGui.Dummy(new Vector2(0, 5f));
                    MiniBossRenderer.DrawBossCastSlot(
                        innerW,
                        isBossCasting ? boss.BossCastName : string.Empty,
                        boss.BossCastProgress,
                        sim.AnimTimeSec,
                        L.T("[ USE SHIELD! ]", "[ USE ESCUDO! ]"),
                        L.T("BOSS CAST BAR  •  Ready", "CAST DO BOSS  •  Aguardando"));
                }

                ImGui.Dummy(new Vector2(0, 6f));

                // Shared live Battle Stage (Boss + up to 8 Party Pets surrounding and attacking!)
                MiniBossRenderer.DrawLiveBattleStage("##ActiveBossCanvas", boss, innerW, 146f, sim.AnimTimeSec);

                if (!string.IsNullOrEmpty(boss.LastHitText))
                {
                    ImGui.Dummy(new Vector2(0, 4f));
                    MiniBossRenderer.DrawCombatLogPill(innerW, boss.LastHitText, boss.LastHitText.StartsWith("!") ? Theme.OrangeAccent : Theme.YellowMain);
                }

                ImGui.Dummy(new Vector2(0, 5f));
                if (!boss.IsEnded)
                {
                    var skW = (innerW - 8f) * 0.5f;
                    var skH = 30f;

                    var bCd = mp.BurstCooldownSec;
                    ImGui.BeginDisabled(bCd > 0f);
                    ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.18f, 0.44f, 0.82f, 1f));
                    if (ImGui.Button(bCd > 0f ? $"▲ {bCd:0.0}s##dsk1" : L.T("▲ Burst (2.2x)##dsk1", "▲ Golpe (2.2x)##dsk1"), new Vector2(skW, skH)))
                        mp.AttackPartyBoss("burst", L.T("Burst Strike", "Golpe Duplo"));
                    ImGui.PopStyleColor();
                    ImGui.EndDisabled();

                    ImGui.SameLine(0, 8f);
                    var uCd = mp.UltimateCooldownSec;
                    var ultName = PetMultiplayerService.GetSpeciesUltimateName(cfg.Pet.Species);
                    ImGui.BeginDisabled(uCd > 0f);
                    ImGui.PushStyleColor(ImGuiCol.Button, Theme.PurpleMain);
                    if (ImGui.Button(uCd > 0f ? $"★ {uCd:0.0}s##dsk2" : L.T("★ Special (3.2x)##dsk2", "★ Especial (3.2x)##dsk2"), new Vector2(skW, skH)))
                        mp.AttackPartyBoss("ultimate", ultName);
                    ImGui.PopStyleColor();
                    ImGui.EndDisabled();

                    ImGui.Dummy(new Vector2(0, 2f));

                    var lbReady = boss.LbGauge >= 100;
                    ImGui.BeginDisabled(!lbReady);
                    ImGui.PushStyleColor(ImGuiCol.Button, lbReady ? Theme.YellowMain : Theme.BgSurface);
                    ImGui.PushStyleColor(ImGuiCol.Text, lbReady ? Theme.BgDark : Theme.TextMuted);
                    if (ImGui.Button(lbReady ? "♥ LIMIT BREAK! (5.5x)##dsk3" : $"♥ LB {boss.LbGauge}%##dsk3", new Vector2(skW, skH)))
                        mp.AttackPartyBoss("lb", "Pet Limit Break");
                    ImGui.PopStyleColor(2);
                    ImGui.EndDisabled();

                    ImGui.SameLine(0, 8f);
                    var hCd = mp.HealCooldownSec;
                    ImGui.BeginDisabled(hCd > 0f);
                    ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.14f, 0.58f, 0.42f, 1f));
                    if (ImGui.Button(hCd > 0f ? $"+ {hCd:0.0}s##dsk4" : L.T("+ Heal & Shield##dsk4", "+ Cura & Escudo##dsk4"), new Vector2(skW, skH)))
                        mp.AttackPartyBoss("heal", L.T("Heal & Shield", "Cura & Escudo"));
                    ImGui.PopStyleColor();
                    ImGui.EndDisabled();

                    ImGui.Dummy(new Vector2(0, 4f));
                    var fightersCount = Math.Max(1, boss.ParticipantKeys.Count);
                    if (fightersCount < 8 && mp.ZonePeerCount > mp.PartyPeerCount)
                    {
                        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.24f, 0.10f, 0.48f, 1f));
                        if (ImGui.Button(L.T($"+ Invite Zone Players ({fightersCount}/8)##DashInvMid", $"+ Convidar Jogadores da Área ({fightersCount}/8)##DashInvMid"), new Vector2(innerW, 26f)))
                            mp.InviteZoneToActiveBoss();
                        ImGui.PopStyleColor();
                        ImGui.Dummy(new Vector2(0, 2f));
                    }
                    ImGui.PushStyleColor(ImGuiCol.Button, Theme.BgSurface);
                    if (ImGui.Button(mp.ShowBossBattleHud ? L.T("Hide On-Screen Battle HUD", "Esconder HUD de Combate na Tela") : L.T("Show On-Screen Battle HUD", "Mostrar HUD de Combate na Tela"), new Vector2(innerW, 26f)))
                        mp.ShowBossBattleHud = !mp.ShowBossBattleHud;
                    ImGui.PopStyleColor();
                }
                else
                {
                    if (boss.Defeated)
                    {
                        if (boss.BossType == MiniBossRenderer.ChristmasBossType)
                        {
                            UiControls.TextWrappedColored(Theme.YellowMain, L.T(
                                "★ SANTA RESCUED!! Starlight Santa Hat unlocked in your Wardrobe!",
                                "★ PAPAI NOEL SALVO!! Gorro de Natal desbloqueado no Guarda-Roupa!"));
                        }
                        ImGui.TextColored(Theme.GreenAccent, L.T(
                            $"Reward: +{boss.RewardCoins} Coins  •  +{boss.RewardXp} XP!",
                            $"Recompensa: +{boss.RewardCoins} Moedas  •  +{boss.RewardXp} XP!"));
                    }
                    else
                    {
                        UiControls.TextWrappedColored(Theme.RedDanger, L.T(
                            "Your pets were defeated! Use '+ Heal & Shield' to mitigate boss casts and recover HP.",
                            "Seus pets foram derrotados! Use '+ Cura & Escudo' para reduzir o dano dos casts do boss e recuperar HP."));
                    }

                    // After Victory or Wipe, let player pick ANY Mini-Boss right here to go again!
                    ImGui.TextColored(Theme.TextMuted, L.T("Choose next Mini-Boss:", "Escolha o próximo Mini-Boss:"));
                    var btnW = (innerW - 12f) * 0.5f;
                    for (var b = 0; b < MiniBossRenderer.Catalog.Length; b++)
                    {
                        var def = MiniBossRenderer.Catalog[b];
                        if (b % 2 == 1) ImGui.SameLine();
                        var isSel = selectedBossType == def.Type;
                        ImGui.PushStyleColor(ImGuiCol.Button, isSel ? Theme.PurpleMain : Theme.BgSurface);
                        ImGui.PushStyleColor(ImGuiCol.Text, isSel ? Theme.YellowMain : Theme.TextLight);
                        if (ImGui.Button($"Lv.{def.Level} {L.T(def.NameEn, def.NamePt)}##nxt_{b}", new Vector2(btnW, 26f)))
                            selectedBossType = def.Type;
                        ImGui.PopStyleColor(2);
                    }

                    if (mp.PartyPeerCount < 7)
                    {
                        var nearbyFree = Math.Max(0, mp.ZonePeerCount - mp.PartyPeerCount);
                        ImGui.Checkbox(L.T(
                            $"Invite nearby players in zone ({nearbyFree} online)##DashInvNext",
                            $"Convidar jogadores da área ({nearbyFree} online)##DashInvNext"), ref inviteZoneOnSummon);
                    }

                    ImGui.Spacing();
                    ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
                    ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
                    if (ImGui.Button(L.T("Summon Selected Mini-Boss!", "Invocar Mini-Boss Selecionado!"), new Vector2(innerW, 32f)))
                        mp.SummonPartyBoss(selectedBossType, inviteZoneOnSummon && mp.PartyPeerCount < 7);
                    ImGui.PopStyleColor(2);
                }

                if (boss.Contributors.Count > 0)
                {
                    ImGui.Spacing();
                    ImGui.TextColored(Theme.CyanAccent, L.T("Party Damage", "Dano da Party"));
                    foreach (var c in boss.Contributors)
                    {
                        ImGui.TextColored(Theme.TextLight, $"  • {c.PetName} ({c.PlayerName.Split(' ')[0]}): {c.Damage:N0} dmg");
                    }
                }
            }
        }
        ImGui.EndChild();
    }

    private void DrawSettingsTab()
    {
        var cfg = Plugin.Config;
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.BeginChild("##SettingsScroll", ImGui.GetContentRegionAvail(), false);
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 4f));

        Plugin.Tutorial.ScrollHereIfTargeted("settings_hud_card");
        var hudCardMin = ImGui.GetCursorScreenPos();
        using (UiCard.Begin(L.T("Floating Pet HUD", "HUD Flutuante do Pet")))
        {
            var showHud = cfg.ShowHud;
            if (UiControls.SettingToggleRow("show_hud", L.T("Show floating Pet HUD", "Mostrar HUD flutuante do Pet"), ref showHud))
            { cfg.ShowHud = showHud; cfg.Save(); }

            var transparent = cfg.TransparentHud;
            if (UiControls.SettingToggleRow("transparent_hud", L.T("Transparent / borderless background", "Fundo transparente / sem borda"), ref transparent))
            { cfg.TransparentHud = transparent; cfg.Save(); }

            var lockPos = cfg.LockHudPosition;
            if (UiControls.SettingToggleRow("lock_hud", L.T("Lock HUD position", "Travar posição do HUD"), ref lockPos))
            { cfg.LockHudPosition = lockPos; cfg.Save(); }

            var hideCutscene = cfg.HideHudInCutscene;
            if (UiControls.SettingToggleRow("hide_cutscene", L.T("Auto-hide during cutscenes", "Esconder durante cutscenes"), ref hideCutscene))
            { cfg.HideHudInCutscene = hideCutscene; cfg.Save(); }

            var scale = cfg.HudScale;
            if (UiControls.SettingSliderRow("hud_scale", L.T("HUD Scale", "Tamanho do HUD"), ref scale, 0.75f, 1.60f, "%.2fx"))
            { cfg.HudScale = scale; cfg.Save(); }
        }
        var hudCardMax = new Vector2(hudCardMin.X + ImGui.GetContentRegionAvail().X, ImGui.GetCursorScreenPos().Y - 10f);
        Plugin.Tutorial.RegisterTargetRect("settings_hud_card", hudCardMin, hudCardMax);

        Plugin.Tutorial.ScrollHereIfTargeted("settings_inter_card");
        var interCardMin = ImGui.GetCursorScreenPos();
        using (UiCard.Begin(L.T("Display & Interactions", "Exibição e Interações")))
        {
            var quickBtns = cfg.ShowHudQuickButtons;
            if (UiControls.SettingToggleRow("quick_btns", L.T("Show quick care buttons under pet", "Mostrar botões rápidos abaixo do pet"), ref quickBtns))
            { cfg.ShowHudQuickButtons = quickBtns; cfg.Save(); }

            var bubbles = cfg.ShowSpeechBubbles;
            if (UiControls.SettingToggleRow("speech_bubbles", L.T("Show speech bubbles", "Mostrar balões de fala"), ref bubbles))
            { cfg.ShowSpeechBubbles = bubbles; cfg.Save(); }

            var showWeapon = cfg.ShowJobWeapon;
            if (UiControls.SettingToggleRow("job_weapon", L.T("Equip Job weapon & tools", "Equipar arma da Job e ferramentas"), ref showWeapon))
            { cfg.ShowJobWeapon = showWeapon; cfg.Save(); }
        }
        var interCardMax = new Vector2(interCardMin.X + ImGui.GetContentRegionAvail().X, ImGui.GetCursorScreenPos().Y - 10f);
        Plugin.Tutorial.RegisterTargetRect("settings_inter_card", interCardMin, interCardMax);

        Plugin.Tutorial.ScrollHereIfTargeted("settings_mp_card");
        var mpCardMin = ImGui.GetCursorScreenPos();
        using (UiCard.Begin(L.T("Multiplayer — Nearby & Party Pets (Beta)", "Multiplayer — Pets na Área & Party (Beta)")))
        {
            var mp = Plugin.Multiplayer;
            var statusCol = !cfg.MultiplayerEnabled ? Theme.TextMuted : (mp.IsConnected ? new Vector4(0.29f, 0.87f, 0.50f, 1f) : Theme.YellowMain);
            var statusTxt = !cfg.MultiplayerEnabled
                ? L.T("● Offline (Multiplayer disabled)", "● Desligado (Multiplayer desativado)")
                : mp.IsConnected
                    ? L.T($"● Connected  •  {mp.OnlineTotalCount} online  •  {mp.ZonePeerCount} in area  •  {mp.PartyPeerCount} in party",
                          $"● Conectado  •  {mp.OnlineTotalCount} online  •  {mp.ZonePeerCount} na área  •  {mp.PartyPeerCount} na party")
                    : L.T($"● Connecting to sync server... {(string.IsNullOrEmpty(mp.LastError) ? "" : $"({mp.LastError})")}",
                          $"● Conectando ao servidor... {(string.IsNullOrEmpty(mp.LastError) ? "" : $"({mp.LastError})")}");
            UiControls.InsetNote(statusTxt, statusCol);

            var mpEnabled = cfg.MultiplayerEnabled;
            if (UiControls.SettingToggleRow("mp_enabled", L.T("Enable Multiplayer", "Ativar Multiplayer"), ref mpEnabled))
            { cfg.MultiplayerEnabled = mpEnabled; cfg.Save(); }

            if (cfg.MultiplayerEnabled)
            {
                var shareOwn = cfg.MultiplayerShareOwnPet;
                if (UiControls.SettingToggleRow("mp_share", L.T("Share my pet with others", "Mostrar meu pet para outros jogadores"), ref shareOwn))
                { cfg.MultiplayerShareOwnPet = shareOwn; cfg.Save(); }

                var showWorld = cfg.MultiplayerShowWorldPets;
                if (UiControls.SettingToggleRow("mp_world", L.T("Show nearby pets above names", "Mostrar pets na área acima do nome"), ref showWorld))
                { cfg.MultiplayerShowWorldPets = showWorld; cfg.Save(); }

                if (cfg.MultiplayerShowWorldPets)
                {
                    // Anchor mode selector: Above Nameplate | Above Head | Near Shoulder
                    var anchorMode = Math.Clamp(cfg.MultiplayerWorldPetAnchor, 0, 2);
                    string[] anchorLabels =
                    [
                        L.T("Above Nameplate", "Acima do Nome"),
                        L.T("Above Head", "Em cima da Cabeça"),
                        L.T("Near Shoulder", "Perto do Ombro"),
                    ];
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.TextLight, L.T("Pet position on players", "Posição do pet nos jogadores"));
                    ImGui.SameLine(MathF.Max(ImGui.GetCursorPosX() + 10f, UiCard.InnerWidth - 190f));
                    ImGui.SetNextItemWidth(190f);
                    if (ImGui.Combo("##mp_anchor", ref anchorMode, anchorLabels, anchorLabels.Length))
                    {
                        cfg.MultiplayerWorldPetAnchor = anchorMode;
                        cfg.Save();
                    }

                    var wScale = cfg.MultiplayerWorldPetScale;
                    if (UiControls.SettingSliderRow("mp_wscale",
                        L.T("Nearby pet size", "Tamanho do pet na área"), ref wScale, 0.30f, 1.00f, "%.2fx"))
                    { cfg.MultiplayerWorldPetScale = wScale; cfg.Save(); }

                    var wOffset = cfg.MultiplayerWorldPetOffsetY;
                    if (UiControls.SettingSliderRow("mp_woffset",
                        L.T("Vertical fine-tune (zoom-safe)", "Ajuste vertical fino (fixo no zoom)"), ref wOffset, -80f, 80f, "%+.0f px"))
                    { cfg.MultiplayerWorldPetOffsetY = wOffset; cfg.Save(); }

                    var wDist = cfg.MultiplayerWorldMaxDistance;
                    if (UiControls.SettingSliderRow("mp_wdist",
                        L.T("Max visible distance", "Distância máxima visível"), ref wDist, 10f, 75f, "%.0f yalms"))
                    { cfg.MultiplayerWorldMaxDistance = wDist; cfg.Save(); }

                    var wMaxPets = (float)cfg.MultiplayerWorldMaxPets;
                    if (UiControls.SettingSliderRow("mp_wmaxpets",
                        L.T("Max nearby pets shown (FPS)", "Máx. de pets na área (FPS)"), ref wMaxPets, 4f, 30f, "%.0f",
                        L.T("Limits how many nearby players' pets are rendered at once in crowded cities.", "Limita quantos pets de jogadores próximos são desenhados ao mesmo tempo em cidades cheias.")))
                    { cfg.MultiplayerWorldMaxPets = (int)MathF.Round(wMaxPets); cfg.Save(); }

                    var wLabels = cfg.MultiplayerShowWorldPetLabels;
                    if (UiControls.SettingToggleRow("mp_wlabels",
                        L.T("Show pet name & level under nearby pets", "Mostrar nome e nível abaixo dos pets na área"), ref wLabels))
                    { cfg.MultiplayerShowWorldPetLabels = wLabels; cfg.Save(); }
                }

                var showParty = cfg.MultiplayerShowPartyPets;
                if (UiControls.SettingToggleRow("mp_party", L.T("Show Party pets as draggable HUDs", "Mostrar pets da Party livres na tela"), ref showParty))
                { cfg.MultiplayerShowPartyPets = showParty; cfg.Save(); }

                if (cfg.MultiplayerShowPartyPets)
                {
                    var pScale = cfg.MultiplayerPartyPetScale;
                    if (UiControls.SettingSliderRow("mp_pscale",
                        L.T("Party pets size", "Tamanho dos pets da Party"), ref pScale, 0.50f, 1.50f, "%.2fx"))
                    { cfg.MultiplayerPartyPetScale = pScale; cfg.Save(); }

                    var pLock = cfg.MultiplayerLockPartyPets;
                    if (UiControls.SettingToggleRow("mp_plock",
                        L.T("Lock Party pet positions", "Travar posição dos pets da Party"), ref pLock))
                    { cfg.MultiplayerLockPartyPets = pLock; cfg.Save(); }

                    var pTrans = cfg.MultiplayerTransparentPartyPets;
                    if (UiControls.SettingToggleRow("mp_ptrans",
                        L.T("Transparent Party pet background", "Fundo transparente nos pets da Party"), ref pTrans))
                    { cfg.MultiplayerTransparentPartyPets = pTrans; cfg.Save(); }

                    var pNames = cfg.MultiplayerShowPartyPetNames;
                    if (UiControls.SettingToggleRow("mp_pnames",
                        L.T("Show owner & pet name badge", "Mostrar nome do dono e do pet"), ref pNames))
                    { cfg.MultiplayerShowPartyPetNames = pNames; cfg.Save(); }

                    var hideDup = cfg.MultiplayerHideWorldPetForParty;
                    if (UiControls.SettingToggleRow("mp_hidedup",
                        L.T("Hide above-name pet for Party members", "Ocultar acima do nome para quem já está no HUD da Party"), ref hideDup))
                    { cfg.MultiplayerHideWorldPetForParty = hideDup; cfg.Save(); }
                }

                var remoteBubbles = cfg.MultiplayerShowRemoteSpeechBubbles;
                if (UiControls.SettingToggleRow("mp_bubbles",
                    L.T("Show speech bubbles from other players' pets", "Mostrar balões de fala dos pets de outros jogadores"), ref remoteBubbles,
                    L.T("Off by default to keep your screen clean.", "Desligado por padrão para manter sua tela limpa.")))
                { cfg.MultiplayerShowRemoteSpeechBubbles = remoteBubbles; cfg.Save(); }
            }
        }
        var mpCardMax = new Vector2(mpCardMin.X + ImGui.GetContentRegionAvail().X, ImGui.GetCursorScreenPos().Y - 10f);
        Plugin.Tutorial.RegisterTargetRect("settings_mp_card", mpCardMin, mpCardMax);

        Plugin.Tutorial.ScrollHereIfTargeted("settings_cloud_card");
        var cloudCardMin = ImGui.GetCursorScreenPos();
        using (UiCard.Begin(L.T("Cloud Save (Auto-Backup)", "Cloud Save (Backup na Nuvem)")))
        {
            var cloud = Plugin.CloudSave;
            var cloudEnabled = cfg.CloudSaveEnabled;
            if (UiControls.SettingToggleRow("cloud_save_enabled",
                L.T("Auto-backup pet progress to Cloud", "Salvar progresso do pet automaticamente na Nuvem"),
                ref cloudEnabled,
                L.T("Tied to your character ID. Automatically restores your pet if you format or switch PCs.",
                    "Vinculado ao ID do seu personagem. Restaura seu pet automaticamente se você formatar ou trocar de PC.")))
            {
                cfg.CloudSaveEnabled = cloudEnabled;
                cfg.Save();
            }

            string cloudStatus;
            Vector4 cloudCol;
            if (cloud.IsBusy)
            {
                cloudStatus = L.T("● Syncing with Cloud...", "● Sincronizando com a Nuvem...");
                cloudCol = Theme.YellowMain;
            }
            else if (!string.IsNullOrEmpty(cloud.LastError))
            {
                cloudStatus = L.T($"● {cloud.LastStatusEn} ({cloud.LastError})", $"● {cloud.LastStatusPt} ({cloud.LastError})");
                cloudCol = new Vector4(0.95f, 0.42f, 0.45f, 1f);
            }
            else if (cloud.LastSavedUtc.HasValue)
            {
                var mins = (int)Math.Max(0, (DateTime.UtcNow - cloud.LastSavedUtc.Value).TotalMinutes);
                var agoEn = mins == 0 ? "just now" : $"{mins}m ago";
                var agoPt = mins == 0 ? "agora há pouco" : $"há {mins} min";
                cloudStatus = L.T($"● Last backup: {agoEn}  •  {cloud.LastStatusEn}", $"● Último backup: {agoPt}  •  {cloud.LastStatusPt}");
                cloudCol = new Vector4(0.29f, 0.87f, 0.50f, 1f);
            }
            else if (!string.IsNullOrEmpty(cloud.LastStatusEn))
            {
                cloudStatus = "● " + L.T(cloud.LastStatusEn, cloud.LastStatusPt);
                cloudCol = new Vector4(0.29f, 0.87f, 0.50f, 1f);
            }
            else
            {
                cloudStatus = L.T("● Ready (backs up automatically every 15m and on logout)", "● Pronto (salva automaticamente a cada 15 min e ao deslogar)");
                cloudCol = Theme.TextMuted;
            }
            UiControls.InsetNote(cloudStatus, cloudCol);

            ImGui.Dummy(new Vector2(0, 2f));
            var btnW = MathF.Max(140f, (UiCard.InnerWidth - 10f) * 0.5f);
            ImGui.BeginDisabled(cloud.IsBusy || !PetCloudSaveService.HasValidIdentity);
            if (ImGui.Button(L.T("Save to Cloud Now", "Salvar na Nuvem Agora") + "##cloud_save_now", new Vector2(btnW, 30f)))
            {
                confirmCloudRestoreUntil = DateTime.MinValue;
                cloud.TriggerManualSave();
            }
            ImGui.SameLine(0, 10f);

            var confirmingRestore = DateTime.UtcNow < confirmCloudRestoreUntil;
            var restoreLabel = confirmingRestore
                ? L.T("Click again to overwrite local!", "Clique novamente para substituir local!")
                : L.T("Restore from Cloud", "Restaurar da Nuvem");
            if (confirmingRestore)
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.80f, 0.24f, 0.28f, 1f));
            if (ImGui.Button(restoreLabel + "##cloud_restore_now", new Vector2(btnW, 30f)))
            {
                if (confirmingRestore)
                {
                    confirmCloudRestoreUntil = DateTime.MinValue;
                    cloud.TriggerManualRestore();
                }
                else
                {
                    confirmCloudRestoreUntil = DateTime.UtcNow.AddSeconds(5);
                }
            }
            if (confirmingRestore)
                ImGui.PopStyleColor();
            ImGui.EndDisabled();
        }
        var cloudCardMax = new Vector2(cloudCardMin.X + ImGui.GetContentRegionAvail().X, ImGui.GetCursorScreenPos().Y - 10f);
        Plugin.Tutorial.RegisterTargetRect("settings_cloud_card", cloudCardMin, cloudCardMax);

        using (UiCard.Begin(L.T("Chat Commands", "Comandos de Chat")))
        {
            UiControls.InsetNote(
                "/petfrenzy  |  /pf  —  " + L.T("Open or close the PetFrenzy Dashboard", "Abre ou fecha o painel do PetFrenzy") + "\n" +
                "/pf hud  —  " + L.T("Toggle the floating Pet HUD on/off", "Liga ou desliga o HUD flutuante do Pet"),
                Theme.TextLight);
        }

        ImGui.EndChild();
    }

    private float aboutKittyPettedSec;
    private DateTime confirmCloudRestoreUntil = DateTime.MinValue;

    private void DrawAboutTab()
    {
        var avail = ImGui.GetContentRegionAvail();
        var leftW = Math.Clamp(avail.X * 0.30f, 210f, 260f);
        var canvasSz = MathF.Min(190f, leftW - 32f);
        var sim = Plugin.Sim;
        if (aboutKittyPettedSec > 0f)
            aboutKittyPettedSec = MathF.Max(0f, aboutKittyPettedSec - ImGui.GetIO().DeltaTime);

        ImGui.Dummy(new Vector2(0, 4f));
        var contentH = MathF.Max(120f, avail.Y - 6f);

        // Left: Special Mascot Tribute Card featuring Milly!
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14f, 14f));
        ImGui.BeginChild("##AboutMascotCard", new Vector2(leftW, contentH), true);

        var cardInnerW = ImGui.GetContentRegionAvail().X;
        var titleStr = L.T("The Muse of PetFrenzy ♥", "A Musa do PetFrenzy ♥");
        var subStr = L.T("Creator's real-life fluffy kitty!", "A gatinha real do criador!");
        var tSize = ImGui.CalcTextSize(titleStr);
        var sSize = ImGui.CalcTextSize(subStr);

        if (tSize.X < cardInnerW) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (cardInnerW - tSize.X) * 0.5f);
        ImGui.TextColored(Theme.YellowMain, titleStr);
        if (sSize.X < cardInnerW) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (cardInnerW - sSize.X) * 0.5f);
        ImGui.TextColored(Theme.TextMuted, subStr);

        ImGui.Dummy(new Vector2(0, 8f));
        var canvasPadX = MathF.Max(0f, (cardInnerW - canvasSz) * 0.5f);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + canvasPadX);

        var mascot = new PetStateData
        {
            Species = PetSpecies.FluffyKitty,
            Name = "Milly",
            IsHatched = true,
            Level = 100,
            EquippedAccessory = ChristmasDecor.IsChristmasEventActive ? PetAccessory.SantaHat : PetAccessory.None,
        };
        var mascotMood = aboutKittyPettedSec > 0f ? PetMood.Petted : PetMood.Happy;
        if (PetCanvasRenderer.DrawPetCanvas("##AboutKittyCanvas", mascot, mascotMood, sim.AnimTimeSec, 0f, canvasSz, interactive: true))
        {
            aboutKittyPettedSec = 3.2f;
        }

        ImGui.Dummy(new Vector2(0, 6f));
        var caption = aboutKittyPettedSec > 0f
            ? L.T("\"Purrrrr~ ♥ Thank you for playing!\"", "\"Ronron~ ♥ Obrigada por jogar!\"")
            : L.T("Click her for headpats! ♥", "Clique nela para fazer carinho! ♥");
        var capSize = ImGui.CalcTextSize(caption);
        if (capSize.X < cardInnerW) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (cardInnerW - capSize.X) * 0.5f);
        UiControls.TextWrappedColored(aboutKittyPettedSec > 0f ? Theme.PinkAccent : Theme.TextMuted, caption);

        ImGui.Dummy(new Vector2(0, 12f));
        ImGui.Separator();
        ImGui.Dummy(new Vector2(0, 10f));

        ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
        if (ImGui.Button(L.T("★  Replay Tutorial", "★  Rever Tutorial"), new Vector2(-1, 30f)))
        {
            Plugin.Tutorial.Start();
        }
        ImGui.PopStyleColor(2);

        ImGui.Dummy(new Vector2(0, 4f));
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.PurpleMain);
        if (ImGui.Button(L.T("◆  What's New / Changelog", "◆  Novidades / Changelog"), new Vector2(-1, 28f)))
        {
            Plugin.Instance.OpenChangelog();
        }
        ImGui.PopStyleColor();
        ImGui.EndChild();
        ImGui.PopStyleVar();

        ImGui.SameLine(0, 14f);

        // Right: Transparent scroll area so each FateFrenzy-style UiCard floats cleanly with contrast!
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.BeginChild("##AboutInfoScroll", new Vector2(avail.X - leftW - 14f, contentH), false);
        ImGui.PopStyleColor();

        using (UiCard.Begin(L.T("About PetFrenzy", "Sobre o PetFrenzy")))
        {
            ImGui.TextColored(Theme.TextWhite, "PetFrenzy — Eorzea Tamagotchi");
            ImGui.SameLine();
            ImGui.TextColored(Theme.YellowMain, $"v{Plugin.CurrentVersion}");
            ImGui.TextColored(Theme.TextMuted, L.T("Created with love by n0way02", "Criado com carinho por n0way02"));
            ImGui.Dummy(new Vector2(0, 6f));

            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + UiCard.InnerWidth);
            ImGui.TextUnformatted(L.T(
                "Animated Eorzea Tamagotchi for FFXIV with Live Multiplayer, 8-Player Co-op Mini-Bosses, all 43 Job weapons, and full Wardrobe customization.",
                "Tamagotchi animado de Eorzea para FFXIV com Multiplayer ao vivo, Mini-Bosses Co-op até 8 jogadores, armas das 43 jobs e Guarda-Roupa completo."));
            ImGui.PopTextWrapPos();
        }

        using (UiCard.Begin(L.T("Thank You! ♥", "Muito Obrigado! ♥")))
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + UiCard.InnerWidth);
            ImGui.TextColored(Theme.TextLight, L.T(
                "Thank you so much for using PetFrenzy and taking your little companion along on your adventures across Eorzea! If you enjoy my plugins and want to support future updates and new ideas, feel free to check out my website or buy me a coffee on Ko-fi.",
                "Muito obrigado por usar o PetFrenzy e levar seu mascote nas suas aventuras por Eorzea! Se você curte os meus plugins e quiser apoiar novas atualizações e projetos futuros, visite o meu site ou pague um café no Ko-fi."));
            ImGui.PopTextWrapPos();
        }

        using (UiCard.Begin(L.T("Official Links (Right-click to copy)", "Links Oficiais (Botão direito para copiar)")))
        {
            var innerW = UiCard.InnerWidth;
            var stackBtns = innerW < 410f;
            var btnW = stackBtns ? innerW : (innerW - 16f) / 3f;

            DrawLinkButton(L.T("★  Website", "★  Site Oficial"), "https://n0wayplugins.discloud.app",
                Theme.PurpleMain, Theme.PurpleBright, new Vector4(0.32f, 0.05f, 0.65f, 1.0f), btnW);
            if (!stackBtns) ImGui.SameLine(0, 8f);

            DrawLinkButton(L.T("♥  Ko-fi", "♥  Apoiar Ko-fi"), "https://ko-fi.com/n0way02",
                new Vector4(0.95f, 0.32f, 0.38f, 0.92f), new Vector4(1.00f, 0.44f, 0.49f, 1.00f), new Vector4(0.80f, 0.22f, 0.28f, 1.00f), btnW);
            if (!stackBtns) ImGui.SameLine(0, 8f);

            DrawLinkButton("◆  GitHub", "https://github.com/n0way02",
                new Vector4(0.20f, 0.08f, 0.38f, 1.0f), Theme.PurpleMain, Theme.PurpleBright, btnW);
        }

        ImGui.EndChild();
    }

    private static void DrawLinkButton(string label, string url, Vector4 col, Vector4 hover, Vector4 active, float width)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, col);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, active);
        if (ImGui.Button(label, new Vector2(width, 32f)))
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
        ImGui.PopStyleColor(3);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip($"{url}\n" + L.T("(Right-click to copy)", "(Botão direito para copiar)"));
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                ImGui.SetClipboardText(url);
        }
    }

    private void DrawCreatorDevTab()
    {
        if (!Plugin.Sim.IsCreatorCharacter()) return;
        var pet = Plugin.Config.Pet;
        var sim = Plugin.Sim;

        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.BeginChild("##CreatorDevScroll", ImGui.GetContentRegionAvail(), false);
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 4f));

        using (UiCard.Begin("★ Creator Sandbox / Debug Tools (Harumi Aoi Only)"))
        {
            UiControls.InsetNote(
                $"Level: {pet.Level}/100  •  XP: {pet.Xp}/{pet.XpForNextLevel}  •  Daily XP: {pet.DailyXpEarned} ({pet.CurrentXpMultiplier * 100f:F0}%)\n" +
                $"Coins: {pet.Coins:N0}  •  Hunger: {pet.Hunger:F1}%  •  Energy: {pet.Energy:F1}%  •  Happy: {pet.Happiness:F1}%\n" +
                $"Zero-Hunger Timer: {pet.ZeroHungerSeconds / 3600f:F2}h / 12.0h  •  Hibernating: {pet.IsHibernating}  •  Free Meal: {pet.HasFreeWakeupMeal}",
                Theme.YellowMain);
        }

        using (UiCard.Begin("Level, XP & Coins"))
        {
            if (ImGui.Button("+1 Lv", new Vector2(80f, 28f))) sim.DevAddLevels(1);
            ImGui.SameLine();
            if (ImGui.Button("+10 Lv", new Vector2(80f, 28f))) sim.DevAddLevels(10);
            ImGui.SameLine();
            if (ImGui.Button("Set Lv.100", new Vector2(96f, 28f))) sim.DevAddLevels(100);
            ImGui.SameLine();
            if (ImGui.Button("Reset Lv.1", new Vector2(96f, 28f))) sim.DevAddLevels(-100);

            if (ImGui.Button("+500 XP", new Vector2(90f, 28f))) sim.DevAddRawXp(500);
            ImGui.SameLine();
            if (ImGui.Button("+2,500 XP", new Vector2(96f, 28f))) sim.DevAddRawXp(2500);
            ImGui.SameLine();
            if (ImGui.Button("Reset Daily XP Cap", new Vector2(150f, 28f)))
            {
                pet.DailyXpEarned = 0;
                Plugin.Config.Save();
            }

            ImGui.Spacing();
            if (ImGui.Button("+500 Coins", new Vector2(105f, 28f))) sim.DevSetCoins(500, add: true);
            ImGui.SameLine();
            if (ImGui.Button("+5,000 Coins", new Vector2(115f, 28f))) sim.DevSetCoins(5000, add: true);
            ImGui.SameLine();
            if (ImGui.Button("+50,000 Coins", new Vector2(120f, 28f))) sim.DevSetCoins(50000, add: true);
            ImGui.SameLine();
            if (ImGui.Button("Set 0 Coins", new Vector2(100f, 28f))) sim.DevSetCoins(0, add: false);
        }

        using (UiCard.Begin("Needs, Time Skip & Hibernation"))
        {
            if (ImGui.Button("Hunger = 0%", new Vector2(110f, 28f))) { pet.Hunger = 0f; Plugin.Config.Save(); }
            ImGui.SameLine();
            if (ImGui.Button("Hunger = 100%", new Vector2(120f, 28f))) { pet.Hunger = 100f; pet.ZeroHungerSeconds = 0f; Plugin.Config.Save(); }
            ImGui.SameLine();
            if (ImGui.Button("Energy = 0%", new Vector2(110f, 28f))) { pet.Energy = 0f; Plugin.Config.Save(); }
            ImGui.SameLine();
            if (ImGui.Button("Energy = 100%", new Vector2(120f, 28f))) { pet.Energy = 100f; Plugin.Config.Save(); }

            if (ImGui.Button("Happy = 10%", new Vector2(110f, 28f))) { pet.Happiness = 10f; Plugin.Config.Save(); }
            ImGui.SameLine();
            if (ImGui.Button("Happy = 100%", new Vector2(120f, 28f))) { pet.Happiness = 100f; Plugin.Config.Save(); }

            ImGui.Spacing();
            if (ImGui.Button("Skip +8h Offline", new Vector2(130f, 28f))) sim.DevSimulateOfflineHours(8f);
            ImGui.SameLine();
            if (ImGui.Button("Skip +12h Offline", new Vector2(135f, 28f))) sim.DevSimulateOfflineHours(12f);
            ImGui.SameLine();
            if (ImGui.Button("Skip +16h Offline", new Vector2(135f, 28f))) sim.DevSimulateOfflineHours(16f);
            ImGui.SameLine();
            if (ImGui.Button("Skip +28h (Hibernate)", new Vector2(165f, 28f))) sim.DevSimulateOfflineHours(28f);

            ImGui.Spacing();
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.OrangeAccent);
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
            if (ImGui.Button("Force Hibernation Now", new Vector2(175f, 28f))) sim.DevForceHibernation();
            ImGui.PopStyleColor(2);
            ImGui.SameLine();
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.GreenAccent);
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
            if (ImGui.Button("Force Wake Up & Full", new Vector2(175f, 28f))) sim.DevForceWakeUp();
            ImGui.PopStyleColor(2);
        }

        using (UiCard.Begin("Cosmetics, Egg & Tutorial"))
        {
            if (ImGui.Button("Unlock All Cosmetics", new Vector2(165f, 28f))) sim.DevUnlockAllCosmetics();
            ImGui.SameLine();
            if (ImGui.Button("Lock All Cosmetics", new Vector2(155f, 28f))) sim.DevResetAllCosmetics();

            if (ImGui.Button("Turn Into Egg (0%)", new Vector2(165f, 28f)))
            {
                pet.IsHatched = false;
                pet.EggProgress = 0f;
                Plugin.Config.Save();
            }
            ImGui.SameLine();
            if (ImGui.Button("Hatch Instantly", new Vector2(155f, 28f)))
            {
                pet.IsHatched = true;
                pet.EggProgress = 100f;
                Plugin.Config.Save();
            }
            ImGui.SameLine();
            if (ImGui.Button("Reset & Run Tutorial", new Vector2(165f, 28f)))
            {
                Plugin.Config.TutorialCompleted = false;
                Plugin.Config.Save();
                Plugin.Tutorial.Start();
            }
        }

        ImGui.EndChild();
    }

    private static void DrawSupportSplitPill(string id, Vector2 size, string tooltipText, Action onPatreon, Action onKofi)
    {
        var pos = ImGui.GetCursorScreenPos();
        var halfH = MathF.Floor(size.Y * 0.5f);
        var botH = size.Y - halfH;
        var dl = ImGui.GetWindowDrawList();
        var rounding = MathF.Min(7f, halfH * 0.55f);

        ImGui.BeginGroup();
        var patreonClicked = ImGui.InvisibleButton($"##{id}_patreon", new Vector2(size.X, halfH));
        var patreonHovered = ImGui.IsItemHovered();
        var patreonActive = ImGui.IsItemActive();

        ImGui.SetCursorScreenPos(new Vector2(pos.X, pos.Y + halfH));
        var kofiClicked = ImGui.InvisibleButton($"##{id}_kofi", new Vector2(size.X, botH));
        var kofiHovered = ImGui.IsItemHovered();
        var kofiActive = ImGui.IsItemActive();
        ImGui.EndGroup();

        var patreonCol = patreonActive
            ? ImGui.GetColorU32(new Vector4(0.38f, 0.16f, 0.78f, 1f))
            : patreonHovered
                ? ImGui.GetColorU32(new Vector4(0.58f, 0.33f, 1.00f, 1f))
                : ImGui.GetColorU32(new Vector4(0.49f, 0.23f, 0.93f, 1f));

        var kofiCol = kofiActive
            ? ImGui.GetColorU32(new Vector4(0.84f, 0.70f, 0.04f, 1f))
            : kofiHovered
                ? ImGui.GetColorU32(new Vector4(1.00f, 0.90f, 0.30f, 1f))
                : ImGui.GetColorU32(new Vector4(0.96f, 0.82f, 0.09f, 1f));

        dl.AddRectFilled(pos, new Vector2(pos.X + size.X, pos.Y + halfH), patreonCol, rounding, ImDrawFlags.RoundCornersTop);
        dl.AddRectFilled(new Vector2(pos.X, pos.Y + halfH), new Vector2(pos.X + size.X, pos.Y + size.Y), kofiCol, rounding, ImDrawFlags.RoundCornersBottom);
        dl.AddLine(new Vector2(pos.X, pos.Y + halfH), new Vector2(pos.X + size.X, pos.Y + halfH), ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.22f)), 1f);

        var font = ImGui.GetFont();
        var fontSize = ImGui.GetFontSize() * 0.82f;
        var white = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 1f));
        var scaleRatio = fontSize / ImGui.GetFontSize();

        var pSize = ImGui.CalcTextSize("Patreon") * scaleRatio;
        dl.AddText(font, fontSize, new Vector2(pos.X + (size.X - pSize.X) * 0.5f, pos.Y + (halfH - pSize.Y) * 0.5f), white, "Patreon");

        var kSize = ImGui.CalcTextSize("Ko-Fi") * scaleRatio;
        var darkText = ImGui.GetColorU32(new Vector4(0.09f, 0.04f, 0.15f, 1f));
        dl.AddText(font, fontSize, new Vector2(pos.X + (size.X - kSize.X) * 0.5f, pos.Y + halfH + (botH - kSize.Y) * 0.5f), darkText, "Ko-Fi");

        if (patreonHovered || kofiHovered)
        {
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12f, 8f));
            ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 6f);
            ImGui.PushStyleColor(ImGuiCol.PopupBg, new Vector4(0.08f, 0.08f, 0.11f, 0.96f));
            ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(1f, 1f, 1f, 0.16f));
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(tooltipText);
            ImGui.EndTooltip();
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
        }

        if (patreonClicked) onPatreon();
        if (kofiClicked) onKofi();
    }

    private static void DrawStatBar(string label, float val, Vector4 col)
    {
        ImGui.TextColored(Theme.TextMuted, $"{label}: {val:F0}%");
        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, col);
        ImGui.ProgressBar(Math.Clamp(val / 100f, 0f, 1f), new Vector2(-1, 13f), string.Empty);
        ImGui.PopStyleColor();
    }
}
