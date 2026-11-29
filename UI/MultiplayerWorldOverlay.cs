using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy.UI;

/// <summary>
/// Renders other PetFrenzy players' companions in world space (Above Nameplate, Above Head, or Near Shoulder)
/// using FFXIV's native GetNamePlateWorldPosition / GetHeight + screen-space pixel anchoring so zoom NEVER drifts.
/// Optimized with a 300ms ObjectTable -> RemotePetPeer cache, zero per-frame string allocations,
/// distance-sorted cap, and batched single-clip fullscreen drawing.
/// </summary>
public sealed class MultiplayerWorldOverlay
{
    private const long CacheRefreshIntervalMs = 300;

    // NEVER cache IPlayerCharacter references across frames (native GameObject* memory can be freed when a player zones/enters an instance!).
    // Store only (ObjectTableIndex, EntityId, Peer, DistSq) and resolve live via O(1) Plugin.ObjectTable[index] each frame.
    private readonly List<(int ObjIndex, uint EntityId, RemotePetPeer Peer, float DistSq)> cachedTargets = new(32);
    private long lastCacheRefreshMs;
    private int lastPeersGeneration = -1;
    private uint lastTerritoryId;

    public void Draw()
    {
        var cfg = Plugin.Config;
        if (!cfg.MultiplayerEnabled || !cfg.MultiplayerShowWorldPets)
            return;
        if (!Plugin.ClientState.IsLoggedIn)
        {
            cachedTargets.Clear();
            return;
        }

        // Instant zero-cost exit when no other PetFrenzy players are in this zone!
        var mp = Plugin.Multiplayer;
        if (mp.ZonePeerCount <= 0)
        {
            cachedTargets.Clear();
            return;
        }

        if (cfg.HideHudInCutscene &&
            (Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent] || Plugin.Condition[ConditionFlag.WatchingCutscene]))
            return;

        var local = Plugin.ObjectTable.LocalPlayer;
        if (local == null) return;

        var localPos = local.Position;
        var maxDistSq = cfg.MultiplayerWorldMaxDistance * cfg.MultiplayerWorldMaxDistance;
        var maxPets = Math.Clamp(cfg.MultiplayerWorldMaxPets, 4, 30);
        var now = Environment.TickCount64;
        var territoryId = Plugin.ClientState.TerritoryType;

        // Refresh ObjectTable index -> RemotePetPeer matching every ~300ms (or on territory / sync change)
        var peersGen = mp.PeersGeneration;
        if (territoryId != lastTerritoryId || now - lastCacheRefreshMs >= CacheRefreshIntervalMs || peersGen != lastPeersGeneration)
        {
            lastTerritoryId = territoryId;
            lastCacheRefreshMs = now;
            lastPeersGeneration = peersGen;
            RebuildVisibleCache(local.EntityId, localPos, maxDistSq, maxPets, cfg, mp);
        }

        if (cachedTargets.Count == 0)
            return;

        var scale = Math.Clamp(cfg.MultiplayerWorldPetScale, 0.30f, 1.00f);
        var uiScale = ImGuiHelpers.GlobalScale;
        var baseSizePx = 88f * scale * uiScale;
        var anchorMode = Math.Clamp(cfg.MultiplayerWorldPetAnchor, 0, 2);
        var fineOffsetY = Math.Clamp(cfg.MultiplayerWorldPetOffsetY, -80f, 80f) * uiScale;
        var dl = ImGui.GetBackgroundDrawList();
        var animTime = Plugin.Sim.AnimTimeSec;
        var objTableLen = Plugin.ObjectTable.Length;

        for (var i = 0; i < cachedTargets.Count; i++)
        {
            var (objIdx, entityId, peer, _) = cachedTargets[i];
            if ((uint)objIdx >= (uint)objTableLen) continue;

            // Live O(1) lookup from Dalamud's ObjectTable — guaranteed safe if the player just zoned into an instance!
            var obj = Plugin.ObjectTable[objIdx];
            if (obj is not IPlayerCharacter pc || pc.EntityId != entityId || pc.Address == nint.Zero)
                continue;

            var distSq = Vector3.DistanceSquared(localPos, pc.Position);
            if (distSq > maxDistSq) continue;

            // Compute exact native anchor point in 3D + zoom-independent 2D pixel offset!
            var worldAnchor = ComputeAnchorWorldPos(pc, anchorMode);
            if (!Plugin.GameGui.WorldToScreen(worldAnchor, out var screenPos))
                continue;

            // Gentle distance scaling (Nameplate mode stays mostly constant like FFXIV nameplates!)
            var dist = MathF.Sqrt(distSq);
            var distFactor = anchorMode == 0
                ? Math.Clamp(1.02f - dist * 0.005f, 0.80f, 1.02f)
                : Math.Clamp(1.08f - dist * 0.010f, 0.68f, 1.08f);
            var sizePx = baseSizePx * distFactor;

            // Zoom-independent 2D screen-space offset
            var screenOffsetY = anchorMode switch
            {
                0 => -44f * uiScale + fineOffsetY, // Sits cleanly right above Name + Title!
                1 => -6f * uiScale + fineOffsetY,  // Perched right on top of the character's head
                _ => 12f * uiScale + fineOffsetY,  // Floating beside the character's shoulder
            };

            var anchorY = screenPos.Y + screenOffsetY;

            // Instant local status reaction for 0ms combat / death responsiveness
            var liveMood = peer.Mood;
            var liveWeaponDrawn = peer.IsWeaponDrawn;
            if (pc.CurrentHp == 0)
            {
                liveMood = PetMood.Crying;
                liveWeaponDrawn = false;
            }
            else if ((pc.StatusFlags & StatusFlags.InCombat) != 0)
            {
                if (liveMood is PetMood.Idle or PetMood.Sleeping or PetMood.Happy)
                    liveMood = PetMood.Cheering;
                liveWeaponDrawn = true;
            }

            var weaponStyle = peer.ShowWeapon ? peer.Job.Weapon : JobWeaponStyle.None;
            var minPos = new Vector2(screenPos.X - sizePx * 0.5f, anchorY - sizePx * 0.88f);

            // BackgroundDrawList is already fullscreen -> unclipFullScreen: false batches all world pets into 1 GPU draw call!
            PetCanvasRenderer.DrawPetInDrawList(
                dl,
                minPos,
                peer.PetData,
                liveMood,
                animTime,
                0f,
                sizePx,
                weaponStyle,
                liveWeaponDrawn,
                hovered: false,
                unclipFullScreen: false);

            // Optional mini speech bubble above the remote pet (off by default)
            if (cfg.MultiplayerShowRemoteSpeechBubbles && !string.IsNullOrEmpty(peer.SpeechBubble) && dist < 24f)
            {
                var txtSize = ImGui.CalcTextSize(peer.SpeechBubble);
                var padX = 7f;
                var padY = 3f;
                var bW = txtSize.X + padX * 2f;
                var bH = txtSize.Y + padY * 2f;
                var bMin = new Vector2(screenPos.X - bW * 0.5f, minPos.Y - bH - 4f);
                var bMax = new Vector2(screenPos.X + bW * 0.5f, minPos.Y - 4f);
                dl.AddRectFilled(bMin, bMax, Theme.Rgba(0.11f, 0.02f, 0.22f, 0.88f), 8f);
                dl.AddRect(bMin, bMax, Theme.Rgba(1.0f, 0.90f, 0.0f, 0.78f), 8f);
                dl.AddText(new Vector2(bMin.X + padX, bMin.Y + padY), Theme.Rgba(1.0f, 0.94f, 0.45f, 0.96f), peer.SpeechBubble);
            }

            // Optional compact pet label (Name Lv.X)
            if (cfg.MultiplayerShowWorldPetLabels)
            {
                var lbl = peer.PetData.IsHatched
                    ? $"{peer.PetData.Name} Lv.{peer.PetData.Level}"
                    : $"{peer.PetData.Name} (Egg)";
                var lblSize = ImGui.CalcTextSize(lbl);
                var lMin = new Vector2(screenPos.X - lblSize.X * 0.5f - 5f, minPos.Y + sizePx - 2f);
                var lMax = new Vector2(screenPos.X + lblSize.X * 0.5f + 5f, minPos.Y + sizePx + lblSize.Y + 2f);
                dl.AddRectFilled(lMin, lMax, Theme.Rgba(0.07f, 0.01f, 0.14f, 0.78f), 5f);
                dl.AddText(new Vector2(lMin.X + 5f, lMin.Y + 1f), Theme.Rgba(0.95f, 0.93f, 1.0f, 0.92f), lbl);
            }
        }
    }

    private void RebuildVisibleCache(uint localEntityId, Vector3 localPos, float maxDistSq, int maxPets, Configuration cfg, PetMultiplayerService mp)
    {
        cachedTargets.Clear();

        var len = Plugin.ObjectTable.Length;
        for (var idx = 0; idx < len; idx++)
        {
            var obj = Plugin.ObjectTable[idx];
            if (obj is not IPlayerCharacter pc || pc.Address == nint.Zero) continue;
            if (pc.EntityId == localEntityId) continue;

            var distSq = Vector3.DistanceSquared(localPos, pc.Position);
            if (distSq > maxDistSq) continue;

            var key = PetMultiplayerService.MakePlayerKey(pc.Name.TextValue, pc.HomeWorld.RowId);
            if (string.IsNullOrEmpty(key)) continue;

            if (!mp.TryGetPeer(key, out var peer))
                continue;

            if (peer.IsParty && cfg.MultiplayerShowPartyPets && cfg.MultiplayerHideWorldPetForParty)
                continue;

            cachedTargets.Add((idx, pc.EntityId, peer, distSq));
        }

        if (cachedTargets.Count > maxPets)
        {
            cachedTargets.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
            cachedTargets.RemoveRange(maxPets, cachedTargets.Count - maxPets);
        }
    }

    private static unsafe Vector3 ComputeAnchorWorldPos(IPlayerCharacter pc, int anchorMode)
    {
        var basePos = pc.Position;
        var modelHeight = 1.65f;

        if (pc.Address != nint.Zero)
        {
            var go = (GameObject*)pc.Address;
            if (go != null)
            {
                var h = go->GetHeight();
                if (h > 0.35f && h < 4.5f)
                    modelHeight = h;

                if (anchorMode == 0)
                {
                    FFXIVClientStructs.FFXIV.Common.Math.Vector3 npPos = default;
                    go->GetNamePlateWorldPosition(&npPos);
                    if (npPos.Y != 0f || npPos.X != 0f || npPos.Z != 0f)
                        return new Vector3(npPos.X, npPos.Y, npPos.Z);
                }
            }
        }

        if (anchorMode == 2)
        {
            var rot = pc.Rotation;
            var rightX = MathF.Cos(rot);
            var rightZ = -MathF.Sin(rot);
            return new Vector3(
                basePos.X + rightX * 0.44f,
                basePos.Y + modelHeight * 0.80f,
                basePos.Z + rightZ * 0.44f);
        }

        return new Vector3(basePos.X, basePos.Y + modelHeight, basePos.Z);
    }
}
