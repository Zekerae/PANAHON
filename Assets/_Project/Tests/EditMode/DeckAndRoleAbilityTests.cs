using NUnit.Framework;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.AI;
using Panahon.V2.Gameplay.Cards;
using Panahon.V2.Gameplay.Match;
using Panahon.V2.Gameplay.Paradox;
using Panahon.V2.Gameplay.Roles;

namespace Panahon.V2.Tests.EditMode
{
    public class DeckAndRoleAbilityTests
    {
        [Test]
        public void Rest_RecoversThreeEnergyWithoutHealingAndRejectsSkippedTurn()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var paradox = new ParadoxSystem(reg.BalanceConfig, reg.ParadoxRules);
            var abilities = new AbilityService(reg.BalanceConfig);
            var operative = new OperativeMatchState { Energy = 2, Health = 1 };

            Assert.IsTrue(abilities.TryRest(operative, paradox));
            Assert.AreEqual(5, operative.Energy);
            Assert.AreEqual(1, operative.Health);

            operative.SkipNextTurn = true;
            Assert.IsFalse(abilities.TryRest(operative, paradox));
            Assert.AreEqual(5, operative.Energy);
        }

        [Test]
        public void DeckService_Maintains3FaceUpCluesAndEnforces3CardHandLimit()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var decks = new DeckService(reg, seed: 42);
            var match = new MatchStateSnapshot();
            var op = new OperativeMatchState { PlayerId = 0, CurrentEra = EraId.Spanish };

            Assert.AreEqual(3, decks.GetFaceUpClues(EraId.Spanish).Count);
            string firstFaceUpId = decks.GetFaceUpClues(EraId.Spanish)[0].CardId;
            var picked = decks.TakeFaceUpClue(EraId.Spanish, firstFaceUpId);
            Assert.IsNotNull(picked);
            Assert.AreEqual(3, decks.GetFaceUpClues(EraId.Spanish).Count);

            Assert.IsTrue(decks.TryAddClueToHand(op, picked));
            Assert.IsTrue(decks.TryAddClueToHand(op, decks.DrawBlindClue(match, EraId.Spanish)));
            Assert.IsTrue(decks.TryAddClueToHand(op, decks.DrawBlindClue(match, EraId.Spanish)));
            Assert.IsTrue(decks.IsHandFull(op));
            Assert.IsFalse(decks.TryAddClueToHand(op, decks.DrawBlindClue(match, EraId.Spanish)));
        }

        [Test]
        public void Roles_CommandPostTrapImmunityForesightAndSupplyLineWorkCorrectly()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var paradox = new ParadoxSystem(reg.BalanceConfig, reg.ParadoxRules);
            var abilities = new AbilityService(reg.BalanceConfig);
            var resolver = new CardResolutionService();
            var decks = new DeckService(reg, seed: 7);

            var match = new MatchStateSnapshot();
            var strategist = new OperativeMatchState { PlayerId = 0, PlayerName = "Strat", RoleId = OperativeRoleId.Strategist, CurrentEra = EraId.Spanish, TileIndex = 4, Energy = 6 };
            var rogue = new OperativeMatchState { PlayerId = 1, PlayerName = "Rogue", RoleId = OperativeRoleId.Rogue, CurrentEra = EraId.Spanish, TileIndex = 5, Energy = 6 };
            var chrono = new OperativeMatchState { PlayerId = 2, PlayerName = "Chrono", RoleId = OperativeRoleId.Chronomancer, CurrentEra = EraId.Spanish, TileIndex = 4, Energy = 6 };
            match.Operatives.Add(strategist);
            match.Operatives.Add(rogue);
            match.Operatives.Add(chrono);

            // Strategist plants Command Post -> owner gains +2 on entry, rival pays 1 toll
            Assert.IsTrue(abilities.TryUseStrategistCommandPost(match, strategist, paradox));
            Assert.AreEqual(4, strategist.Energy);
            var toll = abilities.ResolveTileModifiersOnEntry(match, chrono, paradox);
            Assert.IsTrue(toll.TriggeredCommandPost);
            Assert.AreEqual(5, chrono.Energy);

            // Rogue plants Trap -> Rogue is immune, Strategist triggers trap & Rogue gains +1 Energy
            Assert.IsTrue(abilities.TryUseRogueTemporalTrap(match, rogue, paradox));
            Assert.AreEqual(4, rogue.Energy);
            var selfCheck = abilities.ResolveTileModifiersOnEntry(match, rogue, paradox);
            Assert.IsFalse(selfCheck.TriggeredTrap);

            strategist.TileIndex = 5;
            var tripped = abilities.ResolveTileModifiersOnEntry(match, strategist, paradox);
            Assert.IsTrue(tripped.TriggeredTrap);
            Assert.AreEqual(5, rogue.Energy);

            // Chronomancer Foresight adjusts roll by +1 within 1..6 & Time Stop skips target
            int moves = 4;
            Assert.IsTrue(abilities.TryUseChronomancerForesight(chrono, ref moves, 1));
            Assert.AreEqual(5, moves);
            Assert.IsTrue(abilities.TryUseChronomancerTimeStop(chrono, rogue, paradox));
            Assert.IsTrue(rogue.SkipNextTurn);

            // Danger survival triggers Strategist Supply Line (+1 Energy)
            var volcano = reg.Dangers.Find(d => d.CardId == "dng_sp_1");
            int chronoBefore = chrono.Energy;
            var res = resolver.ResolveDangerCard(match, chrono, volcano, 6, paradox, decks, reg.GetEra(EraId.Spanish));
            Assert.IsTrue(res.Succeeded);
            Assert.AreEqual(chronoBefore + 1, chrono.Energy);
        }

        [Test]
        public void MatchEngineAndAiController_ExecuteFullBotTurnCleanly()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var sm = new GameStateMachine();
            var session = new SessionContext();
            session.BindRegistry(reg);
            var match = session.EnsureStandaloneMockMatch(EraId.Spanish);
            // Initiative reorders operatives, so make every operative a bot for this turn-loop test.
            foreach (var operative in match.Operatives) operative.IsAi = true;

            var engine = new MatchEngine(reg, sm, match);
            var ai = new OperativeAiController();

            int initialTurn = match.TurnNumber;
            int safety = 0;
            while (match.CurrentPlayerIndex == 0 && !match.GameOver && safety++ < 80)
            {
                Assert.IsTrue(ai.ExecuteSingleStep(engine));
            }

            Assert.Greater(safety, 1);
            Assert.IsTrue(match.CurrentPlayerIndex == 1 || match.GameOver || match.TurnNumber > initialTurn);
        }
    }
}
