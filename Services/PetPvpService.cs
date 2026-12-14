using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using PetFrenzy.Models;
using PetFrenzy.UI;

namespace PetFrenzy.Services;

public enum PvpMatchMode
{
    Arena = 0,
    LiveMatchmaking = 1,
    PrivateRoom = 2,
}

public enum PvpMatchPhase
{
    Idle = 0,
    Choosing = 1,
    WaitingOpponent = 2,
    Resolving = 3,
    Victory = 4,
    Defeat = 5,
    Draw = 6,
}

public sealed class ArenaOpponent
{
    public string Id { get; init; } = string.Empty;
    public string OwnerName { get; init; } = string.Empty;
    public string PetName { get; init; } = "Carby";
    public string Title { get; init; } = string.Empty;
    public PetSpecies Species { get; init; } = PetSpecies.Carbuncle;
    public PetAccessory Hat { get; init; } = PetAccessory.None;
    public PetOutfit Outfit { get; init; } = PetOutfit.None;
    public WeaponSkin WeaponSkin { get; init; } = WeaponSkin.Default;
    public int Level { get; init; } = 50;
    public string JobAbbrev { get; init; } = "WAR";
    public int Wins { get; init; }
    public bool IsRealPlayerSnapshot { get; init; }
}

public sealed class PvpFighterState
{
    public string OwnerName { get; set; } = string.Empty;
    public string PetName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public PetStateData VisualPet { get; set; } = new();
    public PvpJobKit Kit { get; set; } = PvpJobCatalog.Resolve("ADV");

    public int MaxHp { get; set; }
    public int Hp { get; set; }
    public int Shield { get; set; }
    public int Gauge { get; set; } // 0..100

    public int[] Cooldowns { get; set; } = new int[4];
    public int AtkBuffTurns { get; set; }
    public int AtkBuffPct { get; set; }
    public int DefDownTurns { get; set; }
    public int DefDownPct { get; set; }
    public int BleedTurns { get; set; }
    public int BleedDamage { get; set; }
    public int InvulnTurns { get; set; }
    public int DodgeTurns { get; set; }
    public int StunTurns { get; set; }

    public bool IsAlive => Hp > 0;
}

public enum PvpVfxKind
{
    Slash = 0,
    Explosion = 1,
    Beam = 2,
    Heal = 3,
    Shield = 4,
    BuffAura = 5,
    Debuff = 6,
}

public sealed class PvpVfxEvent
{
    public PvpVfxKind Kind { get; init; }
    public Vector4 PrimaryColor { get; init; } = Theme.YellowMain;
    public Vector4 SecondaryColor { get; init; } = Theme.PurpleBright;
    public bool TargetIsEnemy { get; init; }
    public float AgeSec { get; set; }
    public float DurationSec { get; init; } = 0.68f;
}

public sealed class PvpFloatingText
{
    public string Text { get; init; } = string.Empty;
    public Vector4 Color { get; init; } = Theme.TextWhite;
    public bool OnEnemySide { get; init; }
    public float AgeSec { get; set; }
    public float DurationSec { get; init; } = 1.35f;
    public float OffsetX { get; init; }
}

public sealed class PvpBattleSession
{
    public string MatchId { get; init; } = string.Empty;
    public PvpMatchMode Mode { get; init; }
    public bool IsPlayerOne { get; init; } = true;
    public PvpMatchPhase Phase { get; set; } = PvpMatchPhase.Choosing;
    public int TurnNumber { get; set; } = 1;
    public float TurnTimerSec { get; set; } = 25f;

    public PvpFighterState Player { get; init; } = new();
    public PvpFighterState Enemy { get; init; } = new();

    public int SelectedSkillIndex { get; set; } = -1;
    public int CurrentTurnSeed { get; set; }
    public bool LastFinishWasUltimate { get; set; }
    public bool RewardsGranted { get; set; }
    public int RewardCoins { get; set; }
    public int RewardXp { get; set; }

    public float PlayerShakeSec { get; set; }
    public float EnemyShakeSec { get; set; }
    public float PlayerAttackLungeSec { get; set; }
    public float EnemyAttackLungeSec { get; set; }
    public float PendingAiThinkDelaySec { get; set; }
    public float PendingSecondStrikeDelaySec { get; set; }
    public bool HasPendingSecondStrike { get; set; }
    public bool SecondStrikeIsPlayer { get; set; }
    public int SecondStrikeSkillIndex { get; set; }

    public List<string> Log { get; } = new();
    public List<PvpFloatingText> FloatingTexts { get; } = new();
    public List<PvpVfxEvent> ActiveVfx { get; } = new();
}

/// <summary>
/// Turn-based Pokémon-style Pet PvP engine supporting:
/// 1) Live Matchmaking Queue (with live searching count & estimated wait time),
/// 2) Private Room Duels via shareable code,
/// 3) Instant Arena battles against real player snapshots & Eorzean challengers.
/// </summary>
public sealed class PetPvpService : IDisposable
{
    private const string BaseApi = "https://n0wayplugins.discloud.app/api/petfrenzy/pvp";

    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly CancellationTokenSource cts = new();
    private readonly Random rng = new();
    private readonly object syncLock = new();
    private readonly ConcurrentQueue<Action> mainThreadQueue = new();

    private bool disposed;
    private double nextQueuePollSec;
    private double nextLobbyStatsPollSec;
    private double nextMatchPollSec;
    private double nextReadyPollSec;
    private double elapsedSec;
    private bool arenaLoadedOnce;
    private int lastSyncedLiveTurn;

    // ── Lobby & Matchmaking Live State ──
    public bool IsInQueue { get; private set; }
    public float QueueElapsedSec { get; private set; }
    public int SearchingCount { get; private set; }
    public int EstimatedWaitSec { get; private set; } = -1;
    public int ActiveMatchesCount { get; private set; }

    public string GetFormattedEstimatedWait()
    {
        if (!ServerOnline) return L.T("Offline", "Offline");
        // If someone is already waiting and we aren't queued yet, joining pairs immediately!
        if (!IsInQueue && SearchingCount >= 1) return L.T("Instant!", "Imediato!");
        if (EstimatedWaitSec < 0) return L.T("> 3 min", "> 3 min");
        if (EstimatedWaitSec <= 5) return L.T("~5s", "~5s");
        if (EstimatedWaitSec < 60) return $"~{EstimatedWaitSec}s";
        var mins = EstimatedWaitSec / 60;
        var secs = EstimatedWaitSec % 60;
        return secs == 0 ? $"~{mins} min" : $"~{mins}m {secs:00}s";
    }
    public bool ServerOnline { get; private set; } = true;
    public string StatusBanner { get; private set; } = string.Empty;

    // ── LoL-Style Ready Check State ──
    public bool IsReadyCheckActive { get; private set; }
    public string PendingReadyMatchId { get; private set; } = string.Empty;
    public ArenaOpponent? PendingReadyOpponent { get; private set; }
    public bool PendingReadyIsPlayerOne { get; private set; }
    public float ReadySecondsLeft { get; private set; }
    public bool MyReadyAccepted { get; private set; }
    public bool OpponentReadyAccepted { get; private set; }

    // ── Private Room State ──
    public string ActiveRoomCode { get; private set; } = string.Empty;
    public bool IsWaitingInRoom => !string.IsNullOrEmpty(ActiveRoomCode) && ActiveBattle == null;

    // ── Arena Opponents & Active Match ──
    public IReadOnlyList<ArenaOpponent> ArenaOpponents => arenaOpponents;
    private readonly List<ArenaOpponent> arenaOpponents = new();

    public PvpBattleSession? ActiveBattle { get; private set; }
    public bool BattleWindowOpen { get; set; }

    public PetPvpService()
    {
        SeedDefaultArenaOpponents();
        Plugin.Framework.Update += OnFrameworkUpdate;
    }

    public static string GetPlayerPvpId()
    {
        var cid = Plugin.PlayerState.ContentId;
        if (cid == 0) return "local-preview";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"PetFrenzy::PvP::v1::{cid}"));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    public PvpJobKit GetCurrentPlayerJobKit()
    {
        var job = Plugin.Sim.CurrentJob;
        return PvpJobCatalog.Resolve(job.Abbrev);
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (disposed || !Plugin.ClientState.IsLoggedIn) return;

        var dt = (float)Math.Clamp(framework.UpdateDelta.TotalSeconds, 0.0, 0.25);
        elapsedSec += dt;

        // Drain background HTTP callbacks safely onto the main Framework/ImGui thread
        while (mainThreadQueue.TryDequeue(out var act))
        {
            try { act(); } catch (Exception ex) { Plugin.Log.Warning(ex, "[PetPvp] mainThreadQueue action failed"); }
        }

        // Fetch Arena opponents once after login
        if (!arenaLoadedOnce && elapsedSec > 3.0)
        {
            arenaLoadedOnce = true;
            _ = RefreshArenaOpponentsAsync();
        }

        // Periodic lobby stats poll (searching count + estimated wait time)
        if (elapsedSec >= nextLobbyStatsPollSec)
        {
            nextLobbyStatsPollSec = elapsedSec + (IsInQueue ? 2.0 : 10.0);
            if (!IsInQueue && !IsWaitingInRoom && !IsReadyCheckActive)
                _ = PollLobbyStatsAsync();
        }

        // LoL-Style Ready Check countdown & polling
        if (IsReadyCheckActive)
        {
            ReadySecondsLeft = MathF.Max(0f, ReadySecondsLeft - dt);
            if (elapsedSec >= nextReadyPollSec)
            {
                nextReadyPollSec = elapsedSec + 1.0;
                _ = PollReadyCheckAsync();
            }
        }
        // Active Matchmaking Queue polling
        else if (IsInQueue)
        {
            QueueElapsedSec += dt;
            if (elapsedSec >= nextQueuePollSec)
            {
                nextQueuePollSec = elapsedSec + 1.5;
                _ = PollQueueStatusAsync();
            }
        }
        else if (IsWaitingInRoom)
        {
            QueueElapsedSec += dt;
            if (elapsedSec >= nextQueuePollSec)
            {
                nextQueuePollSec = elapsedSec + 1.5;
                _ = PollRoomStatusAsync();
            }
        }

        // Update active battle animations, timers & AI resolution
        var battle = ActiveBattle;
        if (battle != null)
        {
            UpdateBattleTick(battle, dt);
        }
    }

    private void UpdateBattleTick(PvpBattleSession b, float dt)
    {
        if (b.PlayerShakeSec > 0) b.PlayerShakeSec = MathF.Max(0, b.PlayerShakeSec - dt);
        if (b.EnemyShakeSec > 0) b.EnemyShakeSec = MathF.Max(0, b.EnemyShakeSec - dt);
        if (b.PlayerAttackLungeSec > 0) b.PlayerAttackLungeSec = MathF.Max(0, b.PlayerAttackLungeSec - dt);
        if (b.EnemyAttackLungeSec > 0) b.EnemyAttackLungeSec = MathF.Max(0, b.EnemyAttackLungeSec - dt);

        for (var i = b.FloatingTexts.Count - 1; i >= 0; i--)
        {
            b.FloatingTexts[i].AgeSec += dt;
            if (b.FloatingTexts[i].AgeSec >= b.FloatingTexts[i].DurationSec)
                b.FloatingTexts.RemoveAt(i);
        }

        for (var i = b.ActiveVfx.Count - 1; i >= 0; i--)
        {
            b.ActiveVfx[i].AgeSec += dt;
            if (b.ActiveVfx[i].AgeSec >= b.ActiveVfx[i].DurationSec)
                b.ActiveVfx.RemoveAt(i);
        }

        if (b.Phase is PvpMatchPhase.Victory or PvpMatchPhase.Defeat or PvpMatchPhase.Draw)
            return;

        // Staggered second strike inside a turn (Pokémon pacing: strike 1 -> ~0.95s pause -> strike 2)
        if (b.HasPendingSecondStrike)
        {
            b.PendingSecondStrikeDelaySec -= dt;
            if (b.PendingSecondStrikeDelaySec <= 0f)
            {
                b.HasPendingSecondStrike = false;
                CompleteSecondStrikeAndEndTurn(b);
            }
            return;
        }

        // Arena AI "thinking" delay (1.3s - 2.9s randomized so it feels like a real player choosing a move)
        if (b.Mode == PvpMatchMode.Arena && b.Phase == PvpMatchPhase.WaitingOpponent)
        {
            b.PendingAiThinkDelaySec -= dt;
            if (b.PendingAiThinkDelaySec <= 0f)
            {
                var aiSkill = ChooseAiSkill(b.Enemy, b.Player);
                BeginTurnResolution(b, b.SelectedSkillIndex, aiSkill);
            }
            return;
        }

        // Live match turn timer & polling
        if (b.Mode is PvpMatchMode.LiveMatchmaking or PvpMatchMode.PrivateRoom)
        {
            b.TurnTimerSec = MathF.Max(0f, b.TurnTimerSec - dt);
            if (b.Phase == PvpMatchPhase.Choosing && b.TurnTimerSec <= 0.1f)
            {
                // Auto-pick Basic attack on timeout so live matches never stall
                SubmitSkill(0);
            }

            if (elapsedSec >= nextMatchPollSec)
            {
                nextMatchPollSec = elapsedSec + 1.4;
                _ = PollLiveMatchAsync(b);
            }
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  ARENA (INSTANT BATTLES AGAINST REAL SNAPSHOTS & EORZEAN CHALLENGERS)
    // ════════════════════════════════════════════════════════════════════════

    public void StartArenaBattle(ArenaOpponent opponent)
    {
        if (IsInQueue) LeaveQueue();
        ActiveRoomCode = string.Empty;

        var playerFighter = BuildLocalFighter();
        var enemyFighter = BuildOpponentFighter(opponent);

        var session = new PvpBattleSession
        {
            MatchId = $"arena-{Guid.NewGuid():N}"[..14],
            Mode = PvpMatchMode.Arena,
            Phase = PvpMatchPhase.Choosing,
            TurnNumber = 1,
            TurnTimerSec = 0f,
            Player = playerFighter,
            Enemy = enemyFighter,
        };

        session.Log.Add(L.T(
            $"A wild {enemyFighter.PetName} ({enemyFighter.Kit.Abbrev} • {PvpJobCatalog.RoleLabel(enemyFighter.Kit.Role)}) appeared!",
            $"Um {enemyFighter.PetName} ({enemyFighter.Kit.Abbrev} • {PvpJobCatalog.RoleLabel(enemyFighter.Kit.Role)}) desafiou você!"));
        session.Log.Add(L.T(
            $"Go, {playerFighter.PetName} ({playerFighter.Kit.Abbrev})! Choose your skill!",
            $"Vai, {playerFighter.PetName} ({playerFighter.Kit.Abbrev})! Escolha sua skill!"));

        ActiveBattle = session;
        BattleWindowOpen = true;
    }

    public void StartQuickTrainingBattle()
    {
        if (arenaOpponents.Count == 0) SeedDefaultArenaOpponents();
        var pick = arenaOpponents[rng.Next(arenaOpponents.Count)];
        StartArenaBattle(pick);
    }

    public void SubmitSkill(int skillIndex)
    {
        var b = ActiveBattle;
        if (b == null || b.Phase != PvpMatchPhase.Choosing) return;
        if (skillIndex < 0 || skillIndex >= 4) return;

        var skill = b.Player.Kit.Skills[skillIndex];
        if (!CanUseSkill(b.Player, skillIndex)) return;

        b.SelectedSkillIndex = skillIndex;

        if (b.Mode == PvpMatchMode.Arena)
        {
            // Human-like opponent think delay (1.3s to 2.9s) before resolving the turn
            b.Phase = PvpMatchPhase.WaitingOpponent;
            b.PendingAiThinkDelaySec = 1.3f + (float)rng.NextDouble() * 1.6f;
            return;
        }

        // Live match: send action to Discloud backend
        b.Phase = PvpMatchPhase.WaitingOpponent;
        _ = SendLiveActionAsync(b, skillIndex);
    }

    public void ForfeitMatch()
    {
        var b = ActiveBattle;
        if (b == null) return;

        if (b.Phase is not (PvpMatchPhase.Victory or PvpMatchPhase.Defeat or PvpMatchPhase.Draw))
        {
            b.Phase = PvpMatchPhase.Defeat;
            b.Log.Add(L.T("You forfeited the match.", "Você desistiu da partida."));
            FinalizeMatchOutcome(b, won: false, draw: false);
            if (b.Mode is PvpMatchMode.LiveMatchmaking or PvpMatchMode.PrivateRoom)
                _ = SendLiveForfeitAsync(b.MatchId);
        }
    }

    public void CloseBattle()
    {
        ActiveBattle = null;
        BattleWindowOpen = false;
    }

    public static bool CanUseSkill(PvpFighterState f, int index)
    {
        if (index < 0 || index >= f.Kit.Skills.Length) return false;
        var sk = f.Kit.Skills[index];
        if (f.Cooldowns[index] > 0) return false;
        if (sk.GaugeCost > 0 && f.Gauge < sk.GaugeCost) return false;
        return true;
    }

    // ════════════════════════════════════════════════════════════════════════
    //  TURN RESOLUTION ENGINE (POKÉMON STYLE)
    // ════════════════════════════════════════════════════════════════════════

    private void BeginTurnResolution(PvpBattleSession b, int playerSkillIdx, int enemySkillIdx, int? syncSeed = null)
    {
        var p = b.Player;
        var e = b.Enemy;
        b.Phase = PvpMatchPhase.Resolving;
        b.CurrentTurnSeed = syncSeed ?? rng.Next(1, int.MaxValue);

        var orderRng = new Random(b.CurrentTurnSeed);

        // Higher SPD acts first (deterministic tie-break using syncSeed + IsPlayerOne so both clients match!)
        bool playerFirst;
        if (p.Kit.BaseSpd != e.Kit.BaseSpd)
        {
            playerFirst = p.Kit.BaseSpd > e.Kit.BaseSpd;
        }
        else
        {
            var p1GoesFirst = orderRng.Next(2) == 0;
            playerFirst = b.IsPlayerOne ? p1GoesFirst : !p1GoesFirst;
        }

        if (playerFirst)
        {
            ExecuteFighterSkill(b, attacker: p, defender: e, playerSkillIdx, attackerIsPlayer: true, new Random(b.CurrentTurnSeed ^ 0x1A2B3C));
            if (e.IsAlive)
            {
                b.HasPendingSecondStrike = true;
                b.SecondStrikeIsPlayer = false;
                b.SecondStrikeSkillIndex = enemySkillIdx;
                b.PendingSecondStrikeDelaySec = 0.95f;
                return;
            }
        }
        else
        {
            ExecuteFighterSkill(b, attacker: e, defender: p, enemySkillIdx, attackerIsPlayer: false, new Random(b.CurrentTurnSeed ^ 0x1A2B3C));
            if (p.IsAlive)
            {
                b.HasPendingSecondStrike = true;
                b.SecondStrikeIsPlayer = true;
                b.SecondStrikeSkillIndex = playerSkillIdx;
                b.PendingSecondStrikeDelaySec = 0.95f;
                return;
            }
        }

        FinishTurnAfterStrikes(b);
    }

    private void CompleteSecondStrikeAndEndTurn(PvpBattleSession b)
    {
        var p = b.Player;
        var e = b.Enemy;
        var strikeRng = new Random(b.CurrentTurnSeed ^ 0x4D5E6F);

        if (b.SecondStrikeIsPlayer)
        {
            if (p.IsAlive && e.IsAlive)
                ExecuteFighterSkill(b, attacker: p, defender: e, b.SecondStrikeSkillIndex, attackerIsPlayer: true, strikeRng);
        }
        else
        {
            if (e.IsAlive && p.IsAlive)
                ExecuteFighterSkill(b, attacker: e, defender: p, b.SecondStrikeSkillIndex, attackerIsPlayer: false, strikeRng);
        }

        FinishTurnAfterStrikes(b);
    }

    private void FinishTurnAfterStrikes(PvpBattleSession b)
    {
        var p = b.Player;
        var e = b.Enemy;

        // End-of-turn Bleed ticks & status/cooldown decay
        if (p.IsAlive && e.IsAlive)
        {
            ApplyEndOfTurnTicks(b, p, isPlayer: true);
            if (p.IsAlive && e.IsAlive)
                ApplyEndOfTurnTicks(b, e, isPlayer: false);
        }

        TickCooldownsAndStatuses(p);
        TickCooldownsAndStatuses(e);

        // Check outcome
        if (!e.IsAlive && !p.IsAlive)
        {
            b.Phase = PvpMatchPhase.Draw;
            b.Log.Add(L.T("Double KO! It's a draw!", "Nocaute duplo! Empate!"));
            FinalizeMatchOutcome(b, won: false, draw: true);
        }
        else if (!e.IsAlive)
        {
            b.Phase = PvpMatchPhase.Victory;
            b.Log.Add(L.T($"{e.PetName} fainted! {p.PetName} WINS!", $"{e.PetName} caiu! {p.PetName} VENCEU!"));
            FinalizeMatchOutcome(b, won: true, draw: false);
        }
        else if (!p.IsAlive)
        {
            b.Phase = PvpMatchPhase.Defeat;
            b.Log.Add(L.T($"{p.PetName} fainted! {e.PetName} wins...", $"{p.PetName} caiu! {e.PetName} venceu..."));
            FinalizeMatchOutcome(b, won: false, draw: false);
        }
        else
        {
            b.TurnNumber++;
            b.SelectedSkillIndex = -1;
            b.TurnTimerSec = 25f;
            b.Phase = PvpMatchPhase.Choosing;
        }
    }

    private void ExecuteFighterSkill(PvpBattleSession b, PvpFighterState attacker, PvpFighterState defender, int skillIdx, bool attackerIsPlayer, Random turnRng)
    {
        if (!attacker.IsAlive) return;

        if (attacker.StunTurns > 0)
        {
            attacker.StunTurns = 0;
            b.Log.Add(L.T($"{attacker.PetName} is stunned and can't move!", $"{attacker.PetName} está atordoado e perdeu o turno!"));
            SpawnFloat(b, L.T("STUNNED!", "STUN!"), Theme.YellowMain, onEnemySide: !attackerIsPlayer);
            return;
        }

        if (skillIdx < 0 || skillIdx >= attacker.Kit.Skills.Length || !CanUseSkill(attacker, skillIdx))
            skillIdx = 0;

        var sk = attacker.Kit.Skills[skillIdx];

        // Spend gauge or gain gauge, set cooldown
        if (sk.GaugeCost > 0) attacker.Gauge = Math.Max(0, attacker.Gauge - sk.GaugeCost);
        if (sk.GaugeGain > 0) attacker.Gauge = Math.Min(100, attacker.Gauge + sk.GaugeGain);
        if (sk.Cooldown > 0) attacker.Cooldowns[skillIdx] = sk.Cooldown + 1; // +1 because end-of-turn decrements by 1

        if (attackerIsPlayer) b.PlayerAttackLungeSec = 0.25f;
        else b.EnemyAttackLungeSec = 0.25f;

        // Offensive damage
        if (sk.Power > 0)
        {
            SpawnOffensiveVfx(b, attacker.Kit.Role, sk, targetIsEnemy: attackerIsPlayer);

            if (defender.InvulnTurns > 0)
            {
                b.Log.Add(L.T($"{attacker.PetName} used {sk.Name}, but {defender.PetName} is INVULNERABLE!",
                    $"{attacker.PetName} usou {sk.Name}, mas {defender.PetName} está INVULNERÁVEL!"));
                SpawnFloat(b, L.T("IMMUNE!", "IMUNE!"), Theme.YellowMain, onEnemySide: attackerIsPlayer);
            }
            else if (defender.DodgeTurns > 0)
            {
                defender.DodgeTurns = 0;
                b.Log.Add(L.T($"{attacker.PetName} used {sk.Name}, but {defender.PetName} dodged it!",
                    $"{attacker.PetName} usou {sk.Name}, mas {defender.PetName} esquivou!"));
                SpawnFloat(b, L.T("DODGE!", "ESQUIVA!"), Theme.CyanAccent, onEnemySide: attackerIsPlayer);
            }
            else
            {
                var atkEff = attacker.Kit.BaseAtk * (attacker.AtkBuffTurns > 0 ? (1f + attacker.AtkBuffPct / 100f) : 1f);
                var defEff = defender.Kit.BaseDef * (defender.DefDownTurns > 0 ? MathF.Max(0.55f, 1f - defender.DefDownPct / 100f) : 1f);

                var isCrit = sk.Effect == PvpEffectKind.GuaranteedCrit || turnRng.NextDouble() < attacker.Kit.CritChance;
                var variance = 0.92f + (float)turnRng.NextDouble() * 0.16f;
                var raw = sk.Power * (atkEff / MathF.Max(40f, defEff)) * variance * (isCrit ? 1.45f : 1.0f);
                var dmg = Math.Max(18, (int)MathF.Round(raw));

                // Absorb with shield first
                var absorbed = Math.Min(defender.Shield, dmg);
                defender.Shield -= absorbed;
                var hpDmg = dmg - absorbed;
                defender.Hp = Math.Max(0, defender.Hp - hpDmg);

                // Defender gains +12 gauge when taking a hit (comeback mechanic)
                defender.Gauge = Math.Min(100, defender.Gauge + 12);

                if (attackerIsPlayer) b.EnemyShakeSec = 0.30f;
                else b.PlayerShakeSec = 0.30f;

                if (attackerIsPlayer && !defender.IsAlive && sk.Kind == PvpSkillKind.Ultimate)
                    b.LastFinishWasUltimate = true;

                var critTag = isCrit ? L.T(" CRIT!", " CRÍTICO!") : string.Empty;
                var shieldTag = absorbed > 0 ? L.T($" ({absorbed} blocked)", $" ({absorbed} bloqueado)") : string.Empty;
                b.Log.Add(L.T($"{attacker.PetName} used {sk.Name}!{critTag} {dmg} dmg{shieldTag}.",
                    $"{attacker.PetName} usou {sk.Name}!{critTag} {dmg} de dano{shieldTag}."));

                SpawnFloat(b, isCrit ? $"★ -{dmg}!" : $"-{dmg}",
                    isCrit ? Theme.YellowMain : Theme.RedDanger,
                    onEnemySide: attackerIsPlayer);
            }
        }
        else
        {
            b.Log.Add(L.T($"{attacker.PetName} used {sk.Name}!", $"{attacker.PetName} usou {sk.Name}!"));
        }

        // Secondary / utility effects
        ApplySkillEffect(b, attacker, defender, sk, attackerIsPlayer);
    }

    private void ApplySkillEffect(PvpBattleSession b, PvpFighterState attacker, PvpFighterState defender, PvpSkillDef sk, bool attackerIsPlayer)
    {
        switch (sk.Effect)
        {
            case PvpEffectKind.Shield:
                attacker.Shield = Math.Min(attacker.MaxHp / 2, attacker.Shield + sk.EffectValue);
                SpawnVfx(b, PvpVfxKind.Shield, Theme.CyanAccent, Theme.PurpleBright, targetIsEnemy: !attackerIsPlayer, duration: 0.75f);
                SpawnFloat(b, $"+{sk.EffectValue} SHD", Theme.CyanAccent, onEnemySide: !attackerIsPlayer);
                break;

            case PvpEffectKind.Heal:
                var healed = Math.Min(attacker.MaxHp - attacker.Hp, sk.EffectValue);
                attacker.Hp += healed;
                SpawnVfx(b, PvpVfxKind.Heal, Theme.GreenAccent, Theme.YellowMain, targetIsEnemy: !attackerIsPlayer, duration: 0.78f);
                if (healed > 0)
                    SpawnFloat(b, $"+{healed} HP", Theme.GreenAccent, onEnemySide: !attackerIsPlayer);
                break;

            case PvpEffectKind.ShieldAndHeal:
                var shd = sk.EffectValue;
                var hl = Math.Min(attacker.MaxHp - attacker.Hp, (int)(sk.EffectValue * 0.85f));
                attacker.Shield = Math.Min(attacker.MaxHp / 2, attacker.Shield + shd);
                attacker.Hp += hl;
                SpawnVfx(b, PvpVfxKind.Shield, Theme.CyanAccent, Theme.GreenAccent, targetIsEnemy: !attackerIsPlayer, duration: 0.78f);
                SpawnVfx(b, PvpVfxKind.Heal, Theme.GreenAccent, Theme.YellowMain, targetIsEnemy: !attackerIsPlayer, duration: 0.78f);
                SpawnFloat(b, $"+{hl} HP / +{shd} SHD", Theme.GreenAccent, onEnemySide: !attackerIsPlayer);
                break;

            case PvpEffectKind.Invuln:
                attacker.InvulnTurns = Math.Max(attacker.InvulnTurns, sk.EffectTurns + 1);
                SpawnVfx(b, PvpVfxKind.Shield, Theme.YellowMain, Theme.TextWhite, targetIsEnemy: !attackerIsPlayer, duration: 0.85f);
                SpawnFloat(b, L.T("INVULN!", "INVULNERÁVEL!"), Theme.YellowMain, onEnemySide: !attackerIsPlayer);
                break;

            case PvpEffectKind.Dodge:
                attacker.DodgeTurns = Math.Max(attacker.DodgeTurns, sk.EffectTurns + 1);
                SpawnVfx(b, PvpVfxKind.BuffAura, Theme.CyanAccent, Theme.TextWhite, targetIsEnemy: !attackerIsPlayer, duration: 0.72f);
                SpawnFloat(b, L.T("EVADE READY", "ESQUIVA!"), Theme.CyanAccent, onEnemySide: !attackerIsPlayer);
                break;

            case PvpEffectKind.AtkBuff:
                attacker.AtkBuffTurns = Math.Max(attacker.AtkBuffTurns, sk.EffectTurns + 1);
                attacker.AtkBuffPct = Math.Max(attacker.AtkBuffPct, sk.EffectValue);
                SpawnVfx(b, PvpVfxKind.BuffAura, Theme.OrangeAccent, Theme.YellowMain, targetIsEnemy: !attackerIsPlayer, duration: 0.72f);
                SpawnFloat(b, $"+{sk.EffectValue}% ATK", Theme.OrangeAccent, onEnemySide: !attackerIsPlayer);
                break;

            case PvpEffectKind.DefDown when defender.IsAlive && defender.InvulnTurns <= 0:
                defender.DefDownTurns = Math.Max(defender.DefDownTurns, sk.EffectTurns + 1);
                defender.DefDownPct = Math.Max(defender.DefDownPct, sk.EffectValue);
                SpawnVfx(b, PvpVfxKind.Debuff, Theme.PinkAccent, Theme.PurpleBright, targetIsEnemy: attackerIsPlayer, duration: 0.70f);
                SpawnFloat(b, $"-{sk.EffectValue}% DEF", Theme.PinkAccent, onEnemySide: attackerIsPlayer);
                break;

            case PvpEffectKind.Stun when defender.IsAlive && defender.InvulnTurns <= 0:
                defender.StunTurns = 1;
                SpawnVfx(b, PvpVfxKind.Debuff, Theme.YellowMain, Theme.OrangeAccent, targetIsEnemy: attackerIsPlayer, duration: 0.75f);
                SpawnFloat(b, L.T("STUNNED!", "ATORDOADO!"), Theme.YellowMain, onEnemySide: attackerIsPlayer);
                break;

            case PvpEffectKind.Bleed when defender.IsAlive && defender.InvulnTurns <= 0:
                defender.BleedTurns = Math.Max(defender.BleedTurns, sk.EffectTurns + 1);
                defender.BleedDamage = Math.Max(defender.BleedDamage, sk.EffectValue);
                SpawnVfx(b, PvpVfxKind.Debuff, Theme.RedDanger, Theme.PinkAccent, targetIsEnemy: attackerIsPlayer, duration: 0.70f);
                SpawnFloat(b, L.T("BLEED!", "SANGRAMENTO!"), Theme.RedDanger, onEnemySide: attackerIsPlayer);
                break;
        }
    }

    private void ApplyEndOfTurnTicks(PvpBattleSession b, PvpFighterState f, bool isPlayer)
    {
        if (f.BleedTurns > 0 && f.BleedDamage > 0 && f.IsAlive)
        {
            var bleed = f.BleedDamage;
            f.Hp = Math.Max(0, f.Hp - bleed);
            b.Log.Add(L.T($"{f.PetName} suffers {bleed} bleed damage.", $"{f.PetName} sofreu {bleed} de sangramento."));
            SpawnFloat(b, $"-{bleed} BLEED", Theme.PinkAccent, onEnemySide: !isPlayer);
        }
    }

    private static void TickCooldownsAndStatuses(PvpFighterState f)
    {
        for (var i = 0; i < f.Cooldowns.Length; i++)
            if (f.Cooldowns[i] > 0) f.Cooldowns[i]--;

        if (f.AtkBuffTurns > 0) f.AtkBuffTurns--;
        if (f.DefDownTurns > 0) f.DefDownTurns--;
        if (f.BleedTurns > 0) f.BleedTurns--;
        if (f.InvulnTurns > 0) f.InvulnTurns--;
        if (f.DodgeTurns > 0) f.DodgeTurns--;
    }

    private int ChooseAiSkill(PvpFighterState ai, PvpFighterState target)
    {
        // 1. Use Ultimate as soon as gauge is 100
        if (CanUseSkill(ai, 3)) return 3;

        // 2. Use Tactical (heal/shield/invuln/dodge) if HP < 60% or opponent has full Ultimate gauge
        var hpPct = ai.Hp / (float)Math.Max(1, ai.MaxHp);
        if (CanUseSkill(ai, 2) && (hpPct < 0.62f || target.Gauge >= 90 || rng.NextDouble() < 0.25))
            return 2;

        // 3. Use Signature skill whenever off cooldown
        if (CanUseSkill(ai, 1)) return 1;

        // 4. Fallback to Basic
        return 0;
    }

    private static void SpawnVfx(PvpBattleSession b, PvpVfxKind kind, Vector4 primary, Vector4 secondary, bool targetIsEnemy, float duration = 0.68f)
    {
        b.ActiveVfx.Add(new PvpVfxEvent
        {
            Kind = kind,
            PrimaryColor = primary,
            SecondaryColor = secondary,
            TargetIsEnemy = targetIsEnemy,
            DurationSec = duration,
        });
    }

    private static void SpawnOffensiveVfx(PvpBattleSession b, PvpRole role, PvpSkillDef sk, bool targetIsEnemy)
    {
        if (sk.Kind == PvpSkillKind.Ultimate)
        {
            if (role is PvpRole.MagicalDps or PvpRole.Healer)
            {
                SpawnVfx(b, PvpVfxKind.Beam, PvpJobCatalog.RoleColor(role), Theme.YellowMain, targetIsEnemy, 0.78f);
                SpawnVfx(b, PvpVfxKind.Explosion, Theme.YellowMain, PvpJobCatalog.RoleColor(role), targetIsEnemy, 0.82f);
            }
            else
            {
                SpawnVfx(b, PvpVfxKind.Slash, Theme.YellowMain, Theme.RedDanger, targetIsEnemy, 0.72f);
                SpawnVfx(b, PvpVfxKind.Explosion, Theme.OrangeAccent, Theme.YellowMain, targetIsEnemy, 0.82f);
            }
            return;
        }

        switch (role)
        {
            case PvpRole.MagicalDps:
                SpawnVfx(b, PvpVfxKind.Beam, new Vector4(0.78f, 0.36f, 1.00f, 1f), Theme.OrangeAccent, targetIsEnemy, 0.65f);
                break;
            case PvpRole.Healer:
                SpawnVfx(b, PvpVfxKind.Beam, Theme.CyanAccent, Theme.YellowMain, targetIsEnemy, 0.65f);
                break;
            case PvpRole.Tank:
                SpawnVfx(b, PvpVfxKind.Slash, Theme.OrangeAccent, Theme.YellowMain, targetIsEnemy, 0.62f);
                break;
            default:
                SpawnVfx(b, PvpVfxKind.Slash, Theme.RedDanger, Theme.YellowMain, targetIsEnemy, 0.62f);
                break;
        }
    }

    private void SpawnFloat(PvpBattleSession b, string text, Vector4 color, bool onEnemySide)
    {
        b.FloatingTexts.Add(new PvpFloatingText
        {
            Text = text,
            Color = color,
            OnEnemySide = onEnemySide,
            OffsetX = (float)(rng.NextDouble() * 44.0 - 22.0),
        });
    }

    private void FinalizeMatchOutcome(PvpBattleSession b, bool won, bool draw)
    {
        if (b.RewardsGranted) return;
        b.RewardsGranted = true;

        var pet = Plugin.Config.Pet;
        pet.EnsureCollections();

        var isLive = b.Mode is PvpMatchMode.LiveMatchmaking or PvpMatchMode.PrivateRoom;
        var coins = won ? (isLive ? 45 : 28) : (draw ? 18 : 10);
        var xp = won ? (isLive ? 110 : 70) : (draw ? 45 : 25);

        b.RewardCoins = coins;
        b.RewardXp = xp;

        if (won)
        {
            pet.PetPvpWins++;
            pet.PetPvpWinStreak++;
            if (pet.PetPvpWinStreak > pet.PetPvpBestStreak)
                pet.PetPvpBestStreak = pet.PetPvpWinStreak;
            if (b.LastFinishWasUltimate)
                pet.PetPvpUltimateFinishes++;

            // Group roles into Tank / DPS / Healer for Tactical Mastermind achievement
            var roleKey = b.Player.Kit.Role switch
            {
                PvpRole.Tank => "Tank",
                PvpRole.Healer => "Healer",
                _ => "DPS",
            };
            pet.PetPvpRolesWon.Add(roleKey);
        }
        else if (!draw)
        {
            pet.PetPvpLosses++;
            pet.PetPvpWinStreak = 0;
        }

        Plugin.Sim.GrantPvpReward(won, b.Enemy.PetName, coins, xp);
        Plugin.Achievements?.EvaluateNow();

        if (b.Mode is PvpMatchMode.LiveMatchmaking or PvpMatchMode.PrivateRoom && !string.IsNullOrEmpty(b.MatchId))
        {
            var pid = GetPlayerPvpId();
            var mid = b.MatchId;
            _ = PostJsonDetailedAsync($"{BaseApi}/match/{Uri.EscapeDataString(mid)}/finish", new { playerId = pid });
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  LIVE MATCHMAKING QUEUE, LOL READY CHECK & PRIVATE ROOMS (DISCLOUD API)
    // ════════════════════════════════════════════════════════════════════════

    public void JoinQueue()
    {
        if (IsInQueue || IsReadyCheckActive || ActiveBattle != null) return;
        ActiveRoomCode = string.Empty;
        IsInQueue = true;
        QueueElapsedSec = 0f;
        StatusBanner = L.T("Searching for an opponent...", "Procurando oponente na fila...");
        // Capture snapshot on main Framework thread before launching async HTTP!
        var snap = BuildSnapshotPayload();
        _ = JoinQueueAsync(snap);
    }

    public void LeaveQueue()
    {
        if (!IsInQueue) return;
        IsInQueue = false;
        QueueElapsedSec = 0f;
        StatusBanner = string.Empty;
        var pid = GetPlayerPvpId();
        _ = PostJsonDetailedAsync($"{BaseApi}/queue/leave", new { playerId = pid });
    }

    public void AcceptReadyCheck()
    {
        if (!IsReadyCheckActive || MyReadyAccepted) return;
        MyReadyAccepted = true;
        var mid = PendingReadyMatchId;
        var pid = GetPlayerPvpId();
        _ = SendReadyResponseAsync(mid, pid, accept: true);
    }

    public void DeclineReadyCheck()
    {
        if (!IsReadyCheckActive) return;
        var mid = PendingReadyMatchId;
        var pid = GetPlayerPvpId();
        ClearReadyCheck();
        StatusBanner = L.T("You declined the match.", "Você recusou a partida.");
        _ = SendReadyResponseAsync(mid, pid, accept: false);
    }

    private void ClearReadyCheck()
    {
        IsReadyCheckActive = false;
        PendingReadyMatchId = string.Empty;
        PendingReadyOpponent = null;
        ReadySecondsLeft = 0f;
        MyReadyAccepted = false;
        OpponentReadyAccepted = false;
    }

    private void EnterReadyCheck(string matchId, ArenaOpponent opponent, bool isPlayerOne, int secondsLeft)
    {
        IsInQueue = false;
        QueueElapsedSec = 0f;
        ActiveRoomCode = string.Empty;
        StatusBanner = string.Empty;

        IsReadyCheckActive = true;
        PendingReadyMatchId = matchId;
        PendingReadyOpponent = opponent;
        PendingReadyIsPlayerOne = isPlayerOne;
        ReadySecondsLeft = Math.Clamp(secondsLeft, 5, 20);
        MyReadyAccepted = false;
        OpponentReadyAccepted = false;
        nextReadyPollSec = elapsedSec + 0.8;

        Plugin.ChatGui.Print(L.T(
            $"[PetFrenzy] ⚔ MATCH FOUND vs {opponent.PetName} [{opponent.JobAbbrev}]! Accept within {secondsLeft}s!",
            $"[PetFrenzy] ⚔ PARTIDA ENCONTRADA contra {opponent.PetName} [{opponent.JobAbbrev}]! Aceite em {secondsLeft}s!"));
    }

    public void CreatePrivateRoom()
    {
        if (ActiveBattle != null || IsReadyCheckActive) return;
        if (IsInQueue) LeaveQueue();
        QueueElapsedSec = 0f;
        StatusBanner = L.T("Creating private duel room...", "Criando sala privada de duelo...");
        var snap = BuildSnapshotPayload();
        _ = CreateRoomAsync(snap);
    }

    public void JoinPrivateRoom(string code)
    {
        var clean = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(clean) || ActiveBattle != null || IsReadyCheckActive) return;
        if (IsInQueue) LeaveQueue();
        StatusBanner = L.T($"Joining room {clean}...", $"Entrando na sala {clean}...");
        var snap = BuildSnapshotPayload();
        _ = JoinRoomAsync(clean, snap);
    }

    public void CancelPrivateRoom()
    {
        if (string.IsNullOrEmpty(ActiveRoomCode)) return;
        var code = ActiveRoomCode;
        var pid = GetPlayerPvpId();
        ActiveRoomCode = string.Empty;
        StatusBanner = string.Empty;
        _ = PostJsonDetailedAsync($"{BaseApi}/room/leave", new { playerId = pid, roomCode = code });
    }

    private object BuildSnapshotPayload()
    {
        var pet = Plugin.Config.Pet;
        var kit = GetCurrentPlayerJobKit();
        return new
        {
            playerId = GetPlayerPvpId(),
            ownerName = Plugin.ObjectTable.LocalPlayer?.Name.TextValue ?? "Adventurer",
            petName = pet.Name,
            title = pet.EquippedTitle,
            species = (int)pet.Species,
            hat = (int)pet.EquippedAccessory,
            outfit = (int)pet.EquippedOutfit,
            weaponSkin = (int)pet.EquippedWeaponSkin,
            level = pet.Level,
            jobAbbrev = kit.Abbrev,
            wins = pet.PetPvpWins,
        };
    }

    private async Task PollLobbyStatsAsync()
    {
        try
        {
            var resp = await http.GetAsync($"{BaseApi}/queue/stats", cts.Token);
            if (!resp.IsSuccessStatusCode) { ServerOnline = false; return; }
            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            mainThreadQueue.Enqueue(() =>
            {
                ServerOnline = true;
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.TryGetProperty("searchingCount", out var sc)) SearchingCount = sc.GetInt32();
                if (root.TryGetProperty("estimatedWaitSec", out var ew)) EstimatedWaitSec = ew.GetInt32();
                if (root.TryGetProperty("activeMatches", out var am)) ActiveMatchesCount = am.GetInt32();
            });
        }
        catch
        {
            ServerOnline = false;
        }
    }

    private async Task JoinQueueAsync(object snapshotPayload)
    {
        var (ok, body, status) = await PostJsonDetailedAsync($"{BaseApi}/queue/join", snapshotPayload);
        mainThreadQueue.Enqueue(() =>
        {
            if (!ok)
            {
                ServerOnline = status > 0;
                IsInQueue = false;
                StatusBanner = status == 0
                    ? L.T("Could not reach Discloud server.", "Não foi possível conectar na Discloud.")
                    : L.T($"Queue error (HTTP {status}): {ExtractError(body)}", $"Erro na fila (HTTP {status}): {ExtractError(body)}");
                return;
            }
            ServerOnline = true;
            ApplyQueueResponse(body);
        });
    }

    private async Task PollQueueStatusAsync()
    {
        var pid = GetPlayerPvpId();
        try
        {
            var resp = await http.GetAsync($"{BaseApi}/queue/status?playerId={Uri.EscapeDataString(pid)}", cts.Token);
            if (!resp.IsSuccessStatusCode) return;
            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            mainThreadQueue.Enqueue(() => ApplyQueueResponse(body));
        }
        catch { }
    }

    private void ApplyQueueResponse(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var root = doc.RootElement;
        if (root.TryGetProperty("searchingCount", out var sc)) SearchingCount = sc.GetInt32();
        if (root.TryGetProperty("estimatedWaitSec", out var ew)) EstimatedWaitSec = ew.GetInt32();
        if (root.TryGetProperty("activeMatches", out var am)) ActiveMatchesCount = am.GetInt32();

        if (root.TryGetProperty("matched", out var matched) && matched.GetBoolean()
            && root.TryGetProperty("matchId", out var midEl)
            && root.TryGetProperty("opponent", out var oppEl))
        {
            var mid = midEl.GetString() ?? "live";
            var opp = ParseOpponentElement(oppEl);
            var isP1 = root.TryGetProperty("isPlayerOne", out var p1El) && p1El.GetBoolean();
            var reqReady = root.TryGetProperty("requiresReadyCheck", out var rcEl) && rcEl.GetBoolean();
            var readyLeft = root.TryGetProperty("readySecondsLeft", out var rlEl) ? rlEl.GetInt32() : 15;

            if (reqReady)
                EnterReadyCheck(mid, opp, isP1, readyLeft);
            else
            {
                IsInQueue = false;
                QueueElapsedSec = 0f;
                StatusBanner = string.Empty;
                StartLiveBattle(mid, opp, PvpMatchMode.LiveMatchmaking, isP1);
            }
        }
    }

    private async Task SendReadyResponseAsync(string matchId, string playerId, bool accept)
    {
        var (ok, body, _) = await PostJsonDetailedAsync($"{BaseApi}/match/{Uri.EscapeDataString(matchId)}/ready", new { playerId, accept });
        if (!ok || !accept) return;

        mainThreadQueue.Enqueue(() =>
        {
            if (!IsReadyCheckActive || PendingReadyMatchId != matchId) return;
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("status", out var stEl) && stEl.GetString() == "active" && PendingReadyOpponent != null)
                {
                    var opp = PendingReadyOpponent;
                    var isP1 = PendingReadyIsPlayerOne;
                    ClearReadyCheck();
                    StartLiveBattle(matchId, opp, PvpMatchMode.LiveMatchmaking, isP1);
                }
            }
            catch { }
        });
    }

    private async Task PollReadyCheckAsync()
    {
        var mid = PendingReadyMatchId;
        var pid = GetPlayerPvpId();
        if (string.IsNullOrEmpty(mid)) return;

        try
        {
            var resp = await http.GetAsync($"{BaseApi}/match/{Uri.EscapeDataString(mid)}?playerId={Uri.EscapeDataString(pid)}", cts.Token);
            if (!resp.IsSuccessStatusCode) return;
            var body = await resp.Content.ReadAsStringAsync(cts.Token);

            mainThreadQueue.Enqueue(() =>
            {
                if (!IsReadyCheckActive || PendingReadyMatchId != mid) return;
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.TryGetProperty("readySecondsLeft", out var rl)) ReadySecondsLeft = rl.GetInt32();
                if (root.TryGetProperty("myAccepted", out var ma)) MyReadyAccepted = ma.GetBoolean();
                if (root.TryGetProperty("opponentAccepted", out var oa)) OpponentReadyAccepted = oa.GetBoolean();

                var status = root.TryGetProperty("status", out var st) ? (st.GetString() ?? "") : "";
                if (status == "active" && PendingReadyOpponent != null)
                {
                    var opp = PendingReadyOpponent;
                    var isP1 = PendingReadyIsPlayerOne;
                    ClearReadyCheck();
                    StartLiveBattle(mid, opp, PvpMatchMode.LiveMatchmaking, isP1);
                }
                else if (status == "cancelled" || (root.TryGetProperty("cancelled", out var c) && c.GetBoolean()))
                {
                    var requeued = root.TryGetProperty("requeued", out var rq) && rq.GetBoolean();
                    ClearReadyCheck();
                    if (requeued)
                    {
                        IsInQueue = true;
                        StatusBanner = L.T(
                            "Opponent declined or timed out — returned you to the front of the queue!",
                            "Oponente recusou ou não aceitou a tempo — você voltou para a fila!");
                    }
                    else
                    {
                        StatusBanner = L.T("Match ready check expired.", "Tempo do Ready Check expirou.");
                    }
                }
            });
        }
        catch { }
    }

    private async Task CreateRoomAsync(object snapshotPayload)
    {
        var (ok, body, status) = await PostJsonDetailedAsync($"{BaseApi}/room/create", snapshotPayload);
        mainThreadQueue.Enqueue(() =>
        {
            if (!ok)
            {
                ServerOnline = status > 0;
                StatusBanner = status == 0
                    ? L.T("Could not reach Discloud server for private room.", "Não foi possível conectar na Discloud para sala privada.")
                    : L.T($"Create room failed (HTTP {status}): {ExtractError(body)}", $"Erro ao criar sala (HTTP {status}): {ExtractError(body)}");
                return;
            }
            ServerOnline = true;
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("roomCode", out var rc))
            {
                ActiveRoomCode = rc.GetString() ?? string.Empty;
                StatusBanner = L.T($"Waiting for friend in room {ActiveRoomCode}...", $"Aguardando amigo na sala {ActiveRoomCode}...");
            }
        });
    }

    private async Task JoinRoomAsync(string code, object snapshotPayload)
    {
        var payload = new
        {
            roomCode = code,
            player = snapshotPayload,
        };
        var (ok, body, status) = await PostJsonDetailedAsync($"{BaseApi}/room/join", payload);
        mainThreadQueue.Enqueue(() =>
        {
            if (!ok)
            {
                var err = ExtractError(body);
                StatusBanner = status == 0
                    ? L.T("Could not reach Discloud server.", "Não foi possível conectar na Discloud.")
                    : L.T($"Room {code}: {err}", $"Sala {code}: {err}");
                return;
            }
            ServerOnline = true;
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("matched", out var m) && m.GetBoolean()
                && root.TryGetProperty("matchId", out var mid)
                && root.TryGetProperty("opponent", out var opp))
            {
                var isP1 = root.TryGetProperty("isPlayerOne", out var p1El) && p1El.GetBoolean();
                ActiveRoomCode = string.Empty;
                StatusBanner = string.Empty;
                StartLiveBattle(mid.GetString() ?? "room", ParseOpponentElement(opp), PvpMatchMode.PrivateRoom, isP1);
            }
        });
    }

    private async Task PollRoomStatusAsync()
    {
        var code = ActiveRoomCode;
        var pid = GetPlayerPvpId();
        if (string.IsNullOrEmpty(code)) return;
        try
        {
            var resp = await http.GetAsync($"{BaseApi}/room/status?roomCode={Uri.EscapeDataString(code)}&playerId={Uri.EscapeDataString(pid)}", cts.Token);
            if (!resp.IsSuccessStatusCode) return;
            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            mainThreadQueue.Enqueue(() =>
            {
                if (ActiveRoomCode != code) return;
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.TryGetProperty("matched", out var m) && m.GetBoolean()
                    && root.TryGetProperty("matchId", out var mid)
                    && root.TryGetProperty("opponent", out var opp))
                {
                    var isP1 = root.TryGetProperty("isPlayerOne", out var p1El) && p1El.GetBoolean();
                    ActiveRoomCode = string.Empty;
                    StatusBanner = string.Empty;
                    StartLiveBattle(mid.GetString() ?? "room", ParseOpponentElement(opp), PvpMatchMode.PrivateRoom, isP1);
                }
            });
        }
        catch { }
    }

    private void StartLiveBattle(string matchId, ArenaOpponent opponent, PvpMatchMode mode, bool isPlayerOne)
    {
        var playerFighter = BuildLocalFighter();
        var enemyFighter = BuildOpponentFighter(opponent);

        var session = new PvpBattleSession
        {
            MatchId = matchId,
            Mode = mode,
            IsPlayerOne = isPlayerOne,
            Phase = PvpMatchPhase.Choosing,
            TurnNumber = 1,
            TurnTimerSec = 25f,
            Player = playerFighter,
            Enemy = enemyFighter,
        };

        session.Log.Add(L.T(
            $"LIVE MATCH vs {enemyFighter.PetName} ({enemyFighter.OwnerName} • {enemyFighter.Kit.Abbrev})!",
            $"DUELO AO VIVO contra {enemyFighter.PetName} ({enemyFighter.OwnerName} • {enemyFighter.Kit.Abbrev})!"));

        lastSyncedLiveTurn = 0;
        ActiveBattle = session;
        BattleWindowOpen = true;
    }

    private async Task SendLiveActionAsync(PvpBattleSession b, int skillIndex)
    {
        var pid = GetPlayerPvpId();
        var mid = b.MatchId;
        var turn = b.TurnNumber;
        await PostJsonDetailedAsync($"{BaseApi}/match/{Uri.EscapeDataString(mid)}/action", new
        {
            playerId = pid,
            turn,
            skillIndex,
        });
    }

    private async Task SendLiveForfeitAsync(string matchId)
    {
        var pid = GetPlayerPvpId();
        await PostJsonDetailedAsync($"{BaseApi}/match/{Uri.EscapeDataString(matchId)}/forfeit", new
        {
            playerId = pid,
        });
    }

    private async Task PollLiveMatchAsync(PvpBattleSession b)
    {
        var pid = GetPlayerPvpId();
        var mid = b.MatchId;
        try
        {
            var resp = await http.GetAsync($"{BaseApi}/match/{Uri.EscapeDataString(mid)}?playerId={Uri.EscapeDataString(pid)}", cts.Token);
            if (!resp.IsSuccessStatusCode) return;

            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            mainThreadQueue.Enqueue(() =>
            {
                if (ActiveBattle != b) return;
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;

                if (root.TryGetProperty("opponentForfeited", out var of) && of.GetBoolean())
                {
                    b.Enemy.Hp = 0;
                    b.Phase = PvpMatchPhase.Victory;
                    b.Log.Add(L.T("Opponent forfeited! You WIN!", "Oponente desistiu! Você VENCEU!"));
                    FinalizeMatchOutcome(b, won: true, draw: false);
                    return;
                }

                if (root.TryGetProperty("resolvedTurn", out var rtEl))
                {
                    var resolvedTurn = rtEl.GetInt32();
                    if (resolvedTurn >= b.TurnNumber && resolvedTurn > lastSyncedLiveTurn)
                    {
                        lastSyncedLiveTurn = resolvedTurn;
                        var mySkill = root.TryGetProperty("mySkillIndex", out var ms) ? ms.GetInt32() : Math.Max(0, b.SelectedSkillIndex);
                        var oppSkill = root.TryGetProperty("opponentSkillIndex", out var os) ? os.GetInt32() : 0;
                        var turnSeed = root.TryGetProperty("turnSeed", out var ts) ? ts.GetInt32() : 1337;
                        BeginTurnResolution(b, mySkill, oppSkill, turnSeed);
                    }
                }
            });
        }
        catch { }
    }

    public async Task RefreshArenaOpponentsAsync()
    {
        try
        {
            var resp = await http.GetAsync($"{BaseApi}/arena/opponents?exclude={Uri.EscapeDataString(GetPlayerPvpId())}", cts.Token);
            if (!resp.IsSuccessStatusCode) return;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(cts.Token));
            if (!doc.RootElement.TryGetProperty("opponents", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return;

            var fetched = new List<ArenaOpponent>();
            foreach (var item in arr.EnumerateArray())
            {
                fetched.Add(ParseOpponentElement(item, isReal: true));
            }

            if (fetched.Count > 0)
            {
                lock (syncLock)
                {
                    arenaOpponents.Clear();
                    arenaOpponents.AddRange(fetched);
                    AppendDefaultArenaOpponents(minTotal: 8);
                }
            }
        }
        catch { }
    }

    private static ArenaOpponent ParseOpponentElement(JsonElement el, bool isReal = true)
    {
        return new ArenaOpponent
        {
            Id = el.TryGetProperty("playerId", out var id) ? (id.GetString() ?? "") : Guid.NewGuid().ToString("N"),
            OwnerName = el.TryGetProperty("ownerName", out var on) ? (on.GetString() ?? "Adventurer") : "Adventurer",
            PetName = el.TryGetProperty("petName", out var pn) ? (pn.GetString() ?? "Carby") : "Carby",
            Title = el.TryGetProperty("title", out var ti) ? (ti.GetString() ?? "") : "",
            Species = el.TryGetProperty("species", out var sp) ? (PetSpecies)sp.GetInt32() : PetSpecies.Carbuncle,
            Hat = el.TryGetProperty("hat", out var h) ? (PetAccessory)h.GetInt32() : PetAccessory.None,
            Outfit = el.TryGetProperty("outfit", out var o) ? (PetOutfit)o.GetInt32() : PetOutfit.None,
            WeaponSkin = el.TryGetProperty("weaponSkin", out var ws) ? (WeaponSkin)ws.GetInt32() : WeaponSkin.Default,
            Level = el.TryGetProperty("level", out var lv) ? lv.GetInt32() : 50,
            JobAbbrev = el.TryGetProperty("jobAbbrev", out var jb) ? (jb.GetString() ?? "WAR") : "WAR",
            Wins = el.TryGetProperty("wins", out var w) ? w.GetInt32() : 0,
            IsRealPlayerSnapshot = isReal,
        };
    }

    private async Task<(bool Ok, string Body, int StatusCode)> PostJsonDetailedAsync(string url, object payload)
    {
        try
        {
            var body = JsonSerializer.Serialize(payload);
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var resp = await http.PostAsync(url, content, cts.Token);
            var text = await resp.Content.ReadAsStringAsync(cts.Token);
            return (resp.IsSuccessStatusCode, text, (int)resp.StatusCode);
        }
        catch
        {
            return (false, string.Empty, 0);
        }
    }

    private static string ExtractError(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "Server error";
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err))
                return err.GetString() ?? "Server error";
        }
        catch { }
        return body.Length > 80 ? body[..80] : body;
    }

    private PvpFighterState BuildLocalFighter()
    {
        var pet = Plugin.Config.Pet;
        var kit = GetCurrentPlayerJobKit();
        return new PvpFighterState
        {
            OwnerName = Plugin.ObjectTable.LocalPlayer?.Name.TextValue ?? "You",
            PetName = pet.Name,
            Title = pet.EquippedTitle,
            VisualPet = pet,
            Kit = kit,
            MaxHp = kit.BaseHp,
            Hp = kit.BaseHp,
        };
    }

    private static PvpFighterState BuildOpponentFighter(ArenaOpponent opp)
    {
        var kit = PvpJobCatalog.Resolve(opp.JobAbbrev);
        var visual = new PetStateData
        {
            Species = opp.Species,
            Name = opp.PetName,
            IsHatched = true,
            Level = Math.Clamp(opp.Level, 1, 100),
            EquippedAccessory = opp.Hat,
            EquippedOutfit = opp.Outfit,
            EquippedWeaponSkin = opp.WeaponSkin,
        };
        visual.EnsureCollections();

        return new PvpFighterState
        {
            OwnerName = opp.OwnerName,
            PetName = opp.PetName,
            Title = opp.Title,
            VisualPet = visual,
            Kit = kit,
            MaxHp = kit.BaseHp,
            Hp = kit.BaseHp,
        };
    }

    private void SeedDefaultArenaOpponents()
    {
        arenaOpponents.Clear();
        AppendDefaultArenaOpponents(minTotal: 8);
    }

    private void AppendDefaultArenaOpponents(int minTotal)
    {
        ArenaOpponent[] presets =
        [
            new() { Id = "bot_war", OwnerName = "Eorzea Arena", PetName = "Brimstone", Title = "Frenzy Legend", Species = PetSpecies.ShepherdDog, Hat = PetAccessory.Bandana, Level = 75, JobAbbrev = "WAR", Wins = 14 },
            new() { Id = "bot_blm", OwnerName = "Eorzea Arena", PetName = "Cinder", Title = "Arena Gladiator", Species = PetSpecies.Deviruchi, Hat = PetAccessory.WizardHat, Level = 80, JobAbbrev = "BLM", Wins = 19 },
            new() { Id = "bot_whm", OwnerName = "Eorzea Arena", PetName = "Kupo Bell", Title = "Eorzean Veteran", Species = PetSpecies.Moogle, Hat = PetAccessory.GoldenHalo, Level = 68, JobAbbrev = "WHM", Wins = 11 },
            new() { Id = "bot_vpr", OwnerName = "Eorzea Arena", PetName = "Mochi Fang", Title = "Hot Streak", Species = PetSpecies.FatCat, Hat = PetAccessory.Sunglasses, Level = 85, JobAbbrev = "VPR", Wins = 22 },
            new() { Id = "bot_pct", OwnerName = "Eorzea Arena", PetName = "Carby Tint", Title = "Tactical Master", Species = PetSpecies.Carbuncle, Hat = PetAccessory.CuteBow, Level = 72, JobAbbrev = "PCT", Wins = 16 },
            new() { Id = "bot_pld", OwnerName = "Eorzea Arena", PetName = "Sir Wasshoi", Title = "Boss Brawler", Species = PetSpecies.Namazu, Hat = PetAccessory.RoyalCrown, Level = 90, JobAbbrev = "PLD", Wins = 27 },
            new() { Id = "bot_sam", OwnerName = "Eorzea Arena", PetName = "Kaze", Title = "Limit Breaker", Species = PetSpecies.FluffyKitty, Hat = PetAccessory.Bandana, Level = 82, JobAbbrev = "SAM", Wins = 18 },
            new() { Id = "bot_sge", OwnerName = "Eorzea Arena", PetName = "Noulith", Title = "Arena Rookie", Species = PetSpecies.Carbuncle, Hat = PetAccessory.CelestialDiadem, Level = 60, JobAbbrev = "SGE", Wins = 9 },
        ];

        foreach (var p in presets)
        {
            if (arenaOpponents.Count >= minTotal) break;
            if (!arenaOpponents.Any(x => x.Id == p.Id))
                arenaOpponents.Add(p);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Plugin.Framework.Update -= OnFrameworkUpdate;
        if (IsInQueue) LeaveQueue();
        if (!string.IsNullOrEmpty(ActiveRoomCode)) CancelPrivateRoom();
        cts.Cancel();
        cts.Dispose();
        http.Dispose();
    }
}
