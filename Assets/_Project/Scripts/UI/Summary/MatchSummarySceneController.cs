using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Panahon.V2.Audio;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.UI.Summary
{
    /// <summary>
    /// Drives MatchSummary.unity: FIFO podium leaderboard, Timeline Collapse screen, Rematch, and Menu return.
    /// </summary>
    public class MatchSummarySceneController : MonoBehaviour
    {
        private ServiceContainer container;
        private AudioService audioService;

        private void Start()
        {
            container = AppCompositionBootstrap.EnsureInitialized();
            container.TryGetService(out audioService);

            MatchResultSnapshot result = container.Session.EnsureStandaloneMockSummary();
            BuildUi(result);
        }

        private void BuildUi(MatchResultSnapshot result)
        {
            Canvas canvas = DuelystUiPrimitives.CreateRootCanvas("MatchSummaryCanvas");
            var safe = DuelystUiPrimitives.CreateSafeAreaRoot(canvas.transform);
            DuelystUiPrimitives.CreateStretchPanel("Bg", canvas.transform, DuelystUiPrimitives.BgDark);

            var box = DuelystUiPrimitives.CreateRect("SummaryBox", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(920, 680), Vector2.zero);
            Color accent = result.IsTimelineCollapse ? new Color(0.92f, 0.26f, 0.26f) : DuelystUiPrimitives.GoldAccent;
            DuelystUiPrimitives.AddFrame(box, DuelystUiPrimitives.PanelDark, accent);

            string headline = result.IsTimelineCollapse
                ? "TIMELINE COLLAPSE: ALL OPERATIVES LOST"
                : result.EndReason == "time"
                    ? "TIME EXPIRED: FINAL STANDINGS LOCKED IN"
                    : "TIMELINE RESTORATION ACCOMPLISHED";

            DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("Headline", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(840, 56), new Vector2(0, -48)),
                $"<b>{headline}</b>", 24, accent, TextAnchor.MiddleCenter);

            DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("Sub", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(820, 44), new Vector2(0, -98)),
                $"Reason: {result.EndReason}  •  Timeline Meter: {result.FinalTimelineMeter} / 5  •  Total Turns: {result.TotalTurns}",
                13, DuelystUiPrimitives.TextSecondary, TextAnchor.MiddleCenter);

            var sb = new StringBuilder();
            for (int i = 0; i < result.Rankings.Count; i++)
            {
                var r = result.Rankings[i];
                string status = result.IsTimelineCollapse ? "LOST IN ENTROPY" : (r.Completed ? "RELIC RESTORED" : "UNFINISHED");
                sb.AppendLine($"<b>#{r.PlacementRank} {r.PlayerName}</b> ({r.RoleId})  —  {status}");
                sb.AppendLine($"    Relic: {r.MissionArtifactNickname}  |  Triangulation: {r.CluesCollected}/3  |  Energy: {r.EnergyRemaining}  |  Paradox: {r.ParadoxLevel}/5  |  Score: {r.EstimatedScore}\n");
            }

            DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("RankingsBody", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 380), new Vector2(0, -10)),
                sb.ToString(), 14, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperLeft);

            DuelystUiPrimitives.CreateButton("BtnRematch", "REMATCH (LOBBY)", box.transform, new Vector2(-170, -274), 260, 46,
                new Color(0.961f, 0.720f, 0.180f, 0.22f), DuelystUiPrimitives.GoldAccent, DuelystUiPrimitives.GoldAccent, 13)
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    container.StateMachine.ResetMatch(ExploringSubPhase.Initiative);
                    container.SceneLoader.LoadScene(SceneId.Lobby);
                });

            DuelystUiPrimitives.CreateButton("BtnMainMenu", "RETURN TO MAIN MENU", box.transform, new Vector2(170, -274), 260, 46,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.BronzeBorder, DuelystUiPrimitives.TextPrimary, 13)
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    container.StateMachine.ResetMatch(ExploringSubPhase.Initiative);
                    container.SceneLoader.LoadScene(SceneId.MainMenu);
                });
        }
    }
}
