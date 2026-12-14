using System;
using System.Collections.Generic;

namespace PetFrenzy.Models;

public enum AchievementCategory
{
    PetCare = 0,
    InGame = 1,
    Ultimate = 2,
    MiniBoss = 3,
    PvP = 4,
}

public sealed record AchievementDef(
    string Id,
    AchievementCategory Category,
    string NameEn,
    string NamePt,
    string DescEn,
    string DescPt,
    int Target,
    int RewardCoins,
    int RewardXp,
    string RewardTitleEn,
    string RewardTitlePt,
    Func<PetStateData, int> Progress,
    PetAccessory? RewardHat = null,
    PetOutfit? RewardOutfit = null,
    WeaponSkin? RewardWeaponSkin = null);

public static class AchievementCatalog
{
    public static readonly IReadOnlyList<AchievementDef> All =
    [
        // ══════════════════════ PET & CARE (13) ══════════════════════
        new("pet_hatch", AchievementCategory.PetCare,
            "First Heartbeat", "Primeiro Batimento",
            "Hatch your first companion egg.", "Choque o ovo do seu primeiro pet.",
            1, 40, 80, "", "",
            p => p.IsHatched ? 1 : 0),

        new("pet_lv10", AchievementCategory.PetCare,
            "Growing Strong", "Crescendo Forte",
            "Reach Pet Level 10.", "Alcance o Nível 10 com seu pet.",
            10, 60, 120, "", "",
            p => p.Level),

        new("pet_lv25", AchievementCategory.PetCare,
            "Seasoned Buddy", "Parceiro Experiente",
            "Reach Pet Level 25.", "Alcance o Nível 25 com seu pet.",
            25, 100, 220, "", "",
            p => p.Level),

        new("pet_lv50", AchievementCategory.PetCare,
            "Veteran Companion", "Companheiro Veterano",
            "Reach Pet Level 50.", "Alcance o Nível 50 com seu pet.",
            50, 180, 380, "Eorzean Veteran", "Veterano de Eorzea",
            p => p.Level,
            RewardOutfit: PetOutfit.ChampionMantle),

        new("pet_lv80", AchievementCategory.PetCare,
            "Mythic Bond", "Laço Mítico",
            "Reach Pet Level 80 (Legendary Stage).", "Alcance o Nível 80 (Estágio Lendário).",
            80, 280, 550, "Mythic Companion", "Companheiro Mítico",
            p => p.Level),

        new("pet_lv100", AchievementCategory.PetCare,
            "Living Legend", "Lenda Viva",
            "Reach the maximum Pet Level 100.", "Alcance o nível máximo 100 com seu pet.",
            100, 500, 0, "Frenzy Legend", "Lenda Frenzy",
            p => p.Level),

        new("pet_snacks_10", AchievementCategory.PetCare,
            "First Bites", "Primeiras Mordidas",
            "Feed your pet 10 snacks.", "Alimente seu pet 10 vezes.",
            10, 40, 80, "", "",
            p => p.SnacksEaten),

        new("pet_snacks_50", AchievementCategory.PetCare,
            "Eorzean Gourmet", "Gourmet de Eorzea",
            "Feed your pet 50 snacks.", "Alimente seu pet 50 vezes.",
            50, 110, 220, "Eorzean Gourmet", "Gourmet de Eorzea",
            p => p.SnacksEaten,
            RewardHat: PetAccessory.GoldenChefCrown),

        new("pet_pats_25", AchievementCategory.PetCare,
            "Gentle Touch", "Toque Carinhoso",
            "Give your pet 25 headpats.", "Faça 25 carinhos no seu pet.",
            25, 50, 100, "", "",
            p => p.PetsReceived),

        new("pet_pats_100", AchievementCategory.PetCare,
            "Certified Good Boy", "Carinho Certificado",
            "Give your pet 100 headpats.", "Faça 100 carinhos no seu pet.",
            100, 140, 260, "Headpat Magnet", "Ímã de Carinho",
            p => p.PetsReceived),

        new("pet_fashion_5", AchievementCategory.PetCare,
            "Eorzean Fashionista", "Fashionista de Eorzea",
            "Unlock 5 cosmetics (Hats, Outfits, or Weapon Skins).", "Desbloqueie 5 cosméticos (Chapéus, Roupas ou Armas).",
            5, 100, 200, "", "",
            p => Math.Max(0, (p.UnlockedHats?.Count ?? 1) - 1)
               + Math.Max(0, (p.UnlockedOutfits?.Count ?? 1) - 1)
               + Math.Max(0, (p.UnlockedWeaponSkins?.Count ?? 1) - 1)),

        new("pet_dye_kit", AchievementCategory.PetCare,
            "True Colors", "Cores Verdadeiras",
            "Unlock the Custom Dye Kit in the Shop.", "Desbloqueie o Kit de Tintas Personalizadas na Loja.",
            1, 80, 150, "", "",
            p => p.UnlockedCustomColors ? 1 : 0),

        new("pet_jobs_5", AchievementCategory.PetCare,
            "Jack of All Jobs", "Mestre das Jobs",
            "Equip 5 different combat jobs with your pet active.", "Equipe 5 jobs de combate diferentes com o pet ativo.",
            5, 110, 220, "Soul Crystal Collector", "Colecionador de Jobs",
            p => p.JobsPlayed?.Count ?? 0),

        // ══════════════════════ IN-GAME FFXIV (14) ══════════════════════
        new("game_fates_10", AchievementCategory.InGame,
            "FATE Enthusiast", "Entusiasta de FATEs",
            "Complete 10 FATEs with your pet.", "Complete 10 FATEs com seu pet.",
            10, 60, 150, "", "",
            p => p.FatesCompleted),

        new("game_fates_50", AchievementCategory.InGame,
            "FATE Frenzy", "Frenesi de FATEs",
            "Complete 50 FATEs with your pet.", "Complete 50 FATEs com seu pet.",
            50, 180, 400, "Bicolor Hunter", "Caçador de Bicolor",
            p => p.FatesCompleted),

        new("game_fates_150", AchievementCategory.InGame,
            "Shared FATE Master", "Mestre de Shared FATEs",
            "Complete 150 FATEs with your pet.", "Complete 150 FATEs com seu pet.",
            150, 350, 700, "Fatebreaker", "Quebra-FATEs",
            p => p.FatesCompleted,
            RewardOutfit: PetOutfit.FateCloak),

        new("game_duties_10", AchievementCategory.InGame,
            "Dungeon Crawler", "Explorador de Dungeons",
            "Clear 10 Duties with your pet.", "Complete 10 Duties com seu pet.",
            10, 80, 180, "", "",
            p => p.DutiesCelebrated),

        new("game_duties_50", AchievementCategory.InGame,
            "Duty Finder Veteran", "Veterano da Duty Finder",
            "Clear 50 Duties with your pet.", "Complete 50 Duties com seu pet.",
            50, 220, 460, "Duty Finder Hero", "Herói da Duty Finder",
            p => p.DutiesCelebrated),

        new("game_roulettes_10", AchievementCategory.InGame,
            "Daily Spinner", "Roleta Diária",
            "Complete 10 Duty Roulettes.", "Complete 10 Roletas Diárias.",
            10, 90, 200, "", "",
            p => p.RoulettesCompleted),

        new("game_highend_3", AchievementCategory.InGame,
            "High-End Challenger", "Desafiante High-End",
            "Clear 3 Extreme/Savage/Ultimate duties.", "Complete 3 duties Extreme/Savage/Ultimate.",
            3, 180, 400, "", "",
            p => p.HighEndClears),

        new("game_highend_10", AchievementCategory.InGame,
            "High-End Conqueror", "Conquistador High-End",
            "Clear 10 Extreme/Savage/Ultimate duties.", "Complete 10 duties Extreme/Savage/Ultimate.",
            10, 360, 750, "Savage Pet", "Pet Savage",
            p => p.HighEndClears),

        new("game_craft_25", AchievementCategory.InGame,
            "Artisan Assistant", "Ajudante Artesão",
            "Reach 25 Crafting milestones with your pet.", "Complete 25 marcos de Craft com seu pet.",
            25, 80, 180, "", "",
            p => p.CraftsRewarded),

        new("game_gather_25", AchievementCategory.InGame,
            "Field Forager", "Coletor de Campo",
            "Reach 25 Gathering milestones with your pet.", "Complete 25 marcos de Coleta com seu pet.",
            25, 80, 180, "", "",
            p => p.GathersRewarded),

        new("game_combats_100", AchievementCategory.InGame,
            "Battle Cheerleader", "Torcida de Batalha",
            "Have your pet cheer you on in 100 combats.", "Tenha seu pet torcendo em 100 combates.",
            100, 90, 200, "", "",
            p => p.CombatsCheered),

        new("game_deaths_10", AchievementCategory.InGame,
            "Floor Tank Buddy", "Parceiro de Floor Tank",
            "Have your pet mourn 10 KOs in Eorzea.", "Tenha seu pet lamentando 10 quedas em Eorzea.",
            10, 60, 120, "Floor Tank", "Floor Tank",
            p => p.DeathsMourned),

        new("game_coins_2500", AchievementCategory.InGame,
            "Tiny Tycoon", "Pequeno Magnata",
            "Earn 2,500 lifetime Pet Coins.", "Ganhe 2.500 Moedas Pet no total.",
            2500, 150, 300, "", "",
            p => (int)Math.Min(int.MaxValue, p.TotalCoinsEarned)),

        new("game_coins_10000", AchievementCategory.InGame,
            "Eorzean Millionaire", "Milionário de Eorzea",
            "Earn 10,000 lifetime Pet Coins.", "Ganhe 10.000 Moedas Pet no total.",
            10000, 350, 600, "Coin Tycoon", "Magnata das Moedas",
            p => (int)Math.Min(int.MaxValue, p.TotalCoinsEarned),
            RewardOutfit: PetOutfit.TycoonSuit),

        // ══════════════════════ ULTIMATE RAIDS — ALL 7 + GENERAL (10) ══════════════════════
        new("ult_any_1", AchievementCategory.Ultimate,
            "First Ultimate Clear", "Primeira Ultimate Concluída",
            "Clear any Ultimate raid with your pet active.", "Complete qualquer Raid Ultimate com seu pet ativo.",
            1, 300, 600, "", "",
            p => Math.Max(p.TotalUltimateClears, p.UltimatesCleared?.Count ?? 0)),

        new("ult_ucob", AchievementCategory.Ultimate,
            "The Unending Coil of Bahamut (UCoB)", "The Unending Coil of Bahamut (UCoB)",
            "Clear The Unending Coil of Bahamut (Ultimate).", "Complete The Unending Coil of Bahamut (Ultimate).",
            1, 450, 800, "The Legend", "The Legend",
            p => p.UltimatesCleared != null && p.UltimatesCleared.Contains("UCOB") ? 1 : 0,
            RewardWeaponSkin: WeaponSkin.UCoB),

        new("ult_uwu", AchievementCategory.Ultimate,
            "The Weapon's Refrain (UWU)", "The Weapon's Refrain (UWU)",
            "Clear The Weapon's Refrain (Ultimate).", "Complete The Weapon's Refrain (Ultimate).",
            1, 450, 800, "The Ultimate Legend", "The Ultimate Legend",
            p => p.UltimatesCleared != null && p.UltimatesCleared.Contains("UWU") ? 1 : 0,
            RewardWeaponSkin: WeaponSkin.UWU),

        new("ult_tea", AchievementCategory.Ultimate,
            "The Epic of Alexander (TEA)", "The Epic of Alexander (TEA)",
            "Clear The Epic of Alexander (Ultimate).", "Complete The Epic of Alexander (Ultimate).",
            1, 500, 900, "The Perfect Legend", "The Perfect Legend",
            p => p.UltimatesCleared != null && p.UltimatesCleared.Contains("TEA") ? 1 : 0,
            RewardWeaponSkin: WeaponSkin.TEA),

        new("ult_dsr", AchievementCategory.Ultimate,
            "Dragonsong's Reprise (DSR)", "Dragonsong's Reprise (DSR)",
            "Clear Dragonsong's Reprise (Ultimate).", "Complete Dragonsong's Reprise (Ultimate).",
            1, 550, 1000, "The Heavens' Legend", "The Heavens' Legend",
            p => p.UltimatesCleared != null && p.UltimatesCleared.Contains("DSR") ? 1 : 0,
            RewardWeaponSkin: WeaponSkin.DSR),

        new("ult_top", AchievementCategory.Ultimate,
            "The Omega Protocol (TOP)", "The Omega Protocol (TOP)",
            "Clear The Omega Protocol (Ultimate).", "Complete The Omega Protocol (Ultimate).",
            1, 600, 1100, "The Alpha Legend", "The Alpha Legend",
            p => p.UltimatesCleared != null && p.UltimatesCleared.Contains("TOP") ? 1 : 0,
            RewardWeaponSkin: WeaponSkin.TOP),

        new("ult_fru", AchievementCategory.Ultimate,
            "Futures Rewritten (FRU)", "Futures Rewritten (FRU)",
            "Clear Futures Rewritten (Ultimate).", "Complete Futures Rewritten (Ultimate).",
            1, 600, 1100, "The Genesis Legend", "The Genesis Legend",
            p => p.UltimatesCleared != null && p.UltimatesCleared.Contains("FRU") ? 1 : 0,
            RewardWeaponSkin: WeaponSkin.FRU),

        new("ult_dmu", AchievementCategory.Ultimate,
            "Dancing Mad (Ultimate)", "Dancing Mad (Ultimate)",
            "Clear Dancing Mad (Ultimate) — Patch 7.51.", "Complete Dancing Mad (Ultimate) — Patch 7.51.",
            1, 650, 1200, "The Mad Legend", "The Mad Legend",
            p => p.UltimatesCleared != null && p.UltimatesCleared.Contains("DMU") ? 1 : 0,
            RewardOutfit: PetOutfit.KefkaWings,
            RewardWeaponSkin: WeaponSkin.DMU),

        new("ult_triple", AchievementCategory.Ultimate,
            "Triple Legend", "Tríplice Lenda",
            "Clear 3 different Ultimate raids with your pet.", "Complete 3 Raids Ultimate diferentes com seu pet.",
            3, 600, 1200, "Triple Legend", "Tríplice Lenda",
            p => p.UltimatesCleared?.Count ?? 0,
            RewardHat: PetAccessory.LegendTiara),

        new("ult_septa", AchievementCategory.Ultimate,
            "Septa Legend (All 7 Ultimates)", "Septa Lenda (Todas as 7 Ultimates)",
            "Clear all 7 Ultimate raids in FFXIV with your pet!", "Complete todas as 7 Raids Ultimate do FFXIV com seu pet!",
            7, 1500, 2500, "The Septa Legend", "A Septa Lenda",
            p => p.UltimatesCleared?.Count ?? 0,
            RewardHat: PetAccessory.SeptaCrown),

        // ══════════════════════ MINI-BOSS (5) ══════════════════════
        new("boss_1", AchievementCategory.MiniBoss,
            "First Boss Down", "Primeiro Boss Derrotado",
            "Defeat your first Party Mini-Boss.", "Derrote seu primeiro Mini-Boss em grupo.",
            1, 60, 150, "", "",
            p => p.MiniBossesDefeated),

        new("boss_5", AchievementCategory.MiniBoss,
            "Mini-Boss Brawler", "Lutador de Mini-Boss",
            "Defeat 5 Party Mini-Bosses.", "Derrote 5 Mini-Bosses em grupo.",
            5, 120, 280, "", "",
            p => p.MiniBossesDefeated),

        new("boss_15", AchievementCategory.MiniBoss,
            "Mini-Boss Hunter", "Caçador de Mini-Boss",
            "Defeat 15 Party Mini-Bosses.", "Derrote 15 Mini-Bosses em grupo.",
            15, 220, 480, "Mini-Boss Hunter", "Caçador de Bosses",
            p => p.MiniBossesDefeated,
            RewardHat: PetAccessory.BossHorns),

        new("boss_35", AchievementCategory.MiniBoss,
            "Mini-Boss Slayer", "Matador de Mini-Boss",
            "Defeat 35 Party Mini-Bosses.", "Derrote 35 Mini-Bosses em grupo.",
            35, 380, 800, "Apex Pet", "Pet Ápice",
            p => p.MiniBossesDefeated),

        new("boss_santa", AchievementCategory.MiniBoss,
            "Starlight Savior", "Salvador do Starlight",
            "Rescue Santa and unlock the Starlight Santa Hat.", "Salve o Papai Noel e desbloqueie o Gorro de Natal.",
            1, 150, 300, "Starlight Hero", "Herói do Starlight",
            p => p.UnlockedHats != null && p.UnlockedHats.Contains(PetAccessory.SantaHat) ? 1 : 0),

        // ══════════════════════ PET PVP (10) ══════════════════════
        new("pvp_play_1", AchievementCategory.PvP,
            "Into the Ring", "No Ringue",
            "Complete your first Pet PvP battle.", "Complete sua primeira batalha de Pet PvP.",
            1, 40, 90, "", "",
            p => p.PetPvpWins + p.PetPvpLosses),

        new("pvp_win_1", AchievementCategory.PvP,
            "First Blood", "Primeira Vitória",
            "Win your first Pet PvP battle.", "Vença sua primeira batalha de Pet PvP.",
            1, 60, 150, "", "",
            p => p.PetPvpWins),

        new("pvp_win_5", AchievementCategory.PvP,
            "Rising Contender", "Desafiante em Ascensão",
            "Win 5 Pet PvP battles.", "Vença 5 batalhas de Pet PvP.",
            5, 110, 240, "", "",
            p => p.PetPvpWins,
            RewardHat: PetAccessory.GladiatorHelm),

        new("pvp_win_15", AchievementCategory.PvP,
            "Arena Gladiator", "Gladiador da Arena",
            "Win 15 Pet PvP battles.", "Vença 15 batalhas de Pet PvP.",
            15, 200, 420, "Arena Gladiator", "Gladiador da Arena",
            p => p.PetPvpWins),

        new("pvp_win_50", AchievementCategory.PvP,
            "Grand Champion", "Grande Campeão",
            "Win 50 Pet PvP battles.", "Vença 50 batalhas de Pet PvP.",
            50, 450, 900, "Arena Champion", "Campeão da Arena",
            p => p.PetPvpWins,
            RewardHat: PetAccessory.LaurelWreath),

        new("pvp_streak_3", AchievementCategory.PvP,
            "On Fire!", "Pegando Fogo!",
            "Reach a 3-win streak in Pet PvP.", "Alcance 3 vitórias seguidas no Pet PvP.",
            3, 100, 220, "", "",
            p => p.PetPvpBestStreak),

        new("pvp_streak_5", AchievementCategory.PvP,
            "Unstoppable", "Imparável",
            "Reach a 5-win streak in Pet PvP.", "Alcance 5 vitórias seguidas no Pet PvP.",
            5, 220, 450, "Unstoppable", "Imparável",
            p => p.PetPvpBestStreak),

        new("pvp_streak_10", AchievementCategory.PvP,
            "Undefeated Sovereign", "Soberano Invicto",
            "Reach a 10-win streak in Pet PvP.", "Alcance 10 vitórias seguidas no Pet PvP.",
            10, 400, 800, "Undefeated", "Invicto",
            p => p.PetPvpBestStreak),

        new("pvp_ult_finish", AchievementCategory.PvP,
            "Limit Breaker", "Limit Breaker",
            "Finish 3 Pet PvP opponents with an Ultimate skill.", "Finalize 3 oponentes no Pet PvP usando uma Ultimate.",
            3, 140, 300, "Limit Breaker", "Limit Breaker",
            p => p.PetPvpUltimateFinishes),

        new("pvp_roles_3", AchievementCategory.PvP,
            "Tactical Mastermind", "Mestre Tático",
            "Win Pet PvP matches as all 3 roles (Tank, DPS, Healer).", "Vença partidas de Pet PvP com as 3 funções (Tank, DPS, Healer).",
            3, 200, 420, "Tactical Master", "Mestre Tático",
            p => p.PetPvpRolesWon?.Count ?? 0),
    ];

    public static string GetCosmeticRewardLabel(AchievementDef ach, bool isPt)
    {
        if (ach.RewardHat is { } hat)
        {
            var info = CosmeticCatalog.GetHat(hat);
            return isPt ? info.NamePt : info.NameEn;
        }
        if (ach.RewardOutfit is { } outfit)
        {
            var info = CosmeticCatalog.GetOutfit(outfit);
            return isPt ? info.NamePt : info.NameEn;
        }
        if (ach.RewardWeaponSkin is { } skin)
        {
            var info = WeaponSkinCatalog.Get(skin);
            return isPt ? info.NamePt : info.NameEn;
        }
        return string.Empty;
    }

    public static AchievementDef? FindById(string id)
    {
        for (var i = 0; i < All.Count; i++)
        {
            if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase))
                return All[i];
        }
        return null;
    }
}
