using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using PetFrenzy.Models;
using PetFrenzy.Services;

namespace PetFrenzy.UI;

/// <summary>
/// League-of-Legends-style "MATCH FOUND!" Ready Check popup.
/// Appears centered on screen even when the Dashboard is closed, with a 15-second countdown,
/// opponent Job preview, Accept / Decline buttons, and live opponent-ready status.
/// </summary>
public sealed class PvpMatchFoundWindow : Window
{
    public PvpMatchFoundWindow() : base("⚔ MATCH FOUND!###PetFrenzyMatchFound",
        ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.AlwaysAutoResize)
    {
        RespectCloseHotkey = false;
    }

    public override void PreDraw()
    {
        var vp = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(vp.GetCenter(), ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        ImGui.SetNextWindowSize(new Vector2(390f, 0f), ImGuiCond.Always);

        ImGui.PushStyleColor(ImGuiCol.WindowBg, SidebarTab.WindowBg);
        ImGui.PushStyleColor(ImGuiCol.TitleBg, Theme.PurpleMain);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, Theme.PurpleMain);
        ImGui.PushStyleColor(ImGuiCol.Border, Theme.YellowMain);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 2.0f);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(1);
        ImGui.PopStyleColor(4);
    }

    public override void Draw()
    {
        var pvp = Plugin.Pvp;
        if (!pvp.IsReadyCheckActive || pvp.PendingReadyOpponent == null)
        {
            IsOpen = false;
            return;
        }

        var pushedColors = Theme.PushTheme();
        var pushedVars = Theme.PushStyleVars();

        try
        {
            var opp = pvp.PendingReadyOpponent;
            var kit = PvpJobCatalog.Resolve(opp.JobAbbrev);
            var roleCol = PvpJobCatalog.RoleColor(kit.Role);

            // Centered glowing header
            var title = L.T("⚔ MATCH FOUND!", "⚔ PARTIDA ENCONTRADA!");
            var titleW = ImGui.CalcTextSize(title).X * 1.25f;
            ImGui.SetCursorPosX(MathF.Max(12f, (ImGui.GetWindowWidth() - titleW) * 0.5f));
            ImGui.SetWindowFontScale(1.25f);
            ImGui.TextColored(Theme.YellowMain, title);
            ImGui.SetWindowFontScale(1.0f);

            ImGui.Dummy(new Vector2(0f, 4f));

            // Opponent info card
            var availW = ImGui.GetContentRegionAvail().X;
            ImGui.BeginChild("##MatchFoundOppCard", new Vector2(availW, 64f), true, ImGuiWindowFlags.NoScrollbar);
            ImGui.TextColored(Theme.TextWhite, $"{opp.PetName}  [{kit.Abbrev}]");
            ImGui.SameLine();
            ImGui.TextColored(roleCol, $"• {PvpJobCatalog.RoleLabel(kit.Role)}");
            ImGui.TextColored(Theme.TextMuted, $"{opp.OwnerName}  •  Lv.{opp.Level}  •  {opp.Wins}W");
            ImGui.EndChild();

            ImGui.Dummy(new Vector2(0f, 8f));

            // 15s Countdown Progress Bar
            var frac = Math.Clamp(pvp.ReadySecondsLeft / 15f, 0f, 1f);
            var barOrigin = ImGui.GetCursorScreenPos();
            var barEnd = barOrigin + new Vector2(availW, 14f);
            var dl = ImGui.GetWindowDrawList();
            dl.AddRectFilled(barOrigin, barEnd, Theme.ColU32(Theme.BgSurface), 7f);
            if (frac > 0.01f)
            {
                var fillCol = pvp.ReadySecondsLeft <= 5f ? Theme.RedDanger : Theme.YellowMain;
                dl.AddRectFilled(barOrigin, new Vector2(barOrigin.X + availW * frac, barEnd.Y), Theme.ColU32(fillCol), 7f);
            }
            ImGui.Dummy(new Vector2(availW, 16f));

            var timerTxt = L.T(
                $"Time remaining: {MathF.Ceiling(pvp.ReadySecondsLeft):0}s",
                $"Tempo restante: {MathF.Ceiling(pvp.ReadySecondsLeft):0}s");
            ImGui.SetCursorPosX(MathF.Max(12f, (ImGui.GetWindowWidth() - ImGui.CalcTextSize(timerTxt).X) * 0.5f));
            ImGui.TextColored(pvp.ReadySecondsLeft <= 5f ? Theme.RedDanger : Theme.TextLight, timerTxt);

            ImGui.Dummy(new Vector2(0f, 8f));

            if (pvp.MyReadyAccepted)
            {
                var dots = new string('.', 1 + ((int)(Plugin.Sim.AnimTimeSec * 2.5f) % 3));
                var waitTxt = L.T(
                    $"Accepted! Waiting for opponent{dots}",
                    $"Aceito! Aguardando oponente aceitar{dots}");
                ImGui.SetCursorPosX(MathF.Max(12f, (ImGui.GetWindowWidth() - ImGui.CalcTextSize(waitTxt).X) * 0.5f));
                ImGui.TextColored(Theme.GreenAccent, waitTxt);
            }
            else
            {
                var btnW = (availW - 10f) * 0.5f;
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.14f, 0.62f, 0.36f, 1f));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.18f, 0.74f, 0.44f, 1f));
                if (ImGui.Button(L.T("ACCEPT", "ACEITAR"), new Vector2(btnW, 38f)))
                    pvp.AcceptReadyCheck();
                ImGui.PopStyleColor(2);

                ImGui.SameLine(0f, 10f);

                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.66f, 0.14f, 0.22f, 1f));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.80f, 0.20f, 0.28f, 1f));
                if (ImGui.Button(L.T("DECLINE", "RECUSAR"), new Vector2(btnW, 38f)))
                    pvp.DeclineReadyCheck();
                ImGui.PopStyleColor(2);
            }
        }
        finally
        {
            ImGui.PopStyleVar(pushedVars);
            ImGui.PopStyleColor(pushedColors);
        }
    }
}
