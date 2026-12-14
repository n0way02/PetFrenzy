using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy.UI;

/// <summary>
/// Sleek RotationSolver-inspired "Update Notes / Changelog" modal with a live animated PetFrenzy
/// hero banner, version/update badges, Changelog + Credits tabs, collapsible version accordions,
/// opt-out checkbox, and centered pill dismiss button.
/// </summary>
public sealed class ChangelogWindow : Window
{
    private sealed record ChangeCategory(string Icon, string TitleEn, string TitlePt, Vector4 Tint, string[] ItemsEn, string[] ItemsPt);
    private sealed record ReleaseEntry(string Version, string TitleEn, string TitlePt, string DateEn, string DatePt, bool IsNew, ChangeCategory[] Categories);

    private static readonly ReleaseEntry[] Releases =
    [
        new(
            Version: "1.3.0.0",
            TitleEn: "Pet PvP Arena, Achievements & Sidebar Redesign!",
            TitlePt: "Arena PvP, Conquistas & Novo Visual com Sidebar!",
            DateEn: "Dec 14, 2026",
            DatePt: "14 Dez, 2026",
            IsNew: true,
            Categories:
            [
                new("⚔", "Pet PvP Arena (Turn-Based)", "Arena PvP por Turnos", new Vector4(0.62f, 0.14f, 0.34f, 0.50f),
                    [
                        "NEW TURN-BASED PET PVP: Battle Pokémon-style with a dedicated animated battle window, custom skill VFX (slashes, beams, explosions, shields & heals), HP/Shield/Ultimate bars, buffs/debuffs, floating damage numbers, and staggered turn pacing!",
                        "ALL 21 COMBAT JOBS: Your pet's Role (Tank, Physical DPS, Magical DPS, Healer), stats, and 4 signature FFXIV skills (e.g. Fell Cleave, Primal Rend, Xenoglossy, Hallowed Ground) adapt dynamically to the Job you have equipped!",
                        "3 WAYS TO FIGHT: Live Matchmaking Queue (with live searching count & estimated wait time), Private Friend Duels via Room Code, and Instant Arena battles against real player snapshots & Eorzean challengers!",
                    ],
                    [
                        "NOVO PET PVP POR TURNOS: Batalhe no estilo Pokémon com janela dedicada animada, efeitos visuais (VFX) das skills (cortes, feixes, explosões, escudos e curas), barras de HP/Escudo/Ultimate, buffs/debuffs, números flutuantes e ritmo natural de turnos!",
                        "TODAS AS 21 JOBS DE COMBATE: A Role do seu pet (Tank, DPS Físico, DPS Mágico, Healer), atributos e 4 skills icônicas do FFXIV (ex: Fell Cleave, Primal Rend, Xenoglossy, Hallowed Ground) mudam conforme a Job equipada!",
                        "3 MODOS DE LUTA: Matchmaking Ao Vivo (com jogadores buscando e estimativa de fila), Duelo Privado com amigos por Código de Sala e Arena instantânea contra pets reais e desafiantes de Eorzea!",
                    ]),
                new("★", "Achievements, Ultimates & Gear Rewards", "Conquistas, Ultimates & Recompensas", new Vector4(0.58f, 0.44f, 0.06f, 0.50f),
                    [
                        "52 ACHIEVEMENTS (INCLUDING ALL 7 ULTIMATE RAIDS!): Track milestones across Pet Care, In-Game FFXIV, all 7 Ultimates (UCoB, UWU, TEA, DSR, TOP, FRU & Dancing Mad), Party Mini-Bosses, and Pet PvP!",
                        "COSMETIC GEAR & TITLES: Unlock free Hats, Outfits/Wings, Ultimate Weapon Auras, and exclusive equippable Titles on major milestones — with animated unlock toast banners!",
                    ],
                    [
                        "52 CONQUISTAS (INCLUINDO AS 7 ULTIMATES!): Acompanhe metas de Cuidado com o Pet, No Jogo FFXIV, todas as 7 Ultimates (UCoB, UWU, TEA, DSR, TOP, FRU e Dancing Mad), Mini-Bosses em grupo e Pet PvP!",
                        "ROUPAS, CHAPÉUS, AURAS & TÍTULOS: Desbloqueie de graça Chapéus, Roupas/Asas, Auras de Armas Ultimate e Títulos exclusivos nos marcos especiais — com toast animado ao desbloquear!",
                    ]),
                new("◆", "Sidebar UI Redesign", "Novo Design com Sidebar", new Vector4(0.39f, 0.16f, 0.78f, 0.44f),
                    [
                        "Brand-new FateFrenzy-inspired layout with a grouped left navigation sidebar, themed royal-purple title bar, cleaner top bar, page headers, and refined card alignment across every screen!",
                        "Updated Milly's interactive tutorial with new spotlight steps for PvP Arena & Achievements.",
                    ],
                    [
                        "Novo layout inspirado no FateFrenzy com menu lateral agrupado, barra de título roxa na cor do plugin, top bar limpa, cabeçalhos por página e alinhamento refinado em todas as telas!",
                        "Tutorial interativo da Milly atualizado com novos passos para Arena PvP e Conquistas.",
                    ]),
            ]),

        new(
            Version: "1.2.1.0",
            TitleEn: "Cloud Save & Faster Update Alerts",
            TitlePt: "Cloud Save & Alertas Rápidos de Update",
            DateEn: "Nov 30, 2026",
            DatePt: "30 Nov, 2026",
            IsNew: false,
            Categories:
            [
                new("★", "Cloud Save", "Backup na Nuvem", new Vector4(0.14f, 0.48f, 0.52f, 0.48f),
                    [
                        "NEW CLOUD SAVE: Your companion's progress is now automatically backed up to the Cloud (tied to your character ID) every 15 minutes and on logout!",
                        "AUTO-RESTORE: Format Windows or switch PCs without losing anything — PetFrenzy automatically detects a fresh save and restores your pet, level, coins & cosmetics!",
                        "Manual 'Save to Cloud Now' & 'Restore from Cloud' buttons added in HUD & Settings (+ new step in Milly's tutorial).",
                    ],
                    [
                        "NOVO CLOUD SAVE: O progresso do seu pet agora é salvo automaticamente na Nuvem (vinculado ao ID do seu personagem) a cada 15 minutos e ao deslogar!",
                        "RESTAURAÇÃO AUTOMÁTICA: Formatou o PC ou trocou de máquina? O PetFrenzy detecta o save zerado e restaura seu pet, nível, moedas e cosméticos sozinho!",
                        "Botões manuais 'Salvar na Nuvem Agora' e 'Restaurar da Nuvem' adicionados em HUD & Settings (+ novo passo no tutorial da Milly).",
                    ]),
                new("◆", "Improvements", "Melhorias", new Vector4(0.39f, 0.16f, 0.78f, 0.40f),
                    [
                        "Update checker now checks every 2 minutes in the background (zero FPS impact) so your pet notifies you right away when a new version drops!",
                    ],
                    [
                        "Verificador de atualizações agora checa a cada 2 minutos em segundo plano (zero impacto no FPS) para o seu pet te avisar bem rápido quando sair versão nova!",
                    ]),
            ]),

        new(
            Version: "1.2.0.0",
            TitleEn: "Starlight Christmas Event — Rescue Santa!",
            TitlePt: "Evento de Natal — Salve o Papai Noel!",
            DateEn: "Nov 29, 2026",
            DatePt: "29 Nov, 2026",
            IsNew: true,
            Categories:
            [
                new("★", "Christmas Event", "Evento de Natal", new Vector4(0.72f, 0.14f, 0.22f, 0.50f),
                    [
                        "NEW EVENT BOSS: Lv.30 Frost Krampus kidnapped Santa Claus! Summon him in 'Social & Boss' (Solo or up to 8 players) to shatter the ice cage and rescue Santa!",
                        "EXCLUSIVE REWARD: Rescuing Santa for the first time permanently unlocks the 'Starlight Santa Hat' for your pet! You can replay the boss anytime to help friends.",
                        "Festive Christmas UI makeover: drifting snowflakes, twinkling fairy lights, snowy card caps with icicles & holly, and Santa Hats on Milly & all banner pets!",
                        "Cleaner decluttered Dashboard across all tabs & fixed-height Boss Cast bar so skill buttons never shift during combat!",
                    ],
                    [
                        "NOVO BOSS DE EVENTO: Lv.30 Krampus Gélido sequestrou o Papai Noel! Invoque em 'Social & Boss' (Solo ou até 8 jogadores) para quebrar a jaula de gelo e salvá-lo!",
                        "RECOMPENSA EXCLUSIVA: Salvar o Papai Noel pela primeira vez desbloqueia o 'Gorro de Natal' exclusivo para o seu pet! Você pode repetir o boss quando quiser para ajudar amigos.",
                        "Decoração especial de Natal: flocos de neve caindo no plugin, pisca-pisca, neve e pingentes de gelo nos cards e Gorro de Natal na Milly e em todos os pets do Changelog!",
                        "Interface do painel mais limpa em todas as abas e barra de Cast do Boss com altura fixa para os botões nunca saírem do lugar!",
                    ]),
            ]),

        new(
            Version: "1.1.1.7",
            TitleEn: "Police Cap & New Update Notes",
            TitlePt: "Quepe de Policial & Novo Changelog",
            DateEn: "Nov 29, 2026",
            DatePt: "29 Nov, 2026",
            IsNew: true,
            Categories:
            [
                new("★", "New Features", "Novidades", new Vector4(0.39f, 0.16f, 0.78f, 0.40f),
                    [
                        "Added the Police Officer Cap hat in the Shop (Lv. 15 — 850 Coins) with golden badge & visor!",
                        "Redesigned the Update Notes window with a live animated hero banner, collapsible version history & Credits tab.",
                    ],
                    [
                        "Adicionado o chapéu Quepe de Policial na Loja (Lv. 15 — 850 Moedas) com distintivo dourado e viseira!",
                        "Janela de Notas de Atualização redesenhada com banner animado ao vivo, histórico expansível por versão e aba Créditos.",
                    ]),
            ]),

        new(
            Version: "1.1.1.6",
            TitleEn: "Instance Crash Hotfix",
            TitlePt: "Correção de Crash em Instâncias",
            DateEn: "Nov 29, 2026",
            DatePt: "29 Nov, 2026",
            IsNew: true,
            Categories:
            [
                new("!", "Fixes", "Correções", new Vector4(0.68f, 0.16f, 0.24f, 0.42f),
                    [
                        "Fixed a crash when a nearby PetFrenzy player zoned out or entered an instance (live O(1) ObjectTable index lookup).",
                        "Kept 100% of the v1.1.1.5 FPS improvements with zero dangling native pointers.",
                    ],
                    [
                        "Corrigido crash quando um jogador próximo com PetFrenzy saía da área ou entrava em instância (lookup ao vivo O(1) no ObjectTable).",
                        "Mantidos 100% dos ganhos de FPS da v1.1.1.5 sem nenhum ponteiro nativo em cache.",
                    ]),
            ]),

        new(
            Version: "1.1.1.5",
            TitleEn: "Major FPS & Performance Boost",
            TitlePt: "Grande Otimização de FPS",
            DateEn: "Nov 28, 2026",
            DatePt: "28 Nov, 2026",
            IsNew: false,
            Categories:
            [
                new("◆", "Performance", "Performance", new Vector4(0.14f, 0.50f, 0.42f, 0.42f),
                    [
                        "Batched GPU draw calls (-80%+) by unifying fullscreen clip-rect switches per pet.",
                        "Added 300ms ObjectTable cache and configurable 'Max nearby pets shown (FPS)' slider (default 12) for crowded cities.",
                        "Eliminated per-frame string/list allocations and throttled background simulation to 4 Hz while keeping 60-144 FPS animations.",
                    ],
                    [
                        "Unificação de draw calls na GPU (-80%+) reduzindo trocas de clip-rect por pet.",
                        "Cache de 300ms do ObjectTable + novo slider 'Máx. de pets na área (FPS)' (padrão 12) para cidades cheias.",
                        "Eliminadas alocações por frame e simulação de fundo otimizada para 4 Hz mantendo animações a 60-144 FPS.",
                    ]),
            ]),

        new(
            Version: "1.1.1.0",
            TitleEn: "Deviruchi & 8-Player Co-op Mini-Bosses",
            TitlePt: "Deviruchi & Mini-Bosses Co-op (8 Jogadores)",
            DateEn: "Nov 27, 2026",
            DatePt: "27 Nov, 2026",
            IsNew: false,
            Categories:
            [
                new("★", "New Features", "Novidades", new Vector4(0.39f, 0.16f, 0.78f, 0.40f),
                    [
                        "New companion: Deviruchi (with flapping bat wings, spade tail, little trident & 'Dark Trident Pierce' special)!",
                        "8-Player Co-op Mini-Boss Arena (Lv.20 Jumbo Cactuar, Lv.45 King Moggle Mog, Lv.70 King Behemoth, Lv.95 Ultima Chibi).",
                        "Level-scaled Pet Party HP, telegraphed Boss Casts, + Heal & Shield skill, Shared FFXIV Limit Break & Zone Invites via Pet Speech Bubbles!",
                        "Live Petting & Gifting friends' pets, 4-per-row Egg Nursery grid, and Pet speech-bubble alerts for new plugin updates.",
                    ],
                    [
                        "Novo mascote: Deviruchi (com asinhas de morcego, cauda de diabinho, tridente e especial 'Tridente Sombrio')!",
                        "Arena de Mini-Bosses Co-op até 8 jogadores (Lv.20 Cactuar Gigante, Lv.45 Rei Moggle Mog, Lv.70 Rei Behemoth, Lv.95 Ultima Chibi).",
                        "HP dos Pets escalável por nível, Casts do Boss, skill + Cura & Escudo, Limit Break compartilhado e Convites na Área via balão do Pet!",
                        "Carinhos e Presentes ao vivo nos pets dos amigos, Chocadeira em 4 por linha e aviso de novas versões no balão do Pet.",
                    ]),
            ]),
    ];

    private static readonly PetStateData BannerCarby = new() { Species = PetSpecies.Carbuncle, IsHatched = true, Level = 50, EquippedAccessory = PetAccessory.SantaHat };
    private static readonly PetStateData BannerMilly = new() { Species = PetSpecies.FluffyKitty, IsHatched = true, Level = 100, EquippedAccessory = PetAccessory.SantaHat };
    private static readonly PetStateData BannerCopDog = new() { Species = PetSpecies.ShepherdDog, IsHatched = true, Level = 50, EquippedAccessory = PetAccessory.SantaHat, EquippedOutfit = PetOutfit.RedNecktie };
    private static readonly PetStateData BannerDevi = new() { Species = PetSpecies.Deviruchi, IsHatched = true, Level = 50, EquippedAccessory = PetAccessory.SantaHat };

    private readonly HashSet<string> expandedVersions = new(StringComparer.Ordinal) { Releases[0].Version };
    private int activeTab; // 0 = Changelog, 1 = Credits
    private int resetScrollFrames;

    public ChangelogWindow()
        : base($"PetFrenzy — Update Notes###PetFrenzyChangelog",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        Size = new Vector2(560f, 600f);
        SizeCondition = ImGuiCond.Always;
        IsOpen = false;
    }

    public override void OnOpen()
    {
        resetScrollFrames = 2;
        activeTab = 0;
        expandedVersions.Clear();
        expandedVersions.Add(Releases[0].Version);
    }

    public override void OnClose()
    {
        MarkSeen();
    }

    public override void PreDraw()
    {
        var vp = ImGui.GetMainViewport();
        var center = vp.WorkPos + vp.WorkSize * 0.5f;
        ImGui.SetNextWindowPos(center, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
    }

    public static void MarkSeen()
    {
        var cfg = Plugin.Config;
        if (!string.Equals(cfg.LastSeenChangelogVersion, Plugin.CurrentVersion, StringComparison.Ordinal))
        {
            cfg.LastSeenChangelogVersion = Plugin.CurrentVersion;
            cfg.Save();
        }
    }

    public override void Draw()
    {
        var cfg = Plugin.Config;
        var sim = Plugin.Sim;
        var t = sim.AnimTimeSec;

        var pushedColors = Theme.PushTheme();
        var pushedVars = Theme.PushStyleVars();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 14f);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.075f, 0.020f, 0.140f, 0.98f));
        ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(0.58f, 0.34f, 0.94f, 0.65f));

        try
        {
            var winW = ImGui.GetWindowSize().X;
            var dl = ImGui.GetWindowDrawList();

            // ── 1. TOP COSMIC ANIMATED HERO BANNER (RSR-style full-bleed header!) ──
            const float bannerH = 132f;
            var bMin = ImGui.GetCursorScreenPos();
            var bMax = bMin + new Vector2(winW, bannerH);

            // Multi-stop cosmic purple -> twilight magenta gradient backdrop
            dl.AddRectFilledMultiColor(
                bMin,
                bMax,
                Theme.Rgba(0.18f, 0.04f, 0.38f, 1f),
                Theme.Rgba(0.32f, 0.08f, 0.52f, 1f),
                Theme.Rgba(0.12f, 0.03f, 0.24f, 1f),
                Theme.Rgba(0.08f, 0.02f, 0.16f, 1f));

            // Decorative subtle cosmic rings + twinkling stars
            dl.AddCircle(bMin + new Vector2(winW * 0.22f, bannerH * 0.45f), 58f, Theme.Rgba(1f, 0.90f, 0.25f, 0.12f), 32, 1.5f);
            dl.AddCircle(bMin + new Vector2(winW * 0.74f, bannerH * 0.35f), 46f, Theme.Rgba(0.42f, 0.85f, 1.0f, 0.14f), 28, 1.4f);
            for (var s = 0; s < 14; s++)
            {
                var sx = bMin.X + ((s * 83 + 29) % (int)(winW - 24)) + 12f;
                var sy = bMin.Y + ((s * 47 + 15) % (int)(bannerH - 36)) + 10f;
                var tw = 0.35f + 0.65f * MathF.Abs(MathF.Sin(t * 2.2f + s * 1.1f));
                dl.AddCircleFilled(new Vector2(sx, sy), (s % 3 == 0 ? 2.2f : 1.4f), Theme.Rgba(1f, 0.95f, 0.60f, 0.65f * tw));
            }

            // 4 Live Animated Pets celebrating in the hero banner (all wearing festive Santa Hats!)
            PetCanvasRenderer.DrawPetInDrawList(dl, bMin + new Vector2(24f, 36f), BannerCarby, PetMood.Happy, t, 0f, 78f, unclipFullScreen: false);
            PetCanvasRenderer.DrawPetInDrawList(dl, bMin + new Vector2(114f, 30f), BannerMilly, PetMood.Celebrating, t + 0.5f, 0f, 84f, unclipFullScreen: false);
            PetCanvasRenderer.DrawPetInDrawList(dl, bMin + new Vector2(208f, 34f), BannerCopDog, PetMood.Cheering, t + 1.0f, 0f, 82f, unclipFullScreen: false);
            PetCanvasRenderer.DrawPetInDrawList(dl, bMin + new Vector2(302f, 36f), BannerDevi, PetMood.Happy, t + 1.5f, 0f, 80f, unclipFullScreen: false);

            // Festive twinkling fairy lights along top of hero banner!
            ChristmasDecor.DrawFairyLightsGarland(dl, bMin + new Vector2(6f, 2f), winW - 134f, t);

            // Bottom gradient fade into body + Stylized PETFRENZY brand mark on bottom-right
            dl.AddRectFilledMultiColor(
                new Vector2(bMin.X, bMax.Y - 36f),
                bMax,
                Theme.Rgba(0.075f, 0.020f, 0.140f, 0.00f),
                Theme.Rgba(0.075f, 0.020f, 0.140f, 0.00f),
                Theme.Rgba(0.075f, 0.020f, 0.140f, 0.98f),
                Theme.Rgba(0.075f, 0.020f, 0.140f, 0.98f));

            dl.AddText(new Vector2(bMax.X - 152f, bMax.Y - 38f), Theme.ColU32(Theme.YellowMain), "★ PETFRENZY");
            dl.AddText(new Vector2(bMax.X - 152f, bMax.Y - 21f), Theme.Rgba(0.86f, 0.80f, 0.96f, 0.85f), "EORZEA TAMAGOTCHI");

            // Top-right floating glass action pill (EN/PT | ♥ | ×) — just like RSR!
            var pillW = 114f;
            var pillH = 26f;
            var pillMin = new Vector2(bMax.X - pillW - 12f, bMin.Y + 10f);
            dl.AddRectFilled(pillMin, pillMin + new Vector2(pillW, pillH), Theme.Rgba(0.06f, 0.01f, 0.12f, 0.82f), 13f);
            dl.AddRect(pillMin, pillMin + new Vector2(pillW, pillH), Theme.Rgba(1f, 1f, 1f, 0.18f), 13f);

            ImGui.SetCursorScreenPos(pillMin + new Vector2(6f, 3f));
            ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 1f, 1f, 0.16f));
            if (ImGui.SmallButton(cfg.Language == "pt" ? "PT##ChgLang" : "EN##ChgLang"))
            {
                cfg.Language = cfg.Language == "pt" ? "en" : "pt";
                cfg.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(L.T("Switch language (EN / PT-BR)", "Trocar idioma (EN / PT-BR)"));

            ImGui.SameLine(0, 4f);
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.PinkAccent);
            if (ImGui.SmallButton("♥##ChgKofi"))
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://ko-fi.com/n0way02") { UseShellExecute = true }); }
                catch { /* ignore */ }
            }
            ImGui.PopStyleColor();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(L.T("Support on Ko-fi ♥", "Apoiar no Ko-fi ♥"));

            ImGui.SameLine(0, 4f);
            if (ImGui.SmallButton("×##ChgClose"))
            {
                MarkSeen();
                IsOpen = false;
            }
            ImGui.PopStyleColor(2);

            // Advance cursor cleanly below the hero banner
            ImGui.SetCursorScreenPos(new Vector2(bMin.X, bMax.Y));
            ImGui.Dummy(new Vector2(winW, 6f));

            // ── 2. PLUGIN HEADER STRIP (Title + Update Notes + Version & Updates Pills) ──
            const float sidePad = 16f;
            var contentW = winW - sidePad * 2f;
            ImGui.SetCursorPosX(sidePad);

            var hdrStart = ImGui.GetCursorScreenPos();
            ImGui.BeginGroup();
            ImGui.TextColored(Theme.TextWhite, "PetFrenzy");
            ImGui.SameLine(0, 8f);
            ImGui.TextColored(Theme.PinkAccent, L.T("Update Notes", "Notas de Atualização"));
            ImGui.TextColored(Theme.YellowMain, L.T("★ What's New", "★ Novidades"));
            ImGui.SameLine(0, 8f);
            ImGui.TextColored(Theme.TextMuted, L.T(Releases[0].TitleEn, Releases[0].TitlePt));
            ImGui.EndGroup();

            // Right-aligned version pill + green updates badge (just like RSR!)
            var verTxt = $"● v{Plugin.CurrentVersion}";
            var newCount = 0;
            foreach (var r in Releases) if (r.IsNew) newCount++;
            var updTxt = L.T($"★ {newCount} new updates", $"★ {newCount} novidades");
            var verW = ImGui.CalcTextSize(verTxt).X + 18f;
            var updW = ImGui.CalcTextSize(updTxt).X + 18f;
            var badgeH = 22f;
            var rightEdge = hdrStart.X + contentW;

            var updMin = new Vector2(rightEdge - updW, hdrStart.Y + 4f);
            dl.AddRectFilled(updMin, updMin + new Vector2(updW, badgeH), Theme.Rgba(0.14f, 0.56f, 0.32f, 0.90f), 11f);
            dl.AddRect(updMin, updMin + new Vector2(updW, badgeH), Theme.Rgba(0.35f, 0.92f, 0.58f, 0.65f), 11f);
            dl.AddText(updMin + new Vector2(9f, 3f), Theme.ColU32(Theme.TextWhite), updTxt);

            var verMin = new Vector2(updMin.X - verW - 8f, hdrStart.Y + 4f);
            dl.AddRectFilled(verMin, verMin + new Vector2(verW, badgeH), Theme.Rgba(0.24f, 0.08f, 0.42f, 0.95f), 11f);
            dl.AddRect(verMin, verMin + new Vector2(verW, badgeH), Theme.Rgba(0.75f, 0.48f, 0.98f, 0.55f), 11f);
            dl.AddText(verMin + new Vector2(9f, 3f), Theme.ColU32(Theme.YellowMain), verTxt);

            ImGui.Dummy(new Vector2(0, 8f));

            // ── 3. TWO-TAB UNDERLINE BAR (Changelog | Credits) ──
            var tabOrigin = new Vector2(bMin.X + sidePad, ImGui.GetCursorScreenPos().Y);
            var halfW = contentW * 0.5f;
            const float tabH = 30f;

            ImGui.SetCursorScreenPos(tabOrigin);
            ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 1f, 1f, 0.06f));
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(1f, 1f, 1f, 0.10f));

            ImGui.PushStyleColor(ImGuiCol.Text, activeTab == 0 ? Theme.TextWhite : Theme.TextMuted);
            if (ImGui.Button(L.T("≡  Changelog##TabChg", "≡  Changelog##TabChg"), new Vector2(halfW, tabH)))
            {
                activeTab = 0;
                resetScrollFrames = 1;
            }
            ImGui.PopStyleColor();

            ImGui.SameLine(0, 0);
            ImGui.PushStyleColor(ImGuiCol.Text, activeTab == 1 ? Theme.TextWhite : Theme.TextMuted);
            if (ImGui.Button(L.T("♥  Credits##TabCred", "♥  Créditos##TabCred"), new Vector2(halfW, tabH)))
            {
                activeTab = 1;
                resetScrollFrames = 1;
            }
            ImGui.PopStyleColor(4);

            // Base divider line + active tab glowing accent underline
            var lineY = tabOrigin.Y + tabH;
            dl.AddLine(new Vector2(tabOrigin.X, lineY), new Vector2(tabOrigin.X + contentW, lineY), Theme.Rgba(1f, 1f, 1f, 0.12f), 1.0f);
            var activeMinX = activeTab == 0 ? tabOrigin.X : tabOrigin.X + halfW;
            dl.AddLine(new Vector2(activeMinX, lineY), new Vector2(activeMinX + halfW, lineY), Theme.ColU32(Theme.YellowMain), 2.5f);

            ImGui.Dummy(new Vector2(0, 8f));

            // ── 4. SCROLLABLE CONTENT AREA (Always opens scrolled cleanly to top!) ──
            var footerReserve = 96f;
            var scrollH = MathF.Max(140f, ImGui.GetContentRegionAvail().Y - footerReserve);
            ImGui.SetCursorPosX(sidePad);
            ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
            ImGui.BeginChild("##ChangelogScroll", new Vector2(contentW, scrollH), false);
            ImGui.PopStyleColor();

            if (resetScrollFrames > 0)
            {
                ImGui.SetScrollY(0f);
                resetScrollFrames--;
            }

            if (activeTab == 0)
                DrawChangelogAccordionList(ImGui.GetContentRegionAvail().X);
            else
                DrawCreditsTab(ImGui.GetContentRegionAvail().X, t);

            ImGui.EndChild();

            // ── 5. FOOTER: Opt-out checkbox + Centered RSR-style Pill Button ("✓ Got it!") ──
            ImGui.Dummy(new Vector2(0, 4f));
            var optLabel = L.T(
                "Don't show automatically on future updates##ChgOptOut",
                "Não mostrar automaticamente nas próximas atualizações##ChgOptOut");
            var optVisLabel = optLabel.Split("##")[0];
            var optW = ImGui.CalcTextSize(optVisLabel).X + 28f;
            ImGui.SetCursorPosX(MathF.Max(sidePad, (winW - optW) * 0.5f));
            var dontAutoShow = !cfg.AutoShowChangelogOnUpdate;
            if (ImGui.Checkbox(optLabel, ref dontAutoShow))
            {
                cfg.AutoShowChangelogOnUpdate = !dontAutoShow;
                cfg.Save();
            }

            ImGui.Dummy(new Vector2(0, 4f));
            const float okW = 190f;
            ImGui.SetCursorPosX((winW - okW) * 0.5f);
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 16f);
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 0.95f, 0.42f, 1f));
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
            if (ImGui.Button(L.T("✓  Got it!", "✓  Entendi!"), new Vector2(okW, 32f)))
            {
                MarkSeen();
                IsOpen = false;
            }
            ImGui.PopStyleColor(3);
            ImGui.PopStyleVar();

            // Gentle drifting Christmas snowfall across the Update Notes window!
            ChristmasDecor.DrawSnowfall(dl, ImGui.GetWindowPos(), ImGui.GetWindowSize(), t, count: 32);
        }
        finally
        {
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
            ImGui.PopStyleVar(pushedVars);
            ImGui.PopStyleColor(pushedColors);
        }
    }

    private void DrawChangelogAccordionList(float width)
    {
        var dl = ImGui.GetWindowDrawList();

        for (var i = 0; i < Releases.Length; i++)
        {
            var rel = Releases[i];
            var isOpen = expandedVersions.Contains(rel.Version);

            if (i > 0) ImGui.Dummy(new Vector2(0, 6f));

            var cardMin = ImGui.GetCursorScreenPos();
            const float hdrH = 36f;

            // Clickable header row
            ImGui.InvisibleButton($"##RelHdr_{rel.Version}", new Vector2(width, hdrH));
            var hovered = ImGui.IsItemHovered();
            if (hovered) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
            {
                if (!expandedVersions.Remove(rel.Version))
                    expandedVersions.Add(rel.Version);
                isOpen = expandedVersions.Contains(rel.Version);
            }

            var hdrBg = hovered
                ? Theme.Rgba(0.18f, 0.06f, 0.34f, 0.95f)
                : Theme.Rgba(0.13f, 0.04f, 0.25f, 0.92f);
            dl.AddRectFilled(cardMin, cardMin + new Vector2(width, hdrH), hdrBg, 8f);
            dl.AddRect(cardMin, cardMin + new Vector2(width, hdrH),
                isOpen ? Theme.Rgba(0.75f, 0.50f, 0.98f, 0.55f) : Theme.Rgba(1f, 1f, 1f, 0.14f), 8f);

            // Header left: ★ vX.X.X.X - Title + [New] green pill
            var titleStr = $"★  v{rel.Version} - {L.T(rel.TitleEn, rel.TitlePt)}";
            var textY = cardMin.Y + (hdrH - ImGui.GetTextLineHeight()) * 0.5f;
            dl.AddText(new Vector2(cardMin.X + 12f, textY), Theme.ColU32(Theme.YellowMain), titleStr);

            if (rel.IsNew)
            {
                var tW = ImGui.CalcTextSize(titleStr).X;
                var newPos = new Vector2(cardMin.X + 20f + tW, cardMin.Y + 9f);
                var newStr = L.T("New", "Novo");
                var nW = ImGui.CalcTextSize(newStr).X + 12f;
                dl.AddRectFilled(newPos, newPos + new Vector2(nW, 18f), Theme.Rgba(0.15f, 0.58f, 0.34f, 0.92f), 9f);
                dl.AddText(newPos + new Vector2(6f, 1.5f), Theme.ColU32(Theme.TextWhite), newStr);
            }

            // Header right: Date + chevron (v / >)
            var dateStr = $"{L.T(rel.DateEn, rel.DatePt)}   {(isOpen ? "v" : ">")}";
            var dW = ImGui.CalcTextSize(dateStr).X;
            dl.AddText(new Vector2(cardMin.X + width - dW - 12f, textY), Theme.ColU32(Theme.TextMuted), dateStr);

            if (!isOpen) continue;

            // Expanded body card with colored category headers & bullet points!
            ImGui.Dummy(new Vector2(0, 3f));
            var bodyMin = ImGui.GetCursorScreenPos();
            ImGui.BeginGroup();
            ImGui.Dummy(new Vector2(width, 4f));

            foreach (var cat in rel.Categories)
            {
                // Colored category strip
                var stripMin = new Vector2(bodyMin.X + 10f, ImGui.GetCursorScreenPos().Y);
                var stripW = width - 20f;
                const float stripH = 24f;
                dl.AddRectFilled(stripMin, stripMin + new Vector2(stripW, stripH), Theme.ColU32(cat.Tint), 6f);
                dl.AddText(stripMin + new Vector2(10f, 4f), Theme.ColU32(Theme.TextWhite), $"{cat.Icon}  {L.T(cat.TitleEn, cat.TitlePt)}");
                ImGui.Dummy(new Vector2(width, stripH + 4f));

                var items = L.IsPt ? cat.ItemsPt : cat.ItemsEn;
                foreach (var item in items)
                {
                    ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 14f);
                    ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - 28f);
                    ImGui.TextColored(Theme.TextLight, $"•  {item}");
                    ImGui.PopTextWrapPos();
                    ImGui.Dummy(new Vector2(0, 2f));
                }
                ImGui.Dummy(new Vector2(0, 4f));
            }
            ImGui.EndGroup();

            var bodyMax = new Vector2(bodyMin.X + width, ImGui.GetCursorScreenPos().Y + 2f);
            dl.AddRect(bodyMin, bodyMax, Theme.Rgba(0.75f, 0.50f, 0.98f, 0.28f), 8f);
        }
    }

    private static void DrawCreditsTab(float width, float t)
    {
        using (UiCard.Begin(L.T("Created with Love ♥", "Criado com Carinho ♥")))
        {
            ImGui.TextColored(Theme.YellowMain, "PetFrenzy — Eorzea Tamagotchi");
            ImGui.TextColored(Theme.TextMuted, L.T("Author: n0way02  •  Muse: Milly (the creator's fluffy kitty!)", "Autor: n0way02  •  Musa: Milly (a gatinha real do criador!)"));
            ImGui.Dummy(new Vector2(0, 6f));
            UiControls.TextWrappedColored(Theme.TextLight, L.T(
                "Thank you so much for playing with PetFrenzy, sharing your pets in cities & parties, and battling Co-op Mini-Bosses together! Every single bit of feedback helps make the plugin better.",
                "Muito obrigado por usar o PetFrenzy, mostrar seus pets nas cidades e parties e derrotar Mini-Bosses Co-op juntos! Cada feedback ajuda a deixar o plugin cada vez melhor."));
        }

        using (UiCard.Begin(L.T("Community & Support", "Comunidade & Apoio")))
        {
            var btnW = (UiCard.InnerWidth - 8f) * 0.5f;
            if (ImGui.Button(L.T("★  Official Website", "★  Site Oficial"), new Vector2(btnW, 30f)))
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://n0wayplugins.discloud.app") { UseShellExecute = true }); }
                catch { /* ignore */ }
            }
            ImGui.SameLine(0, 8f);
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.92f, 0.30f, 0.38f, 1f));
            if (ImGui.Button(L.T("♥  Support on Ko-fi", "♥  Apoiar no Ko-fi"), new Vector2(btnW, 30f)))
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://ko-fi.com/n0way02") { UseShellExecute = true }); }
                catch { /* ignore */ }
            }
            ImGui.PopStyleColor();
        }
    }
}
