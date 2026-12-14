using System;
using System.Collections.Generic;
using System.Numerics;
using PetFrenzy.Services;

namespace PetFrenzy.Models;

public enum PvpRole
{
    Tank = 0,
    PhysicalDps = 1,
    MagicalDps = 2,
    Healer = 3,
    Artisan = 4,
}

public enum PvpSkillKind
{
    Basic = 0,
    Signature = 1,
    Tactical = 2,
    Ultimate = 3,
}

public enum PvpEffectKind
{
    None = 0,
    Shield = 1,
    Heal = 2,
    ShieldAndHeal = 3,
    Invuln = 4,
    AtkBuff = 5,
    DefDown = 6,
    Stun = 7,
    Bleed = 8,
    Dodge = 9,
    GuaranteedCrit = 10,
}

public sealed record PvpSkillDef(
    string Id,
    string Name,
    string DescEn,
    string DescPt,
    PvpSkillKind Kind,
    int Power,
    int Cooldown,
    int GaugeGain,
    int GaugeCost,
    PvpEffectKind Effect = PvpEffectKind.None,
    int EffectValue = 0,
    int EffectTurns = 0);

public sealed record PvpJobKit(
    string Abbrev,
    string NameEn,
    string NamePt,
    PvpRole Role,
    JobWeaponStyle Weapon,
    int BaseHp,
    int BaseAtk,
    int BaseDef,
    int BaseSpd,
    float CritChance,
    PvpSkillDef[] Skills);

public static class PvpJobCatalog
{
    private static readonly Dictionary<string, PvpJobKit> Kits = new(StringComparer.OrdinalIgnoreCase);

    static PvpJobCatalog()
    {
        // ══════════════════════ TANKS (High HP & DEF, lower ATK, sustain/mitigation/control) ══════════════════════
        Register(new("WAR", "Warrior", "Warrior", PvpRole.Tank, JobWeaponStyle.Greataxe,
            1360, 118, 134, 88, 0.16f,
            [
                new("war_basic", "Heavy Swing", "Steady axe strike. +25 Beast Gauge.", "Golpe firme de machado. +25 Gauge.", PvpSkillKind.Basic, 95, 0, 25, 0),
                new("war_sig", "Fell Cleave", "Guaranteed critical cleave!", "Corte brutal com crítico garantido!", PvpSkillKind.Signature, 145, 2, 20, 0, PvpEffectKind.GuaranteedCrit),
                new("war_tac", "Bloodwhetting", "Gain a 210 HP barrier and heal 190 HP.", "Ganha escudo de 210 HP e cura 190 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 200, 2),
                new("war_ult", "Primal Rend", "Explosive leap dealing heavy damage + Stun (1t).", "Salto explosivo com dano massivo + Stun (1t).", PvpSkillKind.Ultimate, 235, 0, 0, 100, PvpEffectKind.Stun, 1, 1),
            ]));

        Register(new("PLD", "Paladin", "Paladin", PvpRole.Tank, JobWeaponStyle.SwordShield,
            1340, 114, 142, 90, 0.14f,
            [
                new("pld_basic", "Fast Blade", "Swift sword combo. +25 Oath Gauge.", "Golpe rápido de espada. +25 Gauge.", PvpSkillKind.Basic, 92, 0, 25, 0),
                new("pld_sig", "Confiteor", "Holy blade burst + restores 110 HP.", "Rajada sagrada + restaura 110 HP.", PvpSkillKind.Signature, 140, 2, 20, 0, PvpEffectKind.Heal, 110, 0),
                new("pld_tac", "Hallowed Ground", "Become invulnerable to damage for 1 turn!", "Fica invulnerável a dano por 1 turno!", PvpSkillKind.Tactical, 0, 4, 15, 0, PvpEffectKind.Invuln, 1, 1),
                new("pld_ult", "Blade of Valor", "Radiant sword rain + Bleed (2t).", "Chuva de lâminas sagradas + Sangramento (2t).", PvpSkillKind.Ultimate, 230, 0, 0, 100, PvpEffectKind.Bleed, 75, 2),
            ]));

        Register(new("DRK", "Dark Knight", "Dark Knight", PvpRole.Tank, JobWeaponStyle.Greatsword,
            1320, 122, 132, 92, 0.16f,
            [
                new("drk_basic", "Hard Slash", "Heavy greatsword swing. +25 Dark Gauge.", "Corte pesado de montante. +25 Gauge.", PvpSkillKind.Basic, 96, 0, 25, 0),
                new("drk_sig", "Edge of Shadow", "Darkness slash that lowers enemy DEF (2t).", "Corte sombrio que reduz DEF inimiga (2t).", PvpSkillKind.Signature, 148, 2, 20, 0, PvpEffectKind.DefDown, 22, 2),
                new("drk_tac", "The Blackest Night", "Massive 310 HP dark barrier.", "Escudo sombrio massivo de 310 HP.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Shield, 310, 2),
                new("drk_ult", "Living Shadow", "Summon Esteem for devastating shadow burst!", "Invoca sombra para rajada devastadora!", PvpSkillKind.Ultimate, 250, 0, 0, 100, PvpEffectKind.AtkBuff, 20, 2),
            ]));

        Register(new("GNB", "Gunbreaker", "Gunbreaker", PvpRole.Tank, JobWeaponStyle.Gunblade,
            1300, 124, 130, 96, 0.18f,
            [
                new("gnb_basic", "Keen Edge", "Sharp gunblade slash. +25 Powder Gauge.", "Corte preciso de gunblade. +25 Gauge.", PvpSkillKind.Basic, 96, 0, 25, 0),
                new("gnb_sig", "Gnashing Fang", "Explosive cartridge combo!", "Combo explosivo de cartuchos!", PvpSkillKind.Signature, 162, 2, 20, 0),
                new("gnb_tac", "Heart of Corundum", "200 HP shield + 180 HP heal.", "Escudo de 200 HP + cura de 180 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 190, 2),
                new("gnb_ult", "Double Down", "Point-blank cartridge detonation + DEF down!", "Detonação à queima-roupa + reduz DEF!", PvpSkillKind.Ultimate, 245, 0, 0, 100, PvpEffectKind.DefDown, 20, 2),
            ]));

        // ══════════════════════ PHYSICAL DPS (High ATK/SPD/Crit, lower HP) ══════════════════════
        Register(new("DRG", "Dragoon", "Dragoon", PvpRole.PhysicalDps, JobWeaponStyle.Lance,
            990, 152, 98, 120, 0.22f,
            [
                new("drg_basic", "True Thrust", "Precise lance thrust. +25 Dragon Gauge.", "Estocada precisa de lança. +25 Gauge.", PvpSkillKind.Basic, 100, 0, 25, 0),
                new("drg_sig", "Heavens' Thrust", "High-power piercing spear strike.", "Golpe perfurante de alto dano.", PvpSkillKind.Signature, 168, 2, 20, 0),
                new("drg_tac", "Life Surge", "Boosts ATK (+30% for 2t) and heals 110 HP.", "Aumenta ATK (+30% por 2t) e cura 110 HP.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.AtkBuff, 30, 2),
                new("drg_ult", "Stardiver", "Meteor dive from the heavens! Guaranteed crit.", "Mergulho meteórico dos céus! Crítico garantido.", PvpSkillKind.Ultimate, 260, 0, 0, 100, PvpEffectKind.GuaranteedCrit),
            ]));

        Register(new("MNK", "Monk", "Monk", PvpRole.PhysicalDps, JobWeaponStyle.Fists,
            980, 150, 98, 130, 0.24f,
            [
                new("mnk_basic", "Bootshine", "Lightning-fast martial strike. +25 Chakra.", "Golpe marcial relâmpago. +25 Gauge.", PvpSkillKind.Basic, 98, 0, 25, 0),
                new("mnk_sig", "Phantom Rush", "Rapid flurry of chakra punches!", "Rajada veloz de golpes de chakra!", PvpSkillKind.Signature, 165, 2, 20, 0),
                new("mnk_tac", "Riddle of Earth", "Gain 220 HP guard + heal 130 HP.", "Ganha escudo de 220 HP + cura 130 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 175, 2),
                new("mnk_ult", "Rising Phoenix", "Blazing chakra blast + ATK buff (2t).", "Explosão flamejante + buff de ATK (2t).", PvpSkillKind.Ultimate, 255, 0, 0, 100, PvpEffectKind.AtkBuff, 25, 2),
            ]));

        Register(new("NIN", "Ninja", "Ninja", PvpRole.PhysicalDps, JobWeaponStyle.TwinDaggers,
            950, 154, 92, 134, 0.25f,
            [
                new("nin_basic", "Spinning Edge", "Swift twin-dagger slash. +25 Ninki.", "Corte veloz de adagas. +25 Gauge.", PvpSkillKind.Basic, 98, 0, 25, 0),
                new("nin_sig", "Hyosho Ranryu", "Ice ninjutsu burst + lowers enemy DEF (2t).", "Ninjutsu de gelo + reduz DEF inimiga (2t).", PvpSkillKind.Signature, 158, 2, 20, 0, PvpEffectKind.DefDown, 25, 2),
                new("nin_tac", "Shade Shift", "Evade the next enemy attack cleanly!", "Esquiva totalmente do próximo ataque inimigo!", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Dodge, 1, 1),
                new("nin_ult", "Ten Chi Jin", "Triple mudra storm dealing massive damage!", "Tempestade de 3 mudras com dano massivo!", PvpSkillKind.Ultimate, 265, 0, 0, 100),
            ]));

        Register(new("SAM", "Samurai", "Samurai", PvpRole.PhysicalDps, JobWeaponStyle.Katana,
            980, 160, 94, 122, 0.25f,
            [
                new("sam_basic", "Hakaze", "Clean katana draw. +25 Kenki.", "Corte limpo de katana. +25 Gauge.", PvpSkillKind.Basic, 100, 0, 25, 0),
                new("sam_sig", "Midare Setsugekka", "Guaranteed critical Iaijutsu slash!", "Iaijutsu com crítico garantido!", PvpSkillKind.Signature, 155, 2, 20, 0, PvpEffectKind.GuaranteedCrit),
                new("sam_tac", "Third Eye", "210 HP barrier + +25% ATK counter stance.", "Escudo de 210 HP + postura de +25% ATK.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Shield, 210, 2),
                new("sam_ult", "Ogi Namikiri", "Devastating twin-slash + Bleed (2t).", "Corte duplo devastador + Sangramento (2t).", PvpSkillKind.Ultimate, 265, 0, 0, 100, PvpEffectKind.Bleed, 80, 2),
            ]));

        Register(new("RPR", "Reaper", "Reaper", PvpRole.PhysicalDps, JobWeaponStyle.Scythe,
            985, 156, 95, 120, 0.22f,
            [
                new("rpr_basic", "Slice", "Sweeping void scythe cut. +25 Soul.", "Corte amplo de foice. +25 Gauge.", PvpSkillKind.Basic, 100, 0, 25, 0),
                new("rpr_sig", "Communio", "Void magic eruption from the Avatar!", "Erupção do Void com o Avatar!", PvpSkillKind.Signature, 170, 2, 20, 0),
                new("rpr_tac", "Arcane Crest", "200 HP void shield + 140 HP regen.", "Escudo do Void de 200 HP + cura 140 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 170, 2),
                new("rpr_ult", "Enshroud", "Fuse with the Void for huge burst + Bleed!", "Fusão com o Void: dano massivo + Sangramento!", PvpSkillKind.Ultimate, 260, 0, 0, 100, PvpEffectKind.Bleed, 85, 2),
            ]));

        Register(new("VPR", "Viper", "Viper", PvpRole.PhysicalDps, JobWeaponStyle.TwinBlades,
            960, 158, 92, 132, 0.26f,
            [
                new("vpr_basic", "Steel Fangs", "Twin-fang slash. +25 Serpent Gauge.", "Corte duplo de presas. +25 Gauge.", PvpSkillKind.Basic, 100, 0, 25, 0),
                new("vpr_sig", "Reawaken", "Venomous twinblade frenzy + Bleed (2t).", "Frenesi venenoso + Sangramento (2t).", PvpSkillKind.Signature, 152, 2, 20, 0, PvpEffectKind.Bleed, 70, 2),
                new("vpr_tac", "Slither", "Dash out of harm's way, dodging the next hit!", "Desliza rápido e esquiva do próximo golpe!", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Dodge, 1, 1),
                new("vpr_ult", "Ouroboros", "Colossal twin-serpent finisher!", "Finalização colossal da serpente dupla!", PvpSkillKind.Ultimate, 270, 0, 0, 100),
            ]));

        Register(new("BRD", "Bard", "Bard", PvpRole.PhysicalDps, JobWeaponStyle.Bow,
            955, 148, 94, 128, 0.24f,
            [
                new("brd_basic", "Heavy Shot", "Precise arrow shot. +25 Song Gauge.", "Flecha precisa. +25 Gauge.", PvpSkillKind.Basic, 98, 0, 25, 0),
                new("brd_sig", "Apex Arrow", "Piercing resonant arrow + Bleed (2t).", "Flecha ressonante + Sangramento (2t).", PvpSkillKind.Signature, 150, 2, 20, 0, PvpEffectKind.Bleed, 70, 2),
                new("brd_tac", "Troubadour", "220 HP melody shield + +20% ATK.", "Escudo melódico de 220 HP.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Shield, 220, 2),
                new("brd_ult", "Radiant Finale", "Crescendo volley + +30% ATK buff (2t).", "Rajada musical + buff de +30% ATK (2t).", PvpSkillKind.Ultimate, 245, 0, 0, 100, PvpEffectKind.AtkBuff, 30, 2),
            ]));

        Register(new("MCH", "Machinist", "Machinist", PvpRole.PhysicalDps, JobWeaponStyle.Gun,
            960, 156, 94, 124, 0.23f,
            [
                new("mch_basic", "Split Shot", "Rapid firearm blast. +25 Heat.", "Disparo rápido. +25 Gauge.", PvpSkillKind.Basic, 98, 0, 25, 0),
                new("mch_sig", "Drill", "Armor-piercing drill with guaranteed crit!", "Broca perfurante com crítico garantido!", PvpSkillKind.Signature, 152, 2, 20, 0, PvpEffectKind.GuaranteedCrit),
                new("mch_tac", "Tactician", "220 HP tactical barrier + +20 Gauge.", "Barreira tática de 220 HP + 20 Gauge.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Shield, 220, 2),
                new("mch_ult", "Wildfire", "Detonates massive thermal explosion + DEF down!", "Detonação térmica massiva + reduz DEF!", PvpSkillKind.Ultimate, 260, 0, 0, 100, PvpEffectKind.DefDown, 22, 2),
            ]));

        Register(new("DNC", "Dancer", "Dancer", PvpRole.PhysicalDps, JobWeaponStyle.Chakrams,
            960, 146, 96, 132, 0.25f,
            [
                new("dnc_basic", "Cascade", "Graceful chakram throw. +25 Esprit.", "Arremesso gracioso de chakram. +25 Gauge.", PvpSkillKind.Basic, 96, 0, 25, 0),
                new("dnc_sig", "Technical Finish", "Dazzling step burst + +25% ATK (2t).", "Dança explosiva + buff de +25% ATK (2t).", PvpSkillKind.Signature, 148, 2, 20, 0, PvpEffectKind.AtkBuff, 25, 2),
                new("dnc_tac", "Shield Samba", "200 HP barrier + heals 140 HP.", "Escudo de 200 HP + cura 140 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 170, 2),
                new("dnc_ult", "Starfall Dance", "Guaranteed critical starry finale!", "Finalização estelar com crítico garantido!", PvpSkillKind.Ultimate, 245, 0, 0, 100, PvpEffectKind.GuaranteedCrit),
            ]));

        // ══════════════════════ MAGICAL DPS (Explosive ATK, lower HP/DEF) ══════════════════════
        Register(new("BLM", "Black Mage", "Black Mage", PvpRole.MagicalDps, JobWeaponStyle.BlackRod,
            890, 170, 86, 102, 0.20f,
            [
                new("blm_basic", "Fire IV", "Scorching astral flame. +25 Polyglot.", "Chama astral intensa. +25 Gauge.", PvpSkillKind.Basic, 104, 0, 25, 0),
                new("blm_sig", "Xenoglossy", "Instant foul-aether nuke!", "Explosão instantânea de éter negro!", PvpSkillKind.Signature, 178, 2, 20, 0),
                new("blm_tac", "Manaward", "300 HP arcane barrier.", "Barreira arcana de 300 HP.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Shield, 300, 2),
                new("blm_ult", "Flare Star", "Cataclysmic solar detonation!", "Detonação solar cataclísmica!", PvpSkillKind.Ultimate, 285, 0, 0, 100),
            ]));

        Register(new("SMN", "Summoner", "Summoner", PvpRole.MagicalDps, JobWeaponStyle.Book,
            920, 160, 90, 110, 0.20f,
            [
                new("smn_basic", "Ruin III", "Arcane bolt. +25 Aetherflow.", "Raio arcano. +25 Gauge.", PvpSkillKind.Basic, 100, 0, 25, 0),
                new("smn_sig", "Akh Morn", "Twin-beam primal strike!", "Raio duplo primal devastador!", PvpSkillKind.Signature, 168, 2, 20, 0),
                new("smn_tac", "Radiant Aegis", "270 HP Carbuncle barrier.", "Barreira do Carbuncle de 270 HP.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Shield, 270, 2),
                new("smn_ult", "Teraflare", "Summon Bahamut for massive AoE blast!", "Invoca Bahamut para explosão colossal!", PvpSkillKind.Ultimate, 275, 0, 0, 100),
            ]));

        Register(new("RDM", "Red Mage", "Red Mage", PvpRole.MagicalDps, JobWeaponStyle.RapierFocus,
            940, 158, 92, 114, 0.22f,
            [
                new("rdm_basic", "Jolt III", "Balanced black & white bolt. +25 Mana.", "Raio equilibrado. +25 Gauge.", PvpSkillKind.Basic, 100, 0, 25, 0),
                new("rdm_sig", "Verflare", "Crimson finisher + lowers enemy DEF (2t).", "Explosão carmesim + reduz DEF inimiga (2t).", PvpSkillKind.Signature, 160, 2, 20, 0, PvpEffectKind.DefDown, 22, 2),
                new("rdm_tac", "Vercure", "Swift white magic heal (+270 HP).", "Cura rápida de magia branca (+270 HP).", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.Heal, 270, 0),
                new("rdm_ult", "Resolution", "Dazzling vermilion beam + Stun (1t)!", "Feixe vermelhão deslumbrante + Stun (1t)!", PvpSkillKind.Ultimate, 255, 0, 0, 100, PvpEffectKind.Stun, 1, 1),
            ]));

        Register(new("PCT", "Pictomancer", "Pictomancer", PvpRole.MagicalDps, JobWeaponStyle.Paintbrush,
            915, 164, 88, 112, 0.22f,
            [
                new("pct_basic", "Fire in Red", "Vibrant painted flame. +25 Palette.", "Chama pintada vibrante. +25 Gauge.", PvpSkillKind.Basic, 102, 0, 25, 0),
                new("pct_sig", "Star Prism", "Prismatic burst + restores 110 HP.", "Explosão prismática + cura 110 HP.", PvpSkillKind.Signature, 158, 2, 20, 0, PvpEffectKind.Heal, 110, 0),
                new("pct_tac", "Tempera Coat", "270 HP painted barrier.", "Barreira de tinta de 270 HP.", PvpSkillKind.Tactical, 0, 3, 20, 0, PvpEffectKind.Shield, 270, 2),
                new("pct_ult", "Rainbow Drip", "Kaleidoscopic masterpiece blast!", "Obra-prima caleidoscópica massiva!", PvpSkillKind.Ultimate, 275, 0, 0, 100),
            ]));

        // ══════════════════════ HEALERS (Strong sustain/shields, steady damage) ══════════════════════
        Register(new("WHM", "White Mage", "White Mage", PvpRole.Healer, JobWeaponStyle.WhiteStaff,
            1060, 124, 114, 106, 0.16f,
            [
                new("whm_basic", "Glare III", "Radiant light bolt. +25 Lily Gauge.", "Raio de luz radiante. +25 Gauge.", PvpSkillKind.Basic, 98, 0, 25, 0),
                new("whm_sig", "Afflatus Misery", "Blood Lily blooms for huge damage!", "Lírio de Sangue causa dano massivo!", PvpSkillKind.Signature, 175, 2, 20, 0),
                new("whm_tac", "Tetragrammaton", "Instant pure heal (+330 HP).", "Cura instantânea pura (+330 HP).", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.Heal, 330, 0),
                new("whm_ult", "Holy III", "Blinding light burst + Stun (1t)!", "Explosão de luz cegante + Stun (1t)!", PvpSkillKind.Ultimate, 225, 0, 0, 100, PvpEffectKind.Stun, 1, 1),
            ]));

        Register(new("SCH", "Scholar", "Scholar", PvpRole.Healer, JobWeaponStyle.Book,
            1050, 122, 116, 108, 0.16f,
            [
                new("sch_basic", "Broil IV", "Tactical arcane bolt. +25 Fairy Gauge.", "Raio tático arcano. +25 Gauge.", PvpSkillKind.Basic, 96, 0, 25, 0),
                new("sch_sig", "Chain Stratagem", "Strike + shreds enemy DEF (2t).", "Ataque + reduz DEF inimiga (2t).", PvpSkillKind.Signature, 142, 2, 20, 0, PvpEffectKind.DefDown, 28, 2),
                new("sch_tac", "Adloquium", "230 HP galvanize shield + 170 HP heal.", "Escudo de 230 HP + cura de 170 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 200, 2),
                new("sch_ult", "Seraphism", "Angelic radiance: high damage + heals 200 HP!", "Resplendor angelical: alto dano + cura 200 HP!", PvpSkillKind.Ultimate, 225, 0, 0, 100, PvpEffectKind.Heal, 200, 0),
            ]));

        Register(new("AST", "Astrologian", "Astrologian", PvpRole.Healer, JobWeaponStyle.StarGlobe,
            1050, 122, 112, 112, 0.18f,
            [
                new("ast_basic", "Fall Malefic", "Starlight beam. +25 Astral Gauge.", "Feixe estelar. +25 Gauge.", PvpSkillKind.Basic, 96, 0, 25, 0),
                new("ast_sig", "Earthly Star", "Cosmic detonation + heals 150 HP!", "Detonação cósmica + cura 150 HP!", PvpSkillKind.Signature, 150, 2, 20, 0, PvpEffectKind.Heal, 150, 0),
                new("ast_tac", "Essential Dignity", "Emergency astral heal (+340 HP).", "Cura astral de emergência (+340 HP).", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.Heal, 340, 0),
                new("ast_ult", "Macrocosmos", "Celestial burst + +25% ATK buff (2t)!", "Explosão celestial + buff de +25% ATK (2t)!", PvpSkillKind.Ultimate, 235, 0, 0, 100, PvpEffectKind.AtkBuff, 25, 2),
            ]));

        Register(new("SGE", "Sage", "Sage", PvpRole.Healer, JobWeaponStyle.Nouliths,
            1050, 128, 112, 110, 0.18f,
            [
                new("sge_basic", "Dosis III", "Laser noulith shot. +25 Addersgall.", "Disparo laser de nouliths. +25 Gauge.", PvpSkillKind.Basic, 98, 0, 25, 0),
                new("sge_sig", "Phlegma III", "Close-range noulith blast!", "Explosão de nouliths à queima-roupa!", PvpSkillKind.Signature, 168, 2, 20, 0),
                new("sge_tac", "Eukrasian Diagnosis", "240 HP barrier + 160 HP heal.", "Escudo de 240 HP + cura de 160 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 200, 2),
                new("sge_ult", "Pneuma", "Piercing beam dealing heavy damage + 220 HP heal!", "Feixe perfurante com alto dano + cura 220 HP!", PvpSkillKind.Ultimate, 230, 0, 0, 100, PvpEffectKind.Heal, 220, 0),
            ]));

        // ══════════════════════ LIMITED & ARTISAN FALLBACK ══════════════════════
        Register(new("BLU", "Blue Mage", "Blue Mage", PvpRole.MagicalDps, JobWeaponStyle.BlueCane,
            950, 162, 92, 112, 0.22f,
            [
                new("blu_basic", "Sonic Boom", "Fast wind blade. +25 Blue Gauge.", "Lâmina de vento veloz. +25 Gauge.", PvpSkillKind.Basic, 100, 0, 25, 0),
                new("blu_sig", "Nightbloom", "Venomous bloom + Bleed (2t).", "Flor venenosa + Sangramento (2t).", PvpSkillKind.Signature, 158, 2, 20, 0, PvpEffectKind.Bleed, 80, 2),
                new("blu_tac", "White Wind", "Restores 300 HP with soothing wind.", "Restaura 300 HP com vento curativo.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.Heal, 300, 0),
                new("blu_ult", "Final Sting", "Massive all-out stinger burst!", "Ferrão final com dano massivo!", PvpSkillKind.Ultimate, 280, 0, 0, 100),
            ]));

        Register(new("ADV", "Adventurer", "Aventureiro", PvpRole.Artisan, JobWeaponStyle.Hammer,
            1040, 130, 108, 108, 0.18f,
            [
                new("adv_basic", "Bonk", "Playful bonk! +25 Gauge.", "Pancada divertida! +25 Gauge.", PvpSkillKind.Basic, 96, 0, 25, 0),
                new("adv_sig", "Artisan Strike", "Masterwork strike with guaranteed crit!", "Golpe obra-prima com crítico garantido!", PvpSkillKind.Signature, 145, 2, 20, 0, PvpEffectKind.GuaranteedCrit),
                new("adv_tac", "Quick Mend", "200 HP barrier + 140 HP heal.", "Escudo de 200 HP + cura de 140 HP.", PvpSkillKind.Tactical, 0, 3, 15, 0, PvpEffectKind.ShieldAndHeal, 170, 2),
                new("adv_ult", "Frenzy Finisher", "All-out Frenzy combo!", "Combo Frenzy com força total!", PvpSkillKind.Ultimate, 240, 0, 0, 100),
            ]));
    }

    private static void Register(PvpJobKit kit) => Kits[kit.Abbrev] = kit;

    public static PvpJobKit Resolve(string? abbrev)
    {
        if (string.IsNullOrWhiteSpace(abbrev)) return Kits["ADV"];

        // Map base classes to their parent jobs
        var normalized = abbrev.Trim().ToUpperInvariant() switch
        {
            "GLA" => "PLD",
            "MRD" => "WAR",
            "CNJ" => "WHM",
            "PGL" => "MNK",
            "LNC" => "DRG",
            "ROG" => "NIN",
            "ARC" => "BRD",
            "THM" => "BLM",
            "ACN" => "SMN",
            "BST" => "WAR",
            var x => x,
        };

        return Kits.TryGetValue(normalized, out var kit) ? kit : Kits["ADV"];
    }

    public static IReadOnlyCollection<PvpJobKit> AllCombatKits() => Kits.Values;

    public static string RoleLabel(PvpRole role) => role switch
    {
        PvpRole.Tank => L.T("Tank", "Tank"),
        PvpRole.PhysicalDps => L.T("Physical DPS", "DPS Físico"),
        PvpRole.MagicalDps => L.T("Magical DPS", "DPS Mágico"),
        PvpRole.Healer => L.T("Healer", "Healer"),
        _ => L.T("Artisan", "Artesão"),
    };

    public static Vector4 RoleColor(PvpRole role) => role switch
    {
        PvpRole.Tank => new(0.27f, 0.56f, 0.98f, 1f),
        PvpRole.PhysicalDps => new(0.95f, 0.34f, 0.38f, 1f),
        PvpRole.MagicalDps => new(0.75f, 0.42f, 0.99f, 1f),
        PvpRole.Healer => new(0.28f, 0.87f, 0.52f, 1f),
        _ => new(0.98f, 0.78f, 0.25f, 1f),
    };
}
