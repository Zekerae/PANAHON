using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Match;
using Panahon.V2.Networking;

namespace Panahon.V2.Tests.EditMode
{
    public class MultiplayerSyncTests
    {
        [Test]
        public void WireProtocolCodec_RoundtripsSnapshotAndEnforcesProtocolVersion()
        {
            var snap = new MatchStateSnapshot
            {
                StateVersion = 9,
                TurnNumber = 4,
                TimelineMeter = 3,
                CameraView = CardinalView.East,
                PlacementQueue = new List<int> { 0 }
            };
            snap.Operatives.Add(new OperativeMatchState
            {
                PlayerId = 0,
                PlayerName = "Operative One",
                RoleId = OperativeRoleId.Chronomancer,
                CurrentEra = EraId.Japanese,
                TileIndex = 13,
                Energy = 7,
                Paradox = 2,
                CarriedArtifactsFifo = new List<ArtifactFifoEntry>
                {
                    new ArtifactFifoEntry { ArtifactId = "sp_coin", Nickname = "Barya ng OG", OriginEra = EraId.Spanish, DisplacedEra = EraId.Japanese }
                }
            });

            string json = WireProtocolCodec.SerializeSnapshot(snap);
            var restored = WireProtocolCodec.DeserializeSnapshot(json);

            Assert.IsNotNull(restored);
            Assert.AreEqual(9, restored.StateVersion);
            Assert.AreEqual(CardinalView.East, restored.CameraView);
            Assert.AreEqual(1, restored.Operatives.Count);
            Assert.AreEqual("sp_coin", restored.Operatives[0].CarriedArtifactsFifo[0].ArtifactId);
            Assert.IsTrue(WireProtocolCodec.IsProtocolCompatible(MultiplayerProtocol.ProtocolVersion));
            Assert.IsFalse(WireProtocolCodec.IsProtocolCompatible("9.9.9"));
        }

        [Test]
        public void TwoClientsOverLocalLanWebSocket_SyncRosterChatActionsSnapshotAndHostMigration()
        {
            using (var relay = new LocalLanHostRelayService())
            {
                relay.Start(port: 0); // OS ephemeral port for zero-conflict testing
                string wsUrl = relay.LocalWsUrl;

                using (var host = new WebSocketRelayMultiplayerService(wsUrl))
                using (var guest = new WebSocketRelayMultiplayerService(wsUrl))
                using (var badVersionClient = new WebSocketRelayMultiplayerService(wsUrl, protocolVersion: "0.0.1-invalid"))
                {
                    // 1. Host creates room
                    string roomCode = host.HostRoomAsync("PC_Host", OperativeRoleId.Historian).GetAwaiter().GetResult();
                    Assert.IsFalse(string.IsNullOrEmpty(roomCode));
                    Assert.IsTrue(host.IsHost);

                    // 2. Mismatched protocol version client is rejected cleanly
                    Assert.Throws<InvalidOperationException>(() =>
                        badVersionClient.JoinRoomAsync(roomCode, "OldBuild", OperativeRoleId.Explorer).GetAwaiter().GetResult());

                    // 3. Matching crossplay Guest joins room -> both observe 2-player roster
                    var guestRoster = guest.JoinRoomAsync(roomCode, "Android_Guest", OperativeRoleId.Explorer).GetAwaiter().GetResult();
                    Assert.AreEqual(2, guestRoster.Count);
                    Assert.IsFalse(guest.IsHost);
                    Assert.AreEqual(1, guest.LocalPlayerId);

                    WaitUntil(() => { host.PumpMessages(); guest.PumpMessages(); return host.Roster.Count == 2; }, 3000);
                    Assert.AreEqual(2, host.Roster.Count);

                    // 4. Cross-client chat delivery
                    ChatEnvelope receivedChat = null;
                    guest.OnChatReceived += c => receivedChat = c;
                    host.SendChat("Crossplay comms check!");
                    WaitUntil(() => { host.PumpMessages(); guest.PumpMessages(); return receivedChat != null; }, 3000);
                    Assert.AreEqual("Crossplay comms check!", receivedChat.Text);

                    // 5. Match start + Host authoritative snapshot broadcast + Guest action -> Host execution -> Sync
                    var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
                    var session = new SessionContext();
                    session.BindRegistry(reg);
                    var hostMatch = session.EnsureStandaloneMockMatch(EraId.Spanish);
                    hostMatch.StateVersion = 2;
                    hostMatch.TimelineMeter = 2;

                    MatchStateSnapshot guestSnap = null;
                    guest.OnStateSnapshotReceived += s => guestSnap = s;

                    host.StartMatchAsync(session.LaunchContext).GetAwaiter().GetResult();
                    host.BroadcastStateSnapshot(hostMatch);
                    WaitUntil(() => { host.PumpMessages(); guest.PumpMessages(); return guestSnap != null; }, 3000);
                    Assert.AreEqual(2, guestSnap.TimelineMeter);

                    // Guest sends RollDice action -> Host receives it
                    MultiplayerActionEnvelope receivedAction = null;
                    host.OnActionReceived += a => receivedAction = a;
                    guest.SendAction(new MultiplayerActionEnvelope { ActionType = MultiplayerActionType.RollDice });
                    WaitUntil(() => { host.PumpMessages(); guest.PumpMessages(); return receivedAction != null; }, 3000);
                    Assert.AreEqual(MultiplayerActionType.RollDice, receivedAction.ActionType);
                    Assert.AreEqual(1, receivedAction.SenderPlayerId);

                    // 6. Guest requests sync -> relay serves cached authoritative snapshot
                    guestSnap = null;
                    guest.RequestSync();
                    WaitUntil(() => { host.PumpMessages(); guest.PumpMessages(); return guestSnap != null; }, 3000);
                    Assert.AreEqual(2, guestSnap.StateVersion);

                    // 7. Host disconnects mid-match -> deterministic host migration promotes Guest (PlayerId 1)
                    int migratedHostId = -1;
                    guest.OnHostMigrated += id => migratedHostId = id;
                    host.LeaveRoomAsync().GetAwaiter().GetResult();
                    WaitUntil(() => { guest.PumpMessages(); return migratedHostId >= 0; }, 3000);
                    Assert.AreEqual(1, migratedHostId);
                    Assert.IsTrue(guest.IsHost);
                }
            }
        }

        private static void WaitUntil(Func<bool> predicate, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (predicate()) return;
                Task.Delay(15).GetAwaiter().GetResult();
            }
        }
    }
}
